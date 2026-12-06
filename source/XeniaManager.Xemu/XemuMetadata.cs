using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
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
    private static readonly SemaphoreSlim CatalogSaveLock = new SemaphoreSlim(1, 1);

    private static readonly JsonSerializerOptions CatalogWriteOptions = new JsonSerializerOptions
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly Lazy<List<XboxGameCatalogEntry>> GameCatalog = new Lazy<List<XboxGameCatalogEntry>>(
        LoadGameCatalog,
        LazyThreadSafetyMode.ExecutionAndPublication);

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

    private static List<XboxGameCatalogEntry> LoadGameCatalog()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "xboxd_final.json");
        if (!File.Exists(path))
        {
            path = Path.Combine(Directory.GetCurrentDirectory(), "xboxd_final.json");
        }

        if (!File.Exists(path))
        {
            throw new FileNotFoundException("The bundled game catalog was not found.", path);
        }

        List<XboxGameCatalogEntry>? entries =
            JsonSerializer.Deserialize<List<XboxGameCatalogEntry>>(File.ReadAllText(path));
        if (entries == null || entries.Count == 0 || entries.Any(entry => string.IsNullOrWhiteSpace(entry.Name)))
        {
            throw new InvalidDataException("The bundled game catalog is empty or contains an unnamed record.");
        }

        if (FindDevelopmentCatalogPath() == null)
        {
            MergeSavedEntries(entries, LoadSavedCatalogEntries(GetUserCatalogPath()));
        }

        return entries;
    }

    public async Task<XboxGameCatalogEntry> SaveCatalogEntryAsync(
        XboxGameCatalogEntry selectedEntry,
        string? titleId,
        string? tag,
        string? gameName,
        CancellationToken cancellationToken = default)
        => await SaveCatalogEntryAsync(
            GameCatalog.Value,
            selectedEntry,
            titleId,
            tag,
            gameName,
            FindDevelopmentCatalogPath(),
            GetUserCatalogPath(),
            cancellationToken);

    internal static async Task<XboxGameCatalogEntry> SaveCatalogEntryAsync(
        List<XboxGameCatalogEntry> entries,
        XboxGameCatalogEntry selectedEntry,
        string? titleId,
        string? tag,
        string? gameName,
        string? developmentCatalogPath,
        string userCatalogPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(selectedEntry);
        XboxGameCatalogEntry savedEntry = CreateSavedCatalogEntry(
            selectedEntry,
            titleId,
            tag,
            gameName);

        await CatalogSaveLock.WaitAsync(cancellationToken);
        try
        {
            int selectedIndex = entries.FindIndex(entry => ReferenceEquals(entry, selectedEntry));
            if (selectedIndex < 0)
            {
                throw new InvalidOperationException("The selected catalog record is no longer available.");
            }

            if (developmentCatalogPath != null)
            {
                List<XboxGameCatalogEntry> updatedEntries = new List<XboxGameCatalogEntry>(entries);
                updatedEntries[selectedIndex] = savedEntry;
                await WriteCatalogFileAsync(developmentCatalogPath, updatedEntries, cancellationToken);
            }
            else
            {
                List<XboxGameCatalogEntry> savedEntries = LoadSavedCatalogEntries(userCatalogPath);
                MergeSavedEntries(savedEntries, savedEntry);
                await WriteCatalogFileAsync(userCatalogPath, savedEntries, cancellationToken);
            }

            CopyCatalogEntry(selectedEntry, savedEntry);
            return selectedEntry;
        }
        finally
        {
            CatalogSaveLock.Release();
        }
    }

    private static XboxGameCatalogEntry CreateSavedCatalogEntry(
        XboxGameCatalogEntry selectedEntry,
        string? titleId,
        string? tag,
        string? gameName)
    {
        if (!string.IsNullOrWhiteSpace(titleId)
            && !string.IsNullOrWhiteSpace(selectedEntry.TitleId)
            && NormalizeCatalogTitleId(titleId) != NormalizeCatalogTitleId(selectedEntry.TitleId))
        {
            throw new InvalidOperationException("The selected catalog record already has a different Title ID.");
        }

        if (!string.IsNullOrWhiteSpace(tag)
            && !string.IsNullOrWhiteSpace(selectedEntry.Tag)
            && NormalizeTag(tag) != NormalizeTag(selectedEntry.Tag))
        {
            throw new InvalidOperationException("The selected catalog record already has a different XDB tag.");
        }

        XboxGameCatalogEntry savedEntry = CloneCatalogEntry(selectedEntry);
        if (!string.IsNullOrWhiteSpace(titleId))
        {
            savedEntry.TitleId = titleId.Trim();
        }

        if (!string.IsNullOrWhiteSpace(tag))
        {
            savedEntry.Tag = tag.Trim();
        }

        AddCatalogAlias(savedEntry, gameName);
        return savedEntry;
    }

    private static List<XboxGameCatalogEntry> LoadSavedCatalogEntries(string path)
    {
        if (!File.Exists(path))
        {
            return new List<XboxGameCatalogEntry>();
        }

        List<XboxGameCatalogEntry>? entries =
            JsonSerializer.Deserialize<List<XboxGameCatalogEntry>>(File.ReadAllText(path));
        if (entries == null || entries.Any(entry => string.IsNullOrWhiteSpace(entry.Name)))
        {
            throw new InvalidDataException("The saved game catalog entries file is empty or invalid.");
        }

        return entries;
    }

    private static void MergeSavedEntries(
        List<XboxGameCatalogEntry> entries,
        IEnumerable<XboxGameCatalogEntry> savedEntries)
    {
        foreach (XboxGameCatalogEntry savedEntry in savedEntries)
        {
            int index = FindCatalogMergeIndex(entries, savedEntry);
            if (index < 0)
            {
                entries.Add(CloneCatalogEntry(savedEntry));
                continue;
            }

            XboxGameCatalogEntry existingEntry = entries[index];
            if (string.IsNullOrWhiteSpace(existingEntry.TitleId))
            {
                existingEntry.TitleId = savedEntry.TitleId;
            }

            if (string.IsNullOrWhiteSpace(existingEntry.Tag))
            {
                existingEntry.Tag = savedEntry.Tag;
            }

            foreach (string? alias in savedEntry.Aliases ?? new List<string>())
            {
                AddCatalogAlias(existingEntry, alias);
            }

            AddCatalogAlias(existingEntry, savedEntry.Name);
        }
    }

    private static void MergeSavedEntries(
        List<XboxGameCatalogEntry> entries,
        XboxGameCatalogEntry savedEntry)
    {
        int index = FindCatalogMergeIndex(entries, savedEntry);
        if (index < 0)
        {
            entries.Add(CloneCatalogEntry(savedEntry));
        }
        else
        {
            entries[index] = CloneCatalogEntry(savedEntry);
        }
    }

    private static int FindCatalogMergeIndex(
        IReadOnlyList<XboxGameCatalogEntry> entries,
        XboxGameCatalogEntry candidate)
    {
        string titleId = NormalizeCatalogTitleId(candidate.TitleId);
        string tag = NormalizeTag(candidate.Tag);
        string name = NormalizeName(candidate.Name ?? string.Empty);

        for (int i = 0; i < entries.Count; i++)
        {
            XboxGameCatalogEntry existing = entries[i];
            string existingTitleId = NormalizeCatalogTitleId(existing.TitleId);
            string existingTag = NormalizeTag(existing.Tag);
            if ((titleId.Length > 0 && titleId == existingTitleId)
                || (tag.Length > 0 && tag == existingTag))
            {
                return i;
            }

            bool namesMatch = name.Length > 0
                              && (NormalizeName(existing.Name ?? string.Empty) == name
                                  || (existing.Aliases ?? new List<string>())
                                  .Any(alias => NormalizeName(alias) == name));
            bool identifiersConflict =
                (titleId.Length > 0 && existingTitleId.Length > 0 && titleId != existingTitleId)
                || (tag.Length > 0 && existingTag.Length > 0 && tag != existingTag);
            if (namesMatch && !identifiersConflict)
            {
                return i;
            }
        }

        return -1;
    }

    private static XboxGameCatalogEntry CloneCatalogEntry(XboxGameCatalogEntry entry)
        => new XboxGameCatalogEntry
        {
            TitleId = entry.TitleId,
            Tag = entry.Tag,
            Name = entry.Name,
            Summary = entry.Summary,
            GameModes = entry.GameModes,
            Genres = entry.Genres,
            Themes = entry.Themes,
            PlayerPerspectives = entry.PlayerPerspectives,
            MultiplayerModes = entry.MultiplayerModes,
            InvolvedCompanies = entry.InvolvedCompanies,
            Franchises = entry.Franchises,
            Slug = entry.Slug,
            AgeRatings = entry.AgeRatings,
            Collections = entry.Collections,
            Aliases = entry.Aliases == null ? null : new List<string>(entry.Aliases)
        };

    private static void CopyCatalogEntry(
        XboxGameCatalogEntry destination,
        XboxGameCatalogEntry source)
    {
        destination.TitleId = source.TitleId;
        destination.Tag = source.Tag;
        destination.Name = source.Name;
        destination.Summary = source.Summary;
        destination.GameModes = source.GameModes;
        destination.Genres = source.Genres;
        destination.Themes = source.Themes;
        destination.PlayerPerspectives = source.PlayerPerspectives;
        destination.MultiplayerModes = source.MultiplayerModes;
        destination.InvolvedCompanies = source.InvolvedCompanies;
        destination.Franchises = source.Franchises;
        destination.Slug = source.Slug;
        destination.AgeRatings = source.AgeRatings;
        destination.Collections = source.Collections;
        destination.Aliases = source.Aliases == null ? null : new List<string>(source.Aliases);
    }

    private static void AddCatalogAlias(XboxGameCatalogEntry entry, string? alias)
    {
        if (string.IsNullOrWhiteSpace(alias)
            || NormalizeName(alias) == NormalizeName(entry.Name ?? string.Empty)
            || (entry.Aliases ?? new List<string>())
            .Any(existing => NormalizeName(existing) == NormalizeName(alias)))
        {
            return;
        }

        entry.Aliases ??= new List<string>();
        entry.Aliases.Add(alias.Trim());
    }

    private static string? FindDevelopmentCatalogPath()
    {
        string baseDirectory = Path.GetFullPath(AppContext.BaseDirectory);
        string buildOutputMarker = Path.Combine("source", "XeniaManager", "bin", string.Empty);
        if (!baseDirectory.Contains(buildOutputMarker, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        DirectoryInfo? directory = new DirectoryInfo(baseDirectory);
        while (directory != null)
        {
            string candidate = Path.Combine(
                directory.FullName,
                "source",
                "XeniaManager.Xemu",
                "xboxd_final.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static string GetUserCatalogPath()
        => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Xemu-Xenia-manager",
            "xboxd_user_entries.json");

    private static async Task WriteCatalogFileAsync(
        string path,
        IReadOnlyList<XboxGameCatalogEntry> entries,
        CancellationToken cancellationToken)
    {
        string fullPath = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(fullPath)
                           ?? throw new InvalidOperationException("The game catalog file has no parent directory.");
        Directory.CreateDirectory(directory);

        string temporaryPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            string json = JsonSerializer.Serialize(entries, CatalogWriteOptions) + Environment.NewLine;
            await File.WriteAllTextAsync(
                temporaryPath,
                json,
                new UTF8Encoding(false),
                cancellationToken);
            File.Move(temporaryPath, fullPath, true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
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
            XboxGameCatalogEntry? catalogEntry = gameName.Length == 8 && IsHex(gameName)
                ? FindCatalogEntry(gameName)
                : gameName.Contains('/') || gameName.Contains('_')
                    ? FindCatalogEntry(tag: gameName)
                    : FindCatalogEntry(gameName: gameName);
            return (null, catalogEntry?.TitleId);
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
        if (string.IsNullOrWhiteSpace(tag))
        {
            return null;
        }

        string normalized = NormalizeTag(tag);
        if (!normalized.Contains('/'))
        {
            return null;
        }

        if (_tagToTitleId.TryGetValue(normalized, out string? id))
        {
            return id;
        }

        return FindCatalogEntry(tag: normalized)?.TitleId;
    }

    public string? GetTagFromTitleId(string titleId)
    {
        if (string.IsNullOrEmpty(titleId))
        {
            return null;
        }

        if (_titleIdToFolder.TryGetValue(titleId.ToLowerInvariant(), out string? folder))
        {
            return folder;
        }

        return FindCatalogEntry(titleId)?.Tag;
    }

    public XboxGameCatalogEntry? FindCatalogEntry(
        string? titleId = null,
        string? tag = null,
        string? gameName = null)
    {
        string normalizedTitleId = NormalizeCatalogTitleId(titleId);
        string normalizedTag = NormalizeTag(tag);
        string normalizedName = string.IsNullOrWhiteSpace(gameName) ? "" : NormalizeName(gameName);
        List<XboxGameCatalogEntry> entries = GameCatalog.Value;

        if (normalizedName.Length > 0)
        {
            List<XboxGameCatalogEntry> nameMatches = entries
                .Where(entry =>
                    NormalizeName(entry.Name ?? "") == normalizedName
                    || (entry.Aliases ?? new List<string>())
                    .Any(alias => NormalizeName(alias) == normalizedName))
                .ToList();
            if (nameMatches.Count == 1)
            {
                return IdentifiersAgree(nameMatches[0], normalizedTitleId, normalizedTag)
                    ? nameMatches[0]
                    : null;
            }

            if (nameMatches.Count > 1)
            {
                List<XboxGameCatalogEntry> identifiedMatches = nameMatches
                    .Where(entry => IdentifiersAgree(entry, normalizedTitleId, normalizedTag))
                    .ToList();
                return identifiedMatches.Count == 1 ? identifiedMatches[0] : null;
            }
        }

        if (normalizedTitleId.Length == 0 && normalizedTag.Length == 0)
        {
            return null;
        }

        List<XboxGameCatalogEntry> identifierMatches = entries
            .Where(entry =>
                (normalizedTitleId.Length == 0 || NormalizeCatalogTitleId(entry.TitleId) == normalizedTitleId)
                && (normalizedTag.Length == 0 || NormalizeTag(entry.Tag) == normalizedTag))
            .ToList();
        return identifierMatches.Count == 1 ? identifierMatches[0] : null;
    }

    public IReadOnlyList<XboxGameCatalogEntry> SearchCatalog(string query)
    {
        string normalizedQuery = NormalizeName(query);
        if (normalizedQuery.Length == 0)
        {
            return Array.Empty<XboxGameCatalogEntry>();
        }

        string[] terms = normalizedQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return GameCatalog.Value
            .Select(entry => new
            {
                Entry = entry,
                Name = NormalizeName(entry.Name ?? string.Empty),
                Aliases = (entry.Aliases ?? new List<string>())
                    .Select(NormalizeName)
                    .ToArray(),
                Summary = NormalizeName(entry.Summary ?? string.Empty),
                Identifiers = NormalizeName($"{entry.TitleId} {entry.Tag}")
            })
            .Where(match => CatalogTextMatches(match.Name, normalizedQuery, terms)
                            || match.Aliases.Any(alias => CatalogTextMatches(alias, normalizedQuery, terms))
                            || CatalogTextMatches(match.Summary, normalizedQuery, terms)
                            || CatalogTextMatches(match.Identifiers, normalizedQuery, terms))
            .OrderBy(match => match.Name == normalizedQuery
                ? 0
                : match.Name.StartsWith(normalizedQuery, StringComparison.Ordinal)
                    ? 1
                    : match.Name.Contains(normalizedQuery, StringComparison.Ordinal)
                        ? 2
                        : match.Aliases.Any(alias => CatalogTextMatches(alias, normalizedQuery, terms))
                            ? 3
                            : 4)
            .ThenBy(match => match.Name, StringComparer.Ordinal)
            .Take(50)
            .Select(match => match.Entry)
            .ToList();
    }

    private static bool CatalogTextMatches(string value, string query, IReadOnlyList<string> terms)
        => value.Contains(query, StringComparison.Ordinal)
           || terms.All(term => value.Contains(term, StringComparison.Ordinal));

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

            XboxGameCatalogEntry? catalogEntry = FindCatalogEntry(id);
            if (catalogEntry != null)
            {
                return (catalogEntry.Name, GetCompatibilityByTitleId(id).rating, id);
            }

            return (null, null, id);
        }

        // Tag (e.g. "US/067" or "US_067")
        if (input.Contains('/') || input.Contains('_'))
        {
            string normalized = NormalizeTag(input);

            if (_tagToTitleId.TryGetValue(normalized, out string? titleId))
            {
                foreach (TitleEntry t in _titles)
                {
                    if (t.TitleId == titleId)
                    {
                        return (t.Name, t.Rating, t.TitleId);
                    }
                }

                XboxGameCatalogEntry? catalogEntry = FindCatalogEntry(titleId, normalized);
                if (catalogEntry != null)
                {
                    return (catalogEntry.Name, GetCompatibilityByTitleId(titleId).rating, titleId);
                }

                return (null, null, titleId);
            }

            XboxGameCatalogEntry? tagMatch = FindCatalogEntry(tag: normalized);
            if (tagMatch != null)
            {
                string? rating = tagMatch.TitleId == null
                    ? null
                    : GetCompatibilityByTitleId(tagMatch.TitleId).rating;
                return (tagMatch.Name, rating, tagMatch.TitleId);
            }

            return null;
        }

        // Name (fuzzy)
        TitleEntry? entry = FindTitle(input);
        if (entry != null)
        {
            return (entry.Name, entry.Rating, entry.TitleId);
        }

        XboxGameCatalogEntry? catalogMatch = FindCatalogEntry(gameName: input);
        if (catalogMatch != null)
        {
            string? rating = catalogMatch.TitleId == null
                ? null
                : GetCompatibilityByTitleId(catalogMatch.TitleId).rating;
            return (catalogMatch.Name, rating, catalogMatch.TitleId);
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

        XboxGameCatalogEntry? catalogEntry = FindCatalogEntry(gameName: gameName);
        if (catalogEntry != null)
        {
            string? titleId = catalogEntry.TitleId;
            if (!string.IsNullOrWhiteSpace(titleId))
            {
                string byId = Path.Combine(_coversDir, $"{titleId}.jpg");
                if (File.Exists(byId))
                {
                    return byId;
                }

                string byIdPng = Path.Combine(_coversDir, $"{titleId}.png");
                if (File.Exists(byIdPng))
                {
                    return byIdPng;
                }
            }

            if (!string.IsNullOrWhiteSpace(catalogEntry.Tag))
            {
                string tag = NormalizeTag(catalogEntry.Tag).Replace('/', '_');
                string byTag = Path.Combine(_coversDir, $"{tag}.jpg");
                if (File.Exists(byTag))
                {
                    return byTag;
                }

                string byTagPng = Path.Combine(_coversDir, $"{tag}.png");
                if (File.Exists(byTagPng))
                {
                    return byTagPng;
                }
            }
        }

        return null;
    }

    public string? GetBackCoverPath(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return null;
        }

        string fileName = tag.Replace('/', '_').Replace('\\', '_');
        string path = Path.Combine(_coversDir, $"{fileName}_back.jpg");
        return File.Exists(path) ? path : null;
    }

    public async Task<string?> DownloadBackCoverAsync(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return null;
        }

        string? existingPath = GetBackCoverPath(tag);
        if (existingPath != null)
        {
            return existingPath;
        }

        string fileName = tag.Replace('/', '_').Replace('\\', '_');
        string localPath = Path.Combine(_coversDir, $"{fileName}_back.jpg");
        string url = $"{XdbBase}titles/{tag}/cover_back.jpg";
        byte[] imageBytes = await Client.GetByteArrayAsync(url);
        if (imageBytes.Length <= 100)
        {
            throw new InvalidDataException($"The back-cover artwork response for '{tag}' was incomplete.");
        }

        Directory.CreateDirectory(_coversDir);
        await File.WriteAllBytesAsync(localPath, imageBytes);
        return localPath;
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
            folder = GetTagFromTitleId(titleId);
        }
        else
        {
            TitleEntry? entry = FindTitle(gameName);
            if (entry != null)
            {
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
                    folder = GetTagFromTitleId(titleId);
                }
            }
            else
            {
                XboxGameCatalogEntry? catalogEntry = FindCatalogEntry(gameName: gameName);
                if (catalogEntry == null)
                {
                    return;
                }

                titleId = catalogEntry.TitleId;
                folder = catalogEntry.Tag;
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

    public static string NormalizeName(string name)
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

    private static string NormalizeCatalogTitleId(string? id)
        => string.IsNullOrWhiteSpace(id) ? "" : NormalizeTitleId(id);

    private static string NormalizeTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return "";
        }

        string[] parts = tag.Trim().Replace('_', '/').Split('/');
        if (parts.Length != 2)
        {
            return tag.Trim().Replace('_', '/').ToUpperInvariant();
        }

        return $"{parts[0].Trim().ToUpperInvariant()}/{parts[1].Trim()}";
    }

    private static bool IdentifiersAgree(
        XboxGameCatalogEntry entry,
        string normalizedTitleId,
        string normalizedTag)
    {
        string entryTitleId = NormalizeCatalogTitleId(entry.TitleId);
        string entryTag = NormalizeTag(entry.Tag);
        return (normalizedTitleId.Length == 0 || entryTitleId.Length == 0 || entryTitleId == normalizedTitleId)
               && (normalizedTag.Length == 0 || entryTag.Length == 0 || entryTag == normalizedTag);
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