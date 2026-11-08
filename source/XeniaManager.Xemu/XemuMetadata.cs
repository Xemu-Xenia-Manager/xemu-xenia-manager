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
    private static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromSeconds(60)
    };

    private const string CompatListUrl = "https://raw.githubusercontent.com/0ffero/Xemu-Lister/master/xemu_compat_list_20251126.json";
    private const string XdbBase = "https://raw.githubusercontent.com/xemu-project/xdb/master/";

    private string _coversDir = "";
    private List<TitleEntry> _titles = new();
    private Dictionary<string, TitleEntry> _nameIndex = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _titleIdToFolder = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _tagToTitleId = new(StringComparer.OrdinalIgnoreCase);

    private static string LogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Xemu-Xenia-manager", "covers", "download_log.txt");

    private static void Log(string message)
    {
        try
        {
            var dir = Path.GetDirectoryName(LogPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            File.AppendAllText(LogPath, $"[{DateTime.Now:HH:mm:ss}] {message}\n");
        }
        catch { }
    }

    public string CoversDir
    {
        get => _coversDir;
        set
        {
            _coversDir = value;
            if (!string.IsNullOrEmpty(_coversDir))
                Directory.CreateDirectory(_coversDir);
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
        Log($"Loaded xdb_mapping: {_titleIdToFolder.Count} entries, {_tagToTitleId.Count} tags");

        var cacheFile = Path.Combine(_coversDir, "..", "compat_list.json");
        try
        {
            if (File.Exists(cacheFile) &&
                DateTime.Now - File.GetLastWriteTime(cacheFile) < TimeSpan.FromDays(7))
            {
                var json = await File.ReadAllTextAsync(cacheFile);
                ParseCompatList(json);
				EnrichTitleIds();
                Log($"Loaded compat list from cache: {_titles.Count} titles");
            }
            else
            {
                var json = await Client.GetStringAsync(CompatListUrl);
                await File.WriteAllTextAsync(cacheFile, json);
                ParseCompatList(json);
				EnrichTitleIds();
                Log($"Downloaded compat list: {_titles.Count} titles");
            }
        }
        catch (Exception ex)
        {
            Log($"ERROR loading compat list: {ex.Message}");
            try
            {
                if (File.Exists(cacheFile))
                {
                    ParseCompatList(await File.ReadAllTextAsync(cacheFile));
					EnrichTitleIds();
                    Log($"Loaded compat list from stale cache: {_titles.Count} titles");
                }
            }
            catch (Exception ex2)
            {
                Log($"ERROR loading cached compat list: {ex2.Message}");
            }
        }
    }

    private void LoadXdbMapping()
    {
        var titleIdToFolder = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var tagToTitleId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "xdb_mapping.json");
            if (!File.Exists(path))
                path = Path.Combine(Directory.GetCurrentDirectory(), "xdb_mapping.json");

            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var mapping = JsonSerializer.Deserialize<Dictionary<string, string>>(json);

                if (mapping != null)
                {
                    foreach (var (titleId, folder) in mapping)
                    {
                        titleIdToFolder[titleId.ToLowerInvariant()] = folder;
                        var tag = folder.Replace('_', '/');
                        tagToTitleId[tag] = titleId.ToLowerInvariant();
                    }
                }
            }
            else
            {
                Log($"WARNING: xdb_mapping.json not found at {path}");
            }
        }
        catch (Exception ex)
        {
            Log($"ERROR loading xdb mapping: {ex.Message}");
        }

        _titleIdToFolder = titleIdToFolder;
        _tagToTitleId = tagToTitleId;
    }

    private void ParseCompatList(string json)
    {
        _titles = new List<TitleEntry>();
        _nameIndex = new Dictionary<string, TitleEntry>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var items = root.ValueKind == JsonValueKind.Array
                ? root.EnumerateArray().ToList()
                : FindFirstArray(root);

            foreach (var item in items)
            {
                var entry = new TitleEntry();
                entry.Name = GetString(item, "name", "title", "title_name", "game", "game_name", "Title", "Name");
                entry.TitleId = GetString(item, "title_id", "titleId", "id", "TitleID", "TitleId", "xid");
                entry.Rating = GetString(item, "status", "rating", "compat", "compatibility", "state", "Status", "Rating");
                entry.ImageUrl = GetString(item, "image", "image_url", "img", "cover", "boxart", "artwork", "Image", "ImageUrl", "cover_url");

                if (entry.TitleId != null)
                    entry.TitleId = NormalizeTitleId(entry.TitleId);

                if (string.IsNullOrEmpty(entry.Name))
                    continue;

                _titles.Add(entry);
                _nameIndex[NormalizeName(entry.Name)] = entry;
            }
        }
        catch (Exception ex)
        {
            Log($"ERROR parsing compat list: {ex.Message}");
        }
    }
	
	private void EnrichTitleIds()
    {
        int filled = 0;
        foreach (var entry in _titles)
        {
            if (entry.TitleId != null) continue;

            if (!string.IsNullOrEmpty(entry.ImageUrl))
            {
                var tag = ExtractTagFromUrl(entry.ImageUrl);
                if (tag != null && _tagToTitleId.TryGetValue(tag, out var titleId))
                {
                    entry.TitleId = titleId;
                    filled++;
                }
            }
        }
        Log($"Enriched {filled} title IDs from xdb_mapping");
    }

    private static List<JsonElement> FindFirstArray(JsonElement obj)
    {
        foreach (var prop in obj.EnumerateObject())
        {
            if (prop.Value.ValueKind == JsonValueKind.Array)
                return prop.Value.EnumerateArray().ToList();
        }
        return new List<JsonElement>();
    }

    private static string? GetString(JsonElement obj, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (obj.TryGetProperty(key, out var val))
            {
                if (val.ValueKind == JsonValueKind.String)
                    return val.GetString();
                if (val.ValueKind == JsonValueKind.Number)
                    return val.ToString();
            }
        }
        return null;
    }

    public (string? rating, string? titleId) GetCompatibility(string gameName)
    {
        if (string.IsNullOrEmpty(gameName))
            return (null, null);

        var entry = FindTitle(gameName);

        if (entry == null && gameName.Length == 8 && IsHex(gameName))
        {
            var id = gameName.ToLowerInvariant();
            foreach (var t in _titles)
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
            var resolvedId = ResolveTitleIdFromTag(gameName);
            if (resolvedId != null)
            {
                foreach (var t in _titles)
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
            return (null, null);
        return (entry.Rating, entry.TitleId);
    }

    public string? ResolveTitleIdFromTag(string tag)
    {
        if (string.IsNullOrEmpty(tag) || !tag.Contains('/'))
            return null;

        var parts = tag.Split('/');
        if (parts.Length != 2)
            return null;

        var normalized = $"{parts[0].Trim().ToUpperInvariant()}/{parts[1].Trim()}";
        return _tagToTitleId.TryGetValue(normalized, out var id) ? id : null;
    }
	
	public string? GetTagFromTitleId(string titleId)
    {
        if (string.IsNullOrEmpty(titleId)) return null;
        return _titleIdToFolder.TryGetValue(titleId.ToLowerInvariant(), out var folder) ? folder : null;
    }
	
	public (string? name, string? rating, string? titleId)? Lookup(string input)
    {
        if (string.IsNullOrEmpty(input)) return null;
        input = input.Trim();

        // Title ID (8 hex)
        if (input.Length == 8 && IsHex(input))
        {
            var id = input.ToLowerInvariant();
            foreach (var t in _titles)
                if (t.TitleId == id)
                    return (t.Name, t.Rating, t.TitleId);
            return (null, null, id);
        }

        // Tag (e.g. "US/067" or "US_067")
        if (input.Contains('/') || input.Contains('_'))
        {
            var normalized = input.Replace('_', '/');
            var parts = normalized.Split('/');
            if (parts.Length == 2)
                normalized = $"{parts[0].Trim().ToUpperInvariant()}/{parts[1].Trim()}";

            if (_tagToTitleId.TryGetValue(normalized, out var titleId))
            {
                foreach (var t in _titles)
                    if (t.TitleId == titleId)
                        return (t.Name, t.Rating, t.TitleId);
                return (null, null, titleId);
            }
            return null;
        }

        // Name (fuzzy)
        var entry = FindTitle(input);
        if (entry != null)
            return (entry.Name, entry.Rating, entry.TitleId);

        return null;
    }

    public string? GetBoxArtPath(string gameName)
    {
        if (string.IsNullOrEmpty(gameName))
            return null;

        if (gameName.Length == 8 && IsHex(gameName))
        {
            var byId = Path.Combine(_coversDir, $"{gameName.ToLowerInvariant()}.jpg");
            if (File.Exists(byId)) return byId;
            var byIdPng = Path.Combine(_coversDir, $"{gameName.ToLowerInvariant()}.png");
            if (File.Exists(byIdPng)) return byIdPng;
        }

        if (gameName.Contains("/"))
        {
            var tagFile = Path.Combine(_coversDir, $"{gameName.Replace("/", "_")}.jpg");
            if (File.Exists(tagFile)) return tagFile;
            var tagFilePng = Path.Combine(_coversDir, $"{gameName.Replace("/", "_")}.png");
            if (File.Exists(tagFilePng)) return tagFilePng;

            var resolvedId = ResolveTitleIdFromTag(gameName);
            if (resolvedId != null)
            {
                var byResolved = Path.Combine(_coversDir, $"{resolvedId}.jpg");
                if (File.Exists(byResolved)) return byResolved;
                var byResolvedPng = Path.Combine(_coversDir, $"{resolvedId}.png");
                if (File.Exists(byResolvedPng)) return byResolvedPng;
            }
        }

        // By title ID from lookup
        var entry = FindTitle(gameName);
        if (entry != null)
        {
            if (entry.TitleId != null)
            {
                var byId = Path.Combine(_coversDir, $"{entry.TitleId}.jpg");
                if (File.Exists(byId)) return byId;
                var byIdPng = Path.Combine(_coversDir, $"{entry.TitleId}.png");
                if (File.Exists(byIdPng)) return byIdPng;
            }

            // By tag extracted from image URL (e.g. "TC_013.jpg")
            if (!string.IsNullOrEmpty(entry.ImageUrl))
            {
                var tag = ExtractTagFromUrl(entry.ImageUrl);
                if (tag != null)
                {
                    var byTag = Path.Combine(_coversDir, $"{tag.Replace("/", "_")}.jpg");
                    if (File.Exists(byTag)) return byTag;
                    var byTagPng = Path.Combine(_coversDir, $"{tag.Replace("/", "_")}.png");
                    if (File.Exists(byTagPng)) return byTagPng;
                }
            }
        }

        return null;
    }

    public async Task DownloadBoxArtAsync(string gameName)
    {
        Log($"--- DownloadBoxArtAsync(\"{gameName}\") ---");

        string? folder = null;
        string? titleId = null;

        if (gameName.Contains("/"))
        {
            // MANUAL PATH: it's a tag (e.g. "VU/063")
            folder = gameName;
            titleId = ResolveTitleIdFromTag(gameName);
            Log($"  [TAG] folder={folder}, resolved titleId={titleId ?? "null"}");
        }
        else if (gameName.Length == 8 && IsHex(gameName))
        {
            // It's a Title ID
            titleId = gameName.ToLowerInvariant();
            if (_titleIdToFolder.TryGetValue(titleId, out var mapped))
                folder = mapped;
            Log($"  [TITLEID] titleId={titleId}, folder={folder ?? "null"}");
        }
        else
        {
            // AUTO PATH: it's a game name
            var entry = FindTitle(gameName);
            if (entry == null)
            {
                Log($"  [NAME] FindTitle returned NULL for \"{gameName}\"");
                return;
            }

            Log($"  [NAME] FindTitle matched: \"{entry.Name}\"");

            // Extract tag from the image URL (e.g. "...titles/TC/013/..." → "TC/013")
            if (!string.IsNullOrEmpty(entry.ImageUrl))
            {
                var extracted = ExtractTagFromUrl(entry.ImageUrl);
                if (extracted != null)
                {
                    folder = extracted;
                    Log($"  [NAME] Extracted tag from image URL: {folder}");
                }
            }

            // Fallback: try TitleId → xdb_mapping
            if (folder == null && entry.TitleId != null)
            {
                titleId = entry.TitleId.ToLowerInvariant();
                if (_titleIdToFolder.TryGetValue(titleId, out var mapped))
                    folder = mapped;
                Log($"  [NAME] Fallback TitleId={titleId}, folder={folder ?? "null"}");
            }
        }

        if (folder == null)
        {
            Log($"  [FAIL] No folder resolved. Cannot build URL.");
            return;
        }

        // Determine local file path: use TitleId if available, else tag with underscore
        var localPath = titleId != null
            ? Path.Combine(_coversDir, $"{titleId}.jpg")
            : Path.Combine(_coversDir, $"{folder.Replace("/", "_")}.jpg");

        if (File.Exists(localPath))
        {
            Log($"  [SKIP] File already exists: {localPath}");
            return;
        }

        // Build download URL: use cover_front.jpg (full size, not thumbnail)
        var url = $"{XdbBase}titles/{folder.Replace('_', '/')}/cover_front.jpg";
        Log($"  [URL] {url}");

        try
        {
            var bytes = await Client.GetByteArrayAsync(url);
            if (bytes.Length > 100)
            {
                await File.WriteAllBytesAsync(localPath, bytes);
                Log($"  [OK] Downloaded {bytes.Length} bytes → {localPath}");
            }
            else
            {
                Log($"  [FAIL] Response too small ({bytes.Length} bytes) — likely 404");
            }
        }
        catch (Exception ex)
        {
            Log($"  [ERROR] {ex.Message}");
        }
    }

    private static string? ExtractTagFromUrl(string url)
    {
        var marker = "/titles/";
        var idx = url.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return null;

        var afterMarker = url[(idx + marker.Length)..];

        // Tag is everything between /titles/ and /cover_front
        var endIdx = afterMarker.IndexOf("/cover_front", StringComparison.OrdinalIgnoreCase);
        if (endIdx <= 0) return null;

        return afterMarker[..endIdx];
    }

    private TitleEntry? FindTitle(string gameName)
    {
        var normalized = NormalizeName(gameName);

        if (_nameIndex.TryGetValue(normalized, out var exact))
            return exact;

        foreach (var (key, entry) in _nameIndex)
        {
            if (key.Contains(normalized) || normalized.Contains(key))
                return entry;
        }

        return null;
    }

    private static string NormalizeName(string name)
    {
        name = name.Replace(".iso", "").Replace(".xiso", "").Replace(".xbox", "").Replace(".xbe", "");
        name = name.Replace("_", " ").Replace("-", " ").Replace(".", " ").Replace(":", " ");
        name = string.Join(" ", name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
        return name.ToLowerInvariant();
    }

    private static string NormalizeTitleId(string id)
    {
        id = id.Trim().ToLowerInvariant();
        if (id.StartsWith("0x")) id = id[2..];
        return id.PadLeft(8, '0');
    }

    private static bool IsHex(string s)
    {
        foreach (var c in s)
            if (!Uri.IsHexDigit(c)) return false;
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