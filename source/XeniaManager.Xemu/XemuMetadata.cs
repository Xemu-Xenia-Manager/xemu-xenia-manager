using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace XeniaManager.Xemu;

public class XemuMetadata
{
    private static readonly HttpClient Client = new HttpClient
    {
        Timeout = TimeSpan.FromSeconds(60)
    };

    private const string CompatListUrl = "https://raw.githubusercontent.com/0ffero/Xemu-Lister/master/xemu_compat_list_20251126.json";
    private const string XdbBase = "https://raw.githubusercontent.com/xemu-project/xdb/master/";

    private string _coversDir = "";
    private List<TitleEntry> _titles = new List<TitleEntry>();
    private Dictionary<string, TitleEntry> _nameIndex = new Dictionary<string, TitleEntry>(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _titleIdToFolder = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _tagToTitleId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public string CoversDir
    {
        get
        {
            return _coversDir;
        }
        set
        {
            _coversDir = value;
            if (!string.IsNullOrEmpty(_coversDir))
            {
                Directory.CreateDirectory(_coversDir);
            }
        }
    }

    public void Initialize(string? customPath = null)
    {
        _coversDir = !string.IsNullOrEmpty(customPath)
            ? customPath
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Xemu-Xenia-manager", "covers");
        Directory.CreateDirectory(_coversDir);
    }

    public async Task LoadAsync()
    {
        Directory.CreateDirectory(_coversDir);

        LoadXdbMapping();

        string cacheFile = Path.Combine(_coversDir, "..", "compat_list.json");
        try
        {
            if (File.Exists(cacheFile) &&
                DateTime.Now - File.GetLastWriteTime(cacheFile) < TimeSpan.FromDays(7))
            {
                string json = await File.ReadAllTextAsync(cacheFile);
                ParseCompatList(json);
                EnrichTitleIds();
            }
            else
            {
                string json = await Client.GetStringAsync(CompatListUrl);
                await File.WriteAllTextAsync(cacheFile, json);
                ParseCompatList(json);
                EnrichTitleIds();
            }
        }
        catch
        {
            try
            {
                if (File.Exists(cacheFile))
                {
                    ParseCompatList(await File.ReadAllTextAsync(cacheFile));
                    EnrichTitleIds();
                }
            }
            catch { }
        }
    }

    private void LoadXdbMapping()
    {
        Dictionary<string, string> titleIdToFolder = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string> tagToTitleId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "xdb_mapping.json");
            if (!File.Exists(path))
            {
                path = Path.Combine(Directory.GetCurrentDirectory(), "xdb_mapping.json");
            }

            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                Dictionary<string, string>? mapping = JsonSerializer.Deserialize<Dictionary<string, string>>(json);

                if (mapping != null)
                {
                    foreach ((string titleId, string folder) in mapping)
                    {
                        titleIdToFolder[titleId.ToLowerInvariant()] = folder;
                        string tag = folder.Replace('_', '/');
                        tagToTitleId[tag] = titleId.ToLowerInvariant();
                    }
                }
            }
        }
        catch { }

        _titleIdToFolder = titleIdToFolder;
        _tagToTitleId = tagToTitleId;
    }

    private void ParseCompatList(string json)
    {
        _titles = new List<TitleEntry>();
        _nameIndex = new Dictionary<string, TitleEntry>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            List<JsonElement> items = root.ValueKind == JsonValueKind.Array
                ? root.EnumerateArray().ToList()
                : FindFirstArray(root);

            foreach (JsonElement item in items)
            {
                TitleEntry entry = new TitleEntry();
                entry.Name = GetString(item, "name", "title", "title_name", "game", "game_name", "Title", "Name");
                entry.TitleId = GetString(item, "title_id", "titleId", "id", "TitleID", "TitleId", "xid");
                entry.Rating = GetString(item, "status", "rating", "compat", "compatibility", "state", "Status", "Rating");
                entry.ImageUrl = GetString(item, "image", "image_url", "img", "cover", "boxart", "artwork", "Image", "ImageUrl", "cover_url");

                if (entry.TitleId != null)
                {
                    entry.TitleId = NormalizeTitleId(entry.TitleId);
                }

                if (string.IsNullOrEmpty(entry.Name))
                {
                    continue;
                }

                _titles.Add(entry);
                _nameIndex[NormalizeName(entry.Name)] = entry;
            }
        }
        catch { }
    }

    private void EnrichTitleIds()
    {
        foreach (TitleEntry entry in _titles)
        {
            if (entry.TitleId != null)
            {
                continue;
            }

            if (!string.IsNullOrEmpty(entry.ImageUrl))
            {
                string? tag = ExtractTagFromUrl(entry.ImageUrl);
                if (tag != null && _tagToTitleId.TryGetValue(tag, out string? titleId))
                {
                    entry.TitleId = titleId;
                }
            }
        }
    }

    private static List<JsonElement> FindFirstArray(JsonElement obj)
    {
        foreach (JsonProperty prop in obj.EnumerateObject())
        {
            if (prop.Value.ValueKind == JsonValueKind.Array)
            {
                return prop.Value.EnumerateArray().ToList();
            }
        }

        return new List<JsonElement>();
    }

    private static string? GetString(JsonElement obj, params string[] keys)
    {
        foreach (string key in keys)
        {
            if (obj.TryGetProperty(key, out JsonElement val))
            {
                if (val.ValueKind == JsonValueKind.String)
                {
                    return val.GetString();
                }

                if (val.ValueKind == JsonValueKind.Number)
                {
                    return val.ToString();
                }
            }
        }

        return null;
    }

    public (string? rating, string? titleId) GetCompatibility(string gameName)
    {
        if (string.IsNullOrEmpty(gameName))
        {
            return (null, null);
        }

        TitleEntry? entry = FindTitle(gameName);

        if (entry == null && gameName.Length == 8 && IsHex(gameName))
        {
            string id = gameName.ToLowerInvariant();
            foreach (TitleEntry t in _titles)
            {
                if (t.TitleId == id)
                {
                    entry = t;
                    break;
                }
            }
        }

        if (entry == null && gameName.Contains('/'))
        {
            string? resolvedId = ResolveTitleIdFromTag(gameName);
            if (resolvedId != null)
            {
                foreach (TitleEntry t in _titles)
                {
                    if (t.TitleId == resolvedId)
                    {
                        entry = t;
                        break;
                    }
                }
            }
        }

        if (entry == null)
        {
            return (null, null);
        }

        return (entry.Rating, entry.TitleId);
    }

    public (string? rating, string? titleId) GetCompatibilityByTitleId(string? titleId)
    {
        if (string.IsNullOrWhiteSpace(titleId))
        {
            return (null, null);
        }

        string normalizedId = NormalizeTitleId(titleId);
        TitleEntry? entry = _titles.FirstOrDefault(candidate =>
            string.Equals(candidate.TitleId, normalizedId, StringComparison.OrdinalIgnoreCase));
        return entry == null ? (null, null) : (entry.Rating, entry.TitleId);
    }

    public string? ResolveTitleIdFromTag(string tag)
    {
        if (string.IsNullOrEmpty(tag) || !tag.Contains('/'))
        {
            return null;
        }

        string[] parts = tag.Split('/');
        if (parts.Length != 2)
        {
            return null;
        }

        string normalized = $"{parts[0].Trim().ToUpperInvariant()}/{parts[1].Trim()}";
        return _tagToTitleId.TryGetValue(normalized, out string? id) ? id : null;
    }

    public string? GetTagFromTitleId(string titleId)
    {
        if (string.IsNullOrEmpty(titleId))
        {
            return null;
        }

        return _titleIdToFolder.TryGetValue(titleId.ToLowerInvariant(), out string? folder) ? folder : null;
    }

    public (string? name, string? rating, string? titleId)? Lookup(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return null;
        }

        input = input.Trim();

        if (input.StartsWith("titleid:", StringComparison.OrdinalIgnoreCase))
        {
            input = input["titleid:".Length..].Trim();
        }
        else if (input.StartsWith("tag:", StringComparison.OrdinalIgnoreCase))
        {
            input = input["tag:".Length..].Trim();
        }

        // Title ID (8 hex)
        if (input.Length == 8 && IsHex(input))
        {
            string id = input.ToLowerInvariant();
            foreach (TitleEntry t in _titles)
            {
                if (t.TitleId == id)
                {
                    return (t.Name, t.Rating, t.TitleId);
                }
            }

            return (null, null, id);
        }

        // Tag (e.g. "US/067" or "US_067")
        if (input.Contains('/') || input.Contains('_'))
        {
            string normalized = input.Replace('_', '/');
            string[] parts = normalized.Split('/');
            if (parts.Length == 2)
            {
                normalized = $"{parts[0].Trim().ToUpperInvariant()}/{parts[1].Trim()}";
            }

            if (_tagToTitleId.TryGetValue(normalized, out string? titleId))
            {
                foreach (TitleEntry t in _titles)
                {
                    if (t.TitleId == titleId)
                    {
                        return (t.Name, t.Rating, t.TitleId);
                    }
                }

                return (null, null, titleId);
            }

            return null;
        }

        // Name (fuzzy)
        TitleEntry? entry = FindTitle(input);
        if (entry != null)
        {
            return (entry.Name, entry.Rating, entry.TitleId);
        }

        return null;
    }

    public string? GetBoxArtPath(string gameName)
    {
        if (string.IsNullOrEmpty(gameName))
        {
            return null;
        }

        if (gameName.Length == 8 && IsHex(gameName))
        {
            string byId = Path.Combine(_coversDir, $"{gameName.ToLowerInvariant()}.jpg");
            if (File.Exists(byId))
            {
                return byId;
            }

            string byIdPng = Path.Combine(_coversDir, $"{gameName.ToLowerInvariant()}.png");
            if (File.Exists(byIdPng))
            {
                return byIdPng;
            }
        }

        if (gameName.Contains("/"))
        {
            string tagFile = Path.Combine(_coversDir, $"{gameName.Replace("/", "_")}.jpg");
            if (File.Exists(tagFile))
            {
                return tagFile;
            }

            string tagFilePng = Path.Combine(_coversDir, $"{gameName.Replace("/", "_")}.png");
            if (File.Exists(tagFilePng))
            {
                return tagFilePng;
            }

            string? resolvedId = ResolveTitleIdFromTag(gameName);
            if (resolvedId != null)
            {
                string byResolved = Path.Combine(_coversDir, $"{resolvedId}.jpg");
                if (File.Exists(byResolved))
                {
                    return byResolved;
                }

                string byResolvedPng = Path.Combine(_coversDir, $"{resolvedId}.png");
                if (File.Exists(byResolvedPng))
                {
                    return byResolvedPng;
                }
            }
        }

        // By title ID from lookup
        TitleEntry? entry = FindTitle(gameName);
        if (entry != null)
        {
            if (entry.TitleId != null)
            {
                string byId = Path.Combine(_coversDir, $"{entry.TitleId}.jpg");
                if (File.Exists(byId))
                {
                    return byId;
                }

                string byIdPng = Path.Combine(_coversDir, $"{entry.TitleId}.png");
                if (File.Exists(byIdPng))
                {
                    return byIdPng;
                }
            }

            // By tag extracted from image URL (e.g. "TC_013.jpg")
            if (!string.IsNullOrEmpty(entry.ImageUrl))
            {
                string? tag = ExtractTagFromUrl(entry.ImageUrl);
                if (tag != null)
                {
                    string byTag = Path.Combine(_coversDir, $"{tag.Replace("/", "_")}.jpg");
                    if (File.Exists(byTag))
                    {
                        return byTag;
                    }

                    string byTagPng = Path.Combine(_coversDir, $"{tag.Replace("/", "_")}.png");
                    if (File.Exists(byTagPng))
                    {
                        return byTagPng;
                    }
                }
            }
        }

        return null;
    }

    public async Task DownloadBoxArtAsync(string gameName)
    {
        string? folder = null;
        string? titleId = null;

        if (gameName.Contains("/"))
        {
            folder = gameName;
            titleId = ResolveTitleIdFromTag(gameName);
        }
        else if (gameName.Length == 8 && IsHex(gameName))
        {
            titleId = gameName.ToLowerInvariant();
            if (_titleIdToFolder.TryGetValue(titleId, out string? mapped))
            {
                folder = mapped;
            }
        }
        else
        {
            TitleEntry? entry = FindTitle(gameName);
            if (entry == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(entry.ImageUrl))
            {
                string? extracted = ExtractTagFromUrl(entry.ImageUrl);
                if (extracted != null)
                {
                    folder = extracted;
                }
            }

            if (folder == null && entry.TitleId != null)
            {
                titleId = entry.TitleId.ToLowerInvariant();
                if (_titleIdToFolder.TryGetValue(titleId, out string? mapped))
                {
                    folder = mapped;
                }
            }
        }

        if (folder == null)
        {
            return;
        }

        string localPath = titleId != null
            ? Path.Combine(_coversDir, $"{titleId}.jpg")
            : Path.Combine(_coversDir, $"{folder.Replace("/", "_")}.jpg");

        if (File.Exists(localPath))
        {
            return;
        }

        string url = $"{XdbBase}titles/{folder.Replace('_', '/')}/cover_front.jpg";

        try
        {
            byte[] bytes = await Client.GetByteArrayAsync(url);
            if (bytes.Length > 100)
            {
                await File.WriteAllBytesAsync(localPath, bytes);
            }
        }
        catch { }
    }

    private static string? ExtractTagFromUrl(string url)
    {
        string marker = "/titles/";
        int idx = url.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            return null;
        }

        string afterMarker = url[(idx + marker.Length)..];

        int endIdx = afterMarker.IndexOf("/cover_front", StringComparison.OrdinalIgnoreCase);
        if (endIdx <= 0)
        {
            return null;
        }

        return afterMarker[..endIdx];
    }

    private TitleEntry? FindTitle(string gameName)
    {
        string normalized = NormalizeName(gameName);

        if (_nameIndex.TryGetValue(normalized, out TitleEntry? exact))
        {
            return exact;
        }

        foreach ((string key, TitleEntry entry) in _nameIndex)
        {
            if (key.Contains(normalized) || normalized.Contains(key))
            {
                return entry;
            }
        }

        return null;
    }

    private static string NormalizeName(string name)
    {
        name = name.Replace(".iso", "").Replace(".xiso", "");
        name = name.Replace("_", " ").Replace("-", " ").Replace(".", " ").Replace(":", " ");
        name = string.Join(" ", name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
        return name.ToLowerInvariant();
    }

    private static string NormalizeTitleId(string id)
    {
        id = id.Trim().ToLowerInvariant();
        if (id.StartsWith("0x"))
        {
            id = id[2..];
        }

        return id.PadLeft(8, '0');
    }

    private static bool IsHex(string s)
    {
        foreach (char c in s)
        {
            if (!Uri.IsHexDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    private class TitleEntry
    {
        public string? Name { get; set; }
        public string? TitleId { get; set; }
        public string? Rating { get; set; }
        public string? ImageUrl { get; set; }
    }
}