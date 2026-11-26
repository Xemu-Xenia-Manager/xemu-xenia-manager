using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Threading;
using XeniaManager.Database;
using XeniaManager.Database.Models.Xbox;
using XeniaManager.Logging;
using XeniaManager.Xemu;

namespace XeniaManager.BigScreen.Services;

/// <summary>
/// Loads and manages the Xemu game library for BigScreen.
/// Wraps IEmulatorBackend + XemuMetadata, persists folder list to library_state.json.
/// </summary>
public class XemuLibraryService
{
    private readonly IEmulatorBackend _backend;
    private readonly XemuMetadata _metadata;
    private List<string> _folders = new List<string>();
    private List<GameEntry> _games = new List<GameEntry>();
    private readonly Dictionary<string, SavedGameInfo> _savedGameInfo = new Dictionary<string, SavedGameInfo>(StringComparer.Ordinal);
    private XboxDescriptionCatalog? _descriptionCatalog;

    public IEmulatorBackend Backend
    {
        get
        {
            return _backend;
        }
    }

    public XemuMetadata Metadata
    {
        get
        {
            return _metadata;
        }
    }

    public IReadOnlyList<GameEntry> Games
    {
        get
        {
            return _games;
        }
    }

    public bool IsInstalled { get; private set; }

    public XemuLibraryService(IEmulatorBackend backend, XemuMetadata metadata)
    {
        _backend = backend;
        _metadata = metadata;
    }

    /// <summary>
    /// Loads persisted folders, scans all, enriches with metadata. Call once during boot.
    /// </summary>
    public async Task LoadAsync()
    {
        LoadFolders();
        IsInstalled = await _backend.IsInstalledAsync();
        if (!IsInstalled)
        {
            return;
        }

        _metadata.Initialize();
        await _metadata.LoadAsync();
        await LoadDescriptionCatalogAsync();
        LoadSavedGameInfo();

        _games = await ScanAllAsync();
        EnrichGames();

        _ = DownloadMissingArtAsync();
    }

    /// <summary>
    /// Re-scans all folders (call after a game session to refresh playtime).
    /// </summary>
    public async Task RefreshAsync()
    {
        await LoadDescriptionCatalogAsync();
        LoadSavedGameInfo();
        _games = await ScanAllAsync();
        EnrichGames();
        _ = DownloadMissingArtAsync();
    }

    public void AddFolder(string path)
    {
        if (!_folders.Contains(path))
        {
            _folders.Add(path);
            SaveFolders();
        }
    }

    private async Task<List<GameEntry>> ScanAllAsync()
    {
        List<GameEntry> result = new List<GameEntry>();
        foreach (string folder in _folders)
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            result.AddRange(await _backend.ScanLibraryAsync(folder));
        }

        return result
            .GroupBy(g => g.FilePath)
            .Select(g => g.First())
            .ToList();
    }

    private void EnrichGames()
    {
        foreach (GameEntry game in _games)
        {
            (string? nameRating, string? nameTitleId) = _metadata.GetCompatibility(game.Name);
            _savedGameInfo.TryGetValue(XboxDescriptionCatalog.NormalizeName(game.Name), out SavedGameInfo? savedInfo);

            string? descriptionTitleId = null;
            if (_descriptionCatalog != null)
            {
                IReadOnlyList<XboxDescription> descriptions = _descriptionCatalog.FindExactNameMatches(game.Name);
                if (descriptions.Count == 1)
                {
                    descriptionTitleId = descriptions[0].TitleId;
                }
            }

            game.TitleId ??= savedInfo?.TitleId ?? descriptionTitleId ?? nameTitleId;
            game.Tag ??= savedInfo?.Tag;
            game.CompatibilityStatus ??= savedInfo?.CompatibilityStatus;

            if (!string.IsNullOrWhiteSpace(game.TitleId))
            {
                (string? idRating, string? resolvedTitleId) = _metadata.GetCompatibilityByTitleId(game.TitleId);
                game.CompatibilityStatus ??= idRating;
                game.TitleId ??= resolvedTitleId;
            }

            game.CompatibilityStatus ??= nameRating;

            if (game.Tag == null && game.TitleId != null)
            {
                game.Tag = _metadata.GetTagFromTitleId(game.TitleId);
            }

            if (game.BoxArtPath == null)
            {
                game.BoxArtPath = _metadata.GetBoxArtPath(game.TitleId ?? game.Name)
                                  ?? (game.Tag == null ? null : _metadata.GetBoxArtPath(game.Tag));
            }

            game.Metadata = _metadata;
        }
    }

    private async Task LoadDescriptionCatalogAsync()
    {
        if (_descriptionCatalog != null)
        {
            return;
        }

        try
        {
            _descriptionCatalog = await XboxDescriptionDatabase.LoadAsync();
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuLibraryService>("Could not load Xbox descriptions for library metadata matching");
            Logger.LogExceptionDetails<XemuLibraryService>(ex);
        }
    }

    private void LoadSavedGameInfo()
    {
        _savedGameInfo.Clear();
        string path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Xemu-Xenia-manager",
            "game_info.json");
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("Saved game info must be a JSON object.");
            }

            foreach (JsonProperty property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                string key = XboxDescriptionCatalog.NormalizeName(property.Name);
                if (key.Length == 0)
                {
                    continue;
                }

                _savedGameInfo[key] = new SavedGameInfo(
                    GetString(property.Value, "titleId"),
                    GetString(property.Value, "tag"),
                    GetString(property.Value, "compat"));
            }
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuLibraryService>("Could not load saved Xemu game info");
            Logger.LogExceptionDetails<XemuLibraryService>(ex);
        }
    }

    private async Task DownloadMissingArtAsync()
    {
        int startedDownloads = 0;
        foreach (GameEntry game in _games)
        {
            if (game.BoxArtPath != null || startedDownloads >= 20)
            {
                continue;
            }

            startedDownloads++;
            try
            {
                string artLookup = game.Tag ?? game.TitleId ?? game.Name;
                await _metadata.DownloadBoxArtAsync(artLookup);
                string? artPath = _metadata.GetBoxArtPath(game.TitleId ?? game.Name)
                                  ?? (game.Tag == null ? null : _metadata.GetBoxArtPath(game.Tag));
                if (!string.IsNullOrWhiteSpace(artPath))
                {
                    await Dispatcher.UIThread.InvokeAsync(() => game.BoxArtPath = artPath);
                }
            }
            catch (Exception ex)
            {
                Logger.Warning<XemuLibraryService>($"Could not download box art for '{game.Name}'");
                Logger.LogExceptionDetails<XemuLibraryService>(ex);
            }
        }
    }

    private static string? GetString(JsonElement element, string propertyName)
        => element.TryGetProperty(propertyName, out JsonElement value)
           && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private sealed record SavedGameInfo(string? TitleId, string? Tag, string? CompatibilityStatus);

    private void LoadFolders()
    {
        try
        {
            string path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Xemu-Xenia-manager", "library_state.json");
            if (!File.Exists(path))
            {
                return;
            }

            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.TryGetProperty("Folders", out JsonElement folders))
            {
                _folders = folders.EnumerateArray()
                    .Select(e => e.GetString() ?? "")
                    .Where(s => !string.IsNullOrEmpty(s))
                    .ToList();
            }
        }
        catch { }
    }

    private void SaveFolders()
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Xemu-Xenia-manager");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "library_state.json");

            // Read existing state, update only Folders, preserve the rest
            object state;
            if (File.Exists(path))
            {
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
                Dictionary<string, object> dict = new Dictionary<string, object>();
                foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
                {
                    dict[prop.Name] = prop.Value.Clone();
                }

                dict["Folders"] = _folders.Select(f => (object)f).ToList();
                state = dict;
            }
            else
            {
                state = new Dictionary<string, object>
                {
                    ["Folders"] = _folders
                };
            }

            File.WriteAllText(path,
                JsonSerializer.Serialize(state, new JsonSerializerOptions
                {
                    WriteIndented = true
                }));
        }
        catch { }
    }
}