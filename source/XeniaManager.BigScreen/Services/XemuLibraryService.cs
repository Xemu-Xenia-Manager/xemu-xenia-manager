using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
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

        _games = await ScanAllAsync();
        EnrichGames();

        int toDownload = 0;
        foreach (GameEntry game in _games)
        {
            if (game.BoxArtPath == null && toDownload < 20)
            {
                _ = _metadata.DownloadBoxArtAsync(game.Name);
                toDownload++;
            }
        }
    }

    /// <summary>
    /// Re-scans all folders (call after a game session to refresh playtime).
    /// </summary>
    public async Task RefreshAsync()
    {
        _games = await ScanAllAsync();
        EnrichGames();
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
            (string? rating, string? titleId) = _metadata.GetCompatibility(game.Name);
            if (game.CompatibilityStatus == null)
            {
                game.CompatibilityStatus = rating;
            }

            if (game.TitleId == null)
            {
                game.TitleId = titleId;
            }

            if (game.Tag == null && game.TitleId != null)
            {
                game.Tag = _metadata.GetTagFromTitleId(game.TitleId);
            }

            if (game.BoxArtPath == null)
            {
                game.BoxArtPath = _metadata.GetBoxArtPath(game.Name);
            }

            game.Metadata = _metadata;
        }
    }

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