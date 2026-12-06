using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.Controls;
using XeniaManager.Database;
using XeniaManager.Database.Models.Xbox;
using XeniaManager.Logging;
using XeniaManager.Services;
using XeniaManager.Xemu;

namespace XeniaManager.ViewModels.Pages;

public enum XemuLibraryViewMode
{
    Grid,
    Carousel,
    List
}

public partial class XemuLibraryPageViewModel : ObservableObject
{
    private readonly XemuBackend _backend;
    private readonly XemuMetadata _metadata;

    private List<GameEntry> _allGames = new List<GameEntry>();
    private List<string> _folders = new List<string>();
    private readonly HashSet<string> _excludedGamePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _backCoverLoads = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private bool _loadingLibraryState;

    [ObservableProperty] private ObservableCollection<GameEntry> _games = new ObservableCollection<GameEntry>();

    [ObservableProperty] private string _searchQuery = "";

    [ObservableProperty] private string _gamesFolder = "";

    [ObservableProperty] private bool _isScanning;

    [ObservableProperty] private string _footerSummary = "";

    [ObservableProperty] private string _sortKey = "name";

    [ObservableProperty] private bool _sortAscending = true;

    [ObservableProperty] private double _zoomLevel = 1.0;

    [ObservableProperty] private bool _isInstalled;

    [ObservableProperty] private XemuLibraryViewMode _viewMode = XemuLibraryViewMode.Grid;

    [ObservableProperty] private bool _hasSelectedGames;

    [ObservableProperty] private string _selectedGamesCountText = "";

    [ObservableProperty] private string _selectedGameName = "";

    public double CardWidth
    {
        get
        {
            return 150 * ZoomLevel;
        }
    }

    public double CardHeight
    {
        get
        {
            return 215 * ZoomLevel;
        }
    }

    public bool IsGridView
    {
        get
        {
            return ViewMode == XemuLibraryViewMode.Grid;
        }
    }

    public bool IsCarouselView
    {
        get
        {
            return ViewMode == XemuLibraryViewMode.Carousel;
        }
    }

    public bool IsListView
    {
        get
        {
            return ViewMode == XemuLibraryViewMode.List;
        }
    }

    partial void OnZoomLevelChanged(double value)
    {
        OnPropertyChanged(nameof(CardWidth));
        OnPropertyChanged(nameof(CardHeight));
        if (!_loadingLibraryState)
        {
            SaveLibraryState();
        }
    }

    partial void OnViewModeChanged(XemuLibraryViewMode value)
    {
        OnPropertyChanged(nameof(IsGridView));
        OnPropertyChanged(nameof(IsCarouselView));
        OnPropertyChanged(nameof(IsListView));
    }

    public void CycleViewMode()
    {
        ViewMode = GetNextViewMode(ViewMode);
        SaveLibraryState();
    }

    internal static XemuLibraryViewMode GetNextViewMode(XemuLibraryViewMode viewMode)
        => viewMode switch
        {
            XemuLibraryViewMode.Grid => XemuLibraryViewMode.Carousel,
            XemuLibraryViewMode.Carousel => XemuLibraryViewMode.List,
            _ => XemuLibraryViewMode.Grid
        };

    internal static int WrapIndex(int currentIndex, int offset, int itemCount)
    {
        if (itemCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(itemCount), "At least one game is required.");
        }

        if (currentIndex < 0)
        {
            return 0;
        }

        long wrappedIndex = ((long)currentIndex + offset) % itemCount;
        return (int)((wrappedIndex + itemCount) % itemCount);
    }

    public XemuLibraryPageViewModel()
    {
        _backend = App.Services.GetRequiredService<XemuBackend>();
        _metadata = new XemuMetadata();
        _gamesFolder = GetDefaultFolder();
        _ = InitializeAsync();
    }

    private static string GetDefaultFolder()
        => "";

    private async Task InitializeAsync()
    {
        LoadLibraryState();

        Dictionary<string, object>? config = await _backend.ReadGlobalConfigAsync();
        string? coversDir = null;
        if (config != null && config.TryGetValue("general.covers_dir", out object? cd))
        {
            coversDir = cd?.ToString();
        }

        _metadata.Initialize(coversDir);

        try { await _metadata.LoadAsync(); }
        catch { }

        IsInstalled = await _backend.IsInstalledAsync();
        await LoadGamesAsync();
    }

    [RelayCommand]
    private async Task LoadGamesAsync()
    {
        IsScanning = true;
        try
        {
            _allGames = new List<GameEntry>();

            foreach (string folder in _folders)
            {
                if (Directory.Exists(folder))
                {
                    List<GameEntry> games = await _backend.ScanLibraryAsync(folder);
                    _allGames.AddRange(games);
                }
            }

            _allGames = _allGames
                .GroupBy(g => g.FilePath)
                .Select(g => g.First())
                .Where(g => !_excludedGamePaths.Contains(XemuLibraryState.NormalizeGamePath(g.FilePath)))
                .ToList();

            foreach (GameEntry game in _allGames)
            {
                (string? rating, string? titleId) = _metadata.GetCompatibility(game.Name);
                game.CompatibilityStatus = rating;
                game.TitleId = titleId;
                game.Tag = titleId != null ? _metadata.GetTagFromTitleId(titleId) : null;
                game.BoxArtPath = _metadata.GetBoxArtPath(game.Name);
                game.Metadata = _metadata;
            }

            LoadGameInfo();
            ApplyFilter();
            _ = DownloadMissingArtAsync();
            SaveGameInfo();
        }
        finally
        {
            IsScanning = false;
        }
    }

    private async Task DownloadMissingArtAsync()
    {
        List<GameEntry> missing = _allGames.Where(g => g.BoxArtPath == null).ToList();
        foreach (GameEntry game in missing)
        {
            try
            {
                await _metadata.DownloadBoxArtAsync(game.Name);
                game.BoxArtPath = _metadata.GetBoxArtPath(game.Name);
            }
            catch { }
        }

        UpdateFooterSummary();
    }

    public async Task EnsureBackCoverLoadedAsync(GameEntry game)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (!string.IsNullOrWhiteSpace(game.BackCoverPath))
        {
            return;
        }

        string? tag = game.Tag;
        if (string.IsNullOrWhiteSpace(tag) && !string.IsNullOrWhiteSpace(game.TitleId))
        {
            tag = _metadata.GetTagFromTitleId(game.TitleId);
            game.Tag = tag;
        }

        if (string.IsNullOrWhiteSpace(tag) || !_backCoverLoads.Add(tag))
        {
            return;
        }

        try
        {
            game.BackCoverPath = _metadata.GetBackCoverPath(tag)
                                 ?? await _metadata.DownloadBackCoverAsync(tag);
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuLibraryPageViewModel>($"Could not load the back cover for '{game.Name}'.");
            Logger.LogExceptionDetails<XemuLibraryPageViewModel>(ex);
        }
        finally
        {
            _backCoverLoads.Remove(tag);
        }
    }

    [RelayCommand]
    private async Task ScanDirectoryAsync()
    {
        Window? window = App.MainWindow;
        if (window == null)
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(window);
        if (topLevel == null)
        {
            return;
        }

        IReadOnlyList<IStorageFolder>? folders = await topLevel.StorageProvider.OpenFolderPickerAsync(
            new FolderPickerOpenOptions
            {
                Title = "Select Xemu Games Folder",
                AllowMultiple = false
            });

        if (folders != null && folders.Count > 0)
        {
            _folders = new List<string>
            {
                folders[0].Path.LocalPath
            };
            GamesFolder = _folders[0];
            SaveLibraryState();
            await LoadGamesAsync();
        }
    }

    [RelayCommand]
    private async Task AddDirectoryAsync()
    {
        Window? window = App.MainWindow;
        if (window == null)
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(window);
        if (topLevel == null)
        {
            return;
        }

        IReadOnlyList<IStorageFolder>? folders = await topLevel.StorageProvider.OpenFolderPickerAsync(
            new FolderPickerOpenOptions
            {
                Title = "Add Xemu Games Folder",
                AllowMultiple = false
            });

        if (folders != null && folders.Count > 0)
        {
            string path = folders[0].Path.LocalPath;
            if (!_folders.Contains(path))
            {
                _folders.Add(path);
                GamesFolder = string.Join(" | ", _folders);
                SaveLibraryState();
                await LoadGamesAsync();
            }
        }
    }

    [RelayCommand]
    private async Task AddFilesFromDropAsync(List<string> paths)
    {
        int added = 0;
        List<string> unexcludedPaths = new List<string>();

        foreach (string path in paths)
        {
            if (!XemuLibraryState.IsSupportedGameImage(path))
            {
                continue;
            }

            if (!File.Exists(path))
            {
                continue;
            }

            string folder = Path.GetDirectoryName(path) ?? "";
            if (!string.IsNullOrEmpty(folder) && !_folders.Contains(folder))
            {
                _folders.Add(folder);
                added++;
            }

            string normalizedPath = XemuLibraryState.NormalizeGamePath(path);
            if (_excludedGamePaths.Remove(normalizedPath))
            {
                unexcludedPaths.Add(normalizedPath);
            }
        }

        if (added > 0)
        {
            GamesFolder = string.Join(" | ", _folders);
        }

        if (!SaveLibraryState())
        {
            foreach (string path in unexcludedPaths)
            {
                _excludedGamePaths.Add(path);
            }

            await App.Services.GetRequiredService<IMessageBoxService>().ShowErrorAsync(
                "Could Not Add Game",
                "The library change could not be saved.");
            return;
        }

        await LoadGamesAsync();
    }

    [RelayCommand]
    private async Task AddFileAsync()
    {
        Window? window = App.MainWindow;
        if (window == null)
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(window);
        if (topLevel == null)
        {
            return;
        }

        IReadOnlyList<IStorageFile>? files = await topLevel.StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = "Add Xemu Game File",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("Xbox ISOs")
                    {
                        Patterns = new[]
                        {
                            "*.iso", "*.xiso"
                        }
                    }
                }
            });

        if (files != null && files.Count > 0)
        {
            string path = files[0].Path.LocalPath;
            string folder = Path.GetDirectoryName(path) ?? "";
            string normalizedPath = XemuLibraryState.NormalizeGamePath(path);
            bool wasExcluded = _excludedGamePaths.Remove(normalizedPath);

            if (!string.IsNullOrEmpty(folder) && !_folders.Contains(folder))
            {
                _folders.Add(folder);
                GamesFolder = string.Join(" | ", _folders);
            }

            if (!SaveLibraryState())
            {
                if (wasExcluded)
                {
                    _excludedGamePaths.Add(normalizedPath);
                }

                await App.Services.GetRequiredService<IMessageBoxService>().ShowErrorAsync(
                    "Could Not Add Game",
                    "The library change could not be saved.");
                return;
            }

            await LoadGamesAsync();
        }
    }

    [RelayCommand]
    private void RemoveInvalidGames()
    {
        int removed = 0;
        for (int i = _allGames.Count - 1; i >= 0; i--)
        {
            if (!File.Exists(_allGames[i].FilePath))
            {
                _allGames.RemoveAt(i);
                removed++;
            }
        }

        if (removed > 0)
        {
            ApplyFilter();
            SaveLibraryState();
        }
    }

    [RelayCommand]
    private async Task LaunchGameAsync(GameEntry? game)
    {
        if (game == null)
        {
            return;
        }

        try
        {
            await _backend.LaunchGameAsync(game);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Launch] Failed: {ex.Message}");
        }
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        IEnumerable<GameEntry> filtered = _allGames;

        if (!string.IsNullOrEmpty(SearchQuery))
        {
            filtered = filtered.Where(g => g.Name.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase));
        }

        filtered = ApplySorting(filtered);

        Games = new ObservableCollection<GameEntry>(filtered);
        UpdateFooterSummary();
    }

    public void ApplySort()
    {
        ApplyFilter();
        SaveLibraryState();
    }

    private IEnumerable<GameEntry> ApplySorting(IEnumerable<GameEntry> games)
    {
        switch (SortKey)
        {
            case "compat":
                if (SortAscending)
                {
                    return games.OrderBy(g => GetCompatRank(g.CompatibilityStatus));
                }

                return games.OrderByDescending(g => GetCompatRank(g.CompatibilityStatus));

            case "titleId":
                if (SortAscending)
                {
                    return games.OrderBy(g => g.TitleId ?? "", StringComparer.OrdinalIgnoreCase);
                }

                return games.OrderByDescending(g => g.TitleId ?? "", StringComparer.OrdinalIgnoreCase);

            case "lastPlayed":
                if (SortAscending)
                {
                    return games.OrderBy(g => g.LastPlayed ?? DateTime.MinValue);
                }

                return games.OrderByDescending(g => g.LastPlayed ?? DateTime.MinValue);

            case "timePlayed":
                if (SortAscending)
                {
                    return games.OrderBy(g => g.TimePlayed);
                }

                return games.OrderByDescending(g => g.TimePlayed);

            default:
                if (SortAscending)
                {
                    return games.OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase);
                }

                return games.OrderByDescending(g => g.Name, StringComparer.OrdinalIgnoreCase);
        }
    }

    private static int GetCompatRank(string? status)
    {
        return status?.ToLowerInvariant() switch
        {
            "perfect" => 5,
            "playable" or "ingame" or "great" => 4,
            "starts" or "menu" => 3,
            "intro" or "boot" => 2,
            "broken" or "no boot" or "crash" => 1,
            _ => 0
        };
    }

    private void UpdateFooterSummary()
    {
        if (_allGames.Count == 0)
        {
            FooterSummary = "0 Xbox Games";
            return;
        }

        Dictionary<string, int> counts = _allGames
            .GroupBy(g => g.CompatibilityStatus?.ToLowerInvariant() ?? "unknown")
            .ToDictionary(g => g.Key, g => g.Count());

        List<string> parts = new List<string>();

        if (counts.TryGetValue("broken", out int broken))
        {
            parts.Add($"🔴 {broken}");
        }

        if (counts.TryGetValue("intro", out int intro))
        {
            parts.Add($"🟠 {intro}");
        }

        if (counts.TryGetValue("starts", out int starts))
        {
            parts.Add($"🟡 {starts}");
        }

        if (counts.TryGetValue("playable", out int playable))
        {
            parts.Add($"🟢 {playable}");
        }

        if (counts.TryGetValue("perfect", out int perfect))
        {
            parts.Add($"🔵 {perfect}");
        }

        int unknown = _allGames.Count(g =>
            string.IsNullOrEmpty(g.CompatibilityStatus) ||
            !counts.ContainsKey(g.CompatibilityStatus.ToLowerInvariant()));
        if (unknown > 0)
        {
            parts.Add($"⚪ {unknown}");
        }

        int total = _allGames.Count;
        FooterSummary = parts.Count > 0
            ? string.Join("  ", parts) + $"  |  {total} Xbox Games"
            : $"{total} Xbox Games";
    }

    public async Task RefreshGameArtAsync(GameEntry game)
    {
        if (!string.IsNullOrEmpty(game.TitleId))
        {
            await _metadata.DownloadBoxArtAsync(game.TitleId);
            game.BoxArtPath = _metadata.GetBoxArtPath(game.TitleId);
            if (game.BoxArtPath == null)
            {
                game.BoxArtPath = _metadata.GetBoxArtPath(game.Name);
            }
        }

        if (game.BoxArtPath == null)
        {
            await _metadata.DownloadBoxArtAsync(game.Name);
            game.BoxArtPath = _metadata.GetBoxArtPath(game.Name);
        }

        (string? rating, string? titleId) = _metadata.GetCompatibility(game.Name);
        if (rating != null)
        {
            game.CompatibilityStatus = rating;
        }

        if (titleId != null && string.IsNullOrEmpty(game.TitleId))
        {
            game.TitleId = titleId;
        }

        Games = new ObservableCollection<GameEntry>(_allGames);
        UpdateFooterSummary();
    }

    // ─── Multiselect ─────────────────────────────────────────────

    public void NotifySelectionChanged()
    {
        List<GameEntry> selected = _allGames.Where(g => g.IsSelected).ToList();
        int count = selected.Count;
        HasSelectedGames = count > 0;
        SelectedGamesCountText = count == 1 ? selected[0].Name : $"{count} games selected";
        SelectedGameName = count == 1 ? selected[0].Name : "";
    }

    [RelayCommand]
    private void ClearSelection()
    {
        foreach (GameEntry game in _allGames)
        {
            game.IsSelected = false;
        }

        NotifySelectionChanged();
    }

    [RelayCommand]
    private async Task RemoveSelectedAsync()
    {
        List<GameEntry> selected = _allGames.Where(g => g.IsSelected).ToList();
        if (!TryRemoveGamesFromLibrary(selected))
        {
            await App.Services.GetRequiredService<IMessageBoxService>().ShowErrorAsync(
                "Could Not Remove Games",
                "The library changes could not be saved. The selected games are still in the library.");
            return;
        }

        ClearSelection();
    }

    public async Task RemoveFromLibraryAsync(GameEntry game)
    {
        if (!TryRemoveGamesFromLibrary(new[]
            {
                game
            }))
        {
            await App.Services.GetRequiredService<IMessageBoxService>().ShowErrorAsync(
                "Could Not Remove Game",
                "The library change could not be saved. The game is still in the library.");
        }
    }

    private bool TryRemoveGamesFromLibrary(IEnumerable<GameEntry> games)
    {
        List<GameEntry> entries = games.Distinct().ToList();
        if (entries.Count == 0)
        {
            return true;
        }

        List<string> newlyExcludedPaths = entries
            .Select(game => XemuLibraryState.NormalizeGamePath(game.FilePath))
            .Where(path => _excludedGamePaths.Add(path))
            .ToList();

        if (!SaveLibraryState())
        {
            foreach (string path in newlyExcludedPaths)
            {
                _excludedGamePaths.Remove(path);
            }

            return false;
        }

        foreach (GameEntry game in entries)
        {
            _allGames.Remove(game);
            game.IsSelected = false;
        }

        ApplyFilter();
        SaveGameInfo();
        NotifySelectionChanged();
        return true;
    }

    public async Task DeleteGameFileAsync(GameEntry game)
    {
        string fullPath = XemuLibraryState.NormalizeGamePath(game.FilePath);
        if (!XemuLibraryState.IsSupportedGameImage(fullPath))
        {
            await App.Services.GetRequiredService<IMessageBoxService>().ShowErrorAsync(
                "Unsupported Game File",
                "Only .iso and .xiso game files can be permanently deleted from this menu.");
            return;
        }

        if (!File.Exists(fullPath))
        {
            await App.Services.GetRequiredService<IMessageBoxService>().ShowErrorAsync(
                "Game File Not Found",
                "The selected game file no longer exists. Use Remove From Library to clear its library entry.");
            return;
        }

        IMessageBoxService messageBoxService = App.Services.GetRequiredService<IMessageBoxService>();
        bool confirmed = await messageBoxService.ShowConfirmationAsync(
            "Permanently Delete Game File?",
            $"This permanently deletes the game image from disk and cannot be undone.\n\n{fullPath}");
        if (!confirmed)
        {
            return;
        }

        try
        {
            File.Delete(fullPath);
            _excludedGamePaths.Remove(fullPath);
            _allGames.Remove(game);
            game.IsSelected = false;
            ApplyFilter();
            SaveGameInfo();
            NotifySelectionChanged();
            if (!SaveLibraryState())
            {
                Logger.Error<XemuLibraryPageViewModel>(
                    $"Deleted '{fullPath}', but could not save the updated library state.");
                await messageBoxService.ShowErrorAsync(
                    "Game File Deleted",
                    "The game file was deleted, but the library state could not be saved. Rescan the library to refresh it.");
                return;
            }
        }
        catch (Exception ex)
        {
            Logger.Error<XemuLibraryPageViewModel>($"Could not delete game file '{fullPath}'.");
            Logger.LogExceptionDetails<XemuLibraryPageViewModel>(ex);
            await messageBoxService.ShowErrorAsync("Could Not Delete Game File", ex.Message);
        }
    }

    public async Task<bool> RenameGameAsync(GameEntry game)
    {
        string? lookupInput = await XemuGameNameDialog.ShowAsync(game.Name);
        if (string.IsNullOrWhiteSpace(lookupInput))
        {
            return false;
        }

        (string? name, string? rating, string? titleId)? lookup = _metadata.Lookup(lookupInput);
        if (lookup == null)
        {
            await App.Services.GetRequiredService<IMessageBoxService>().ShowWarningAsync(
                "Game Not Found",
                "No matching game was found. Try a game name, Title ID, or XDB tag.");
            return false;
        }

        string? newName = lookup.Value.name;

        if (string.IsNullOrWhiteSpace(newName))
        {
            await App.Services.GetRequiredService<IMessageBoxService>().ShowWarningAsync(
                "Game Name Not Resolved",
                "Could not resolve a game name for that Title ID or tag.");
            return false;
        }

        string? resolvedTitleId = lookup.Value.titleId ?? game.TitleId;
        string safeFileName = XemuGameFileName.FromTitle(newName);
        if (string.IsNullOrWhiteSpace(safeFileName))
        {
            await App.Services.GetRequiredService<IMessageBoxService>().ShowWarningAsync(
                "Invalid Game Name",
                "The resolved game title cannot be used as a file name.");
            return false;
        }

        if (!File.Exists(game.FilePath))
        {
            await App.Services.GetRequiredService<IMessageBoxService>().ShowErrorAsync(
                "Game File Not Found",
                $"The game file could not be found: {Path.GetFileName(game.FilePath)}");
            return false;
        }

        string targetPath = Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(game.FilePath))!,
            safeFileName + Path.GetExtension(game.FilePath));
        IMessageBoxService messageBoxService = App.Services.GetRequiredService<IMessageBoxService>();
        bool confirmed = await messageBoxService.ShowConfirmationAsync(
            "Change Game Name?",
            $"Game: {newName}\nTitle ID: {resolvedTitleId ?? "Unknown"}\n\nRename the game file to:\n{targetPath}");
        if (!confirmed)
        {
            return false;
        }

        try
        {
            string originalName = game.Name;
            string originalId = game.Id;
            string originalPath = game.FilePath;
            XemuGameRenameResult result = XemuGameRenameService.Rename(
                game,
                newName,
                lookup.Value.rating,
                resolvedTitleId,
                _metadata);
            string? identityMigrationWarning = null;
            try
            {
                await _backend.MigrateGameIdentityAsync(originalPath, originalId, originalName, game);
            }
            catch (Exception ex)
            {
                Logger.Warning<XemuLibraryPageViewModel>(
                    "The game was renamed, but its saved settings or playtime could not be migrated.");
                Logger.LogExceptionDetails<XemuLibraryPageViewModel>(ex);
                identityMigrationWarning =
                    $"{Environment.NewLine}Saved settings or playtime could not be migrated.";
            }

            if (game.BoxArtPath == null)
            {
                _ = DownloadBoxArtAsync(game);
            }

            ApplyFilter();
            NotifySelectionChanged();
            SaveGameInfo();
            await messageBoxService.ShowInfoAsync(
                "Game Renamed",
                result.FileWasRenamed
                    ? $"Renamed the game file to '{Path.GetFileName(result.FilePath)}'.{identityMigrationWarning}"
                    : $"The game file is already named '{Path.GetFileName(result.FilePath)}'.{identityMigrationWarning}");
            return true;
        }
        catch (Exception ex)
        {
            Logger.Error<XemuLibraryPageViewModel>($"Could not rename game '{game.Name}'.");
            Logger.LogExceptionDetails<XemuLibraryPageViewModel>(ex);
            await messageBoxService.ShowErrorAsync("Could Not Rename Game", ex.Message);
            return false;
        }
    }

    private async Task DownloadBoxArtAsync(GameEntry game)
    {
        try
        {
            await _metadata.DownloadBoxArtAsync(game.TitleId ?? game.Name);
            game.BoxArtPath = _metadata.GetBoxArtPath(game.TitleId ?? game.Name)
                              ?? _metadata.GetBoxArtPath(game.Name);
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuLibraryPageViewModel>($"Could not download box art for '{game.Name}'.");
            Logger.LogExceptionDetails<XemuLibraryPageViewModel>(ex);
        }
    }

    public void OpenGameInfo(GameEntry game) => App.Services.GetRequiredService<NavigationService>().NavigateToGameInfo(game);

    [RelayCommand]
    private void OpenSelectedSettings()
    {
        GameEntry? game = _allGames.FirstOrDefault(g => g.IsSelected);
        if (game != null)
        {
            App.Services.GetRequiredService<NavigationService>().NavigateToPerGameSettings(game);
        }
    }

    [RelayCommand]
    private void OpenSelectedGameInfo()
    {
        GameEntry? game = _allGames.FirstOrDefault(g => g.IsSelected);
        if (game != null)
        {
            OpenGameInfo(game);
        }
    }

    // ─── Persistence ─────────────────────────────────────────────

    private static string LibraryStatePath
    {
        get
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Xemu-Xenia-manager", "library_state.json");
        }
    }

    public bool SaveLibraryState()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LibraryStatePath)!);
            var state = new
            {
                Folders = _folders,
                Zoom = ZoomLevel,
                SortKey = SortKey,
                SortAscending = SortAscending,
                ViewMode = ViewMode.ToString(),
                IsGridView = IsGridView,
                ExcludedGamePaths = _excludedGamePaths.OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray()
            };
            File.WriteAllText(LibraryStatePath, JsonSerializer.Serialize(state, new JsonSerializerOptions
            {
                WriteIndented = true
            }));
            return true;
        }
        catch (Exception ex)
        {
            Logger.Error<XemuLibraryPageViewModel>("Could not save Xemu library state.");
            Logger.LogExceptionDetails<XemuLibraryPageViewModel>(ex);
            return false;
        }
    }

    private void LoadLibraryState()
    {
        _loadingLibraryState = true;
        try
        {
            if (!File.Exists(LibraryStatePath))
            {
                return;
            }

            string json = File.ReadAllText(LibraryStatePath);
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            _excludedGamePaths.Clear();
            foreach (string path in XemuLibraryState.ReadExcludedGamePaths(root))
            {
                _excludedGamePaths.Add(path);
            }

            if (root.TryGetProperty("Folders", out JsonElement folders))
            {
                _folders = folders.EnumerateArray()
                    .Select(e => e.GetString() ?? "")
                    .Where(s => !string.IsNullOrEmpty(s))
                    .ToList();
                GamesFolder = string.Join(" | ", _folders);
            }

            if (root.TryGetProperty("Zoom", out JsonElement zoom))
            {
                ZoomLevel = zoom.GetDouble();
            }

            if (root.TryGetProperty("SortKey", out JsonElement sortKey))
            {
                SortKey = sortKey.GetString() ?? "name";
            }

            if (root.TryGetProperty("SortAscending", out JsonElement sortAsc))
            {
                SortAscending = sortAsc.GetBoolean();
            }

            if (root.TryGetProperty("ViewMode", out JsonElement viewMode)
                && viewMode.ValueKind == JsonValueKind.String
                && Enum.TryParse(viewMode.GetString(), true, out XemuLibraryViewMode parsedViewMode))
            {
                ViewMode = parsedViewMode;
            }
            else if (root.TryGetProperty("IsGridView", out JsonElement gridView))
            {
                ViewMode = gridView.GetBoolean()
                    ? XemuLibraryViewMode.Grid
                    : XemuLibraryViewMode.List;
            }
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuLibraryPageViewModel>("Could not load Xemu library state.");
            Logger.LogExceptionDetails<XemuLibraryPageViewModel>(ex);
        }
        finally
        {
            _loadingLibraryState = false;
        }
    }

    private static string GameInfoPath
    {
        get
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Xemu-Xenia-manager", "game_info.json");
        }
    }

    public bool SaveGameInfo()
    {
        try
        {
            Dictionary<string, object> dict = new Dictionary<string, object>();
            foreach (GameEntry game in _allGames)
            {
                if (game.TitleId != null || game.Tag != null || game.CompatibilityStatus != null)
                {
                    dict[game.Name] = new
                    {
                        titleId = game.TitleId,
                        tag = game.Tag,
                        compat = game.CompatibilityStatus
                    };
                }
            }

            File.WriteAllText(GameInfoPath, JsonSerializer.Serialize(dict, new JsonSerializerOptions
            {
                WriteIndented = true
            }));
            return true;
        }
        catch (Exception ex)
        {
            Logger.Error<XemuLibraryPageViewModel>("Could not save Xemu game information.");
            Logger.LogExceptionDetails<XemuLibraryPageViewModel>(ex);
            return false;
        }
    }

    private void LoadGameInfo()
    {
        try
        {
            if (!File.Exists(GameInfoPath))
            {
                return;
            }

            string json = File.ReadAllText(GameInfoPath);
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            foreach (GameEntry game in _allGames)
            {
                if (root.TryGetProperty(game.Name, out JsonElement entry))
                {
                    if (entry.TryGetProperty("titleId", out JsonElement tid) && tid.GetString() is string t && !string.IsNullOrEmpty(t))
                    {
                        game.TitleId = t;
                    }

                    if (entry.TryGetProperty("tag", out JsonElement tag) && tag.GetString() is string tg && !string.IsNullOrEmpty(tg))
                    {
                        game.Tag = tg;
                    }

                    if (entry.TryGetProperty("compat", out JsonElement compat) && compat.GetString() is string c && !string.IsNullOrEmpty(c))
                    {
                        game.CompatibilityStatus = c;
                    }

                    if (game.BoxArtPath == null)
                    {
                        if (game.TitleId != null)
                        {
                            game.BoxArtPath = _metadata.GetBoxArtPath(game.TitleId);
                        }

                        if (game.BoxArtPath == null && game.Tag != null)
                        {
                            game.BoxArtPath = _metadata.GetBoxArtPath(game.Tag);
                        }
                    }
                }
            }
        }
        catch { }
    }
}