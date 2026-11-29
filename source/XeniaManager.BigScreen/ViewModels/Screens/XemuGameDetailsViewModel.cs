using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.BigScreen.Models;
using XeniaManager.BigScreen.Models.Settings;
using XeniaManager.BigScreen.Services;
using XeniaManager.BigScreen.Utilities;
using XeniaManager.BigScreen.ViewModels.Items;
using XeniaManager.BigScreen.ViewModels.Modals;
using XeniaManager.Core.Constants;
using XeniaManager.Core.Services;
using XeniaManager.Core.Utilities;
using XeniaManager.Database;
using XeniaManager.Database.Models.Xbox;
using XeniaManager.Logging;
using XeniaManager.Xemu;

namespace XeniaManager.BigScreen.ViewModels.Screens;

/// <summary>
/// Xemu game details overlay (Y on a card). Two tabs: Game Info + Per-Game Settings.
/// </summary>
public partial class XemuGameDetailsViewModel : ScreenViewModel
{
    private readonly XemuLibraryService _libraryService;
    private readonly IEmulatorBackend _backend;
    private readonly IModalService _modalService;
    private readonly XboxDescriptionMatchStore _descriptionMatchStore;
    private readonly XboxDescriptionSourceFileUpdater _descriptionSourceFileUpdater;
    private Task _perGameSettingsLoadTask = Task.CompletedTask;
    private XemuConfigRowViewModel? _editorRow;
    private bool _moreInfoLoaded;
    private bool _descriptionLookupCompleted;
    private int _moreInfoLoadGeneration;

    public ObservableCollection<XemuConfigRowViewModel> PerGameRows { get; } = [];
    public ObservableCollection<GameInfoRow> MoreInfoRows { get; } = [];

    [ObservableProperty] private XemuCardViewModel? _selectedCard;

    [ObservableProperty] private bool _isGameInfoTab = true;

    [ObservableProperty] private bool _isPerGameTab;

    [ObservableProperty] private string _statusMessage = "";

    [ObservableProperty] private bool _isSaveNotificationVisible;
    [ObservableProperty] private string _saveNotificationMessage = "Settings Saved";

    [ObservableProperty] private bool _isTabSelecting = true;
    [ObservableProperty] private int _selectedTabIndex;
    [ObservableProperty] private bool _isMoreInfoExpanded;
    [ObservableProperty] private bool _isLoadingMoreInfo;
    [ObservableProperty] private bool _hasMoreInfoRows;
    [ObservableProperty] private string _moreInfoMessage = string.Empty;

    public bool IsGameInfoHighlighted
    {
        get
        {
            return (IsTabSelecting && SelectedTabIndex == 0) || (!IsTabSelecting && IsGameInfoTab);
        }
    }

    public bool IsPerGameHighlighted
    {
        get
        {
            return (IsTabSelecting && SelectedTabIndex == 1) || (!IsTabSelecting && IsPerGameTab);
        }
    }

    public bool IsPerGameSettingsActive
    {
        get
        {
            return IsPerGameTab && !IsTabSelecting;
        }
    }

    public string ActivateHintText
    {
        get
        {
            return IsTabSelecting ? "Next" : IsGameInfoTab ? "Change Name" : "Activate";
        }
    }

    public string XHintText
    {
        get
        {
            return IsGameInfoTab ? IsMoreInfoExpanded ? "Less Info" : "More Info" : "Save";
        }
    }

    public bool IsXHintVisible
    {
        get
        {
            return !IsTabSelecting;
        }
    }

    public bool HasMoreInfoMessage
    {
        get
        {
            return !string.IsNullOrWhiteSpace(MoreInfoMessage);
        }
    }

    public bool HasStatusMessage
    {
        get
        {
            return !string.IsNullOrWhiteSpace(StatusMessage);
        }
    }

    partial void OnIsTabSelectingChanged(bool value)
    {
        OnPropertyChanged(nameof(IsPerGameSettingsActive));
        NotifyActionHints();
    }

    partial void OnIsGameInfoTabChanged(bool value)
    {
        IsPerGameTab = !value;
        NotifyActionHints();
    }

    partial void OnIsMoreInfoExpandedChanged(bool value) => OnPropertyChanged(nameof(XHintText));

    partial void OnMoreInfoMessageChanged(string value) => OnPropertyChanged(nameof(HasMoreInfoMessage));

    partial void OnStatusMessageChanged(string value) => OnPropertyChanged(nameof(HasStatusMessage));

    private void NotifyActionHints()
    {
        OnPropertyChanged(nameof(ActivateHintText));
        OnPropertyChanged(nameof(XHintText));
        OnPropertyChanged(nameof(IsXHintVisible));
    }

    public event Action<XemuConfigRowViewModel>? RowSelectionChanged;
    public event Action<XemuConfigRowViewModel>? EditorOpened;
    public event Action? EditorClosed;

    public XemuGameDetailsViewModel(
        SettingsViewModel settings,
        IModalService modalService,
        XemuLibraryService libraryService,
        IEmulatorBackend backend)
        : base(settings, modalService)
    {
        _libraryService = libraryService;
        _backend = backend;
        _modalService = modalService;
        _descriptionMatchStore = new XboxDescriptionMatchStore(
            Path.Combine(AppPaths.ConfigDirectory, "xbox-description-matches.json"));
        _descriptionSourceFileUpdater = new XboxDescriptionSourceFileUpdater();
    }

    public void SetCard(XemuCardViewModel card)
    {
        SelectedCard = card;
        PerGameRows.Clear();
        _perGameSettingsLoadTask = Task.CompletedTask;
        InvalidateMoreInfo();
        IsMoreInfoExpanded = false;
        IsGameInfoTab = true;
        IsPerGameTab = false;
        card.EnsureBackCoverLoaded();
        OnPropertyChanged(nameof(CanChangeName));
        IsTabSelecting = true;
        SelectedTabIndex = 0;
        OnPropertyChanged(nameof(IsGameInfoHighlighted));
        OnPropertyChanged(nameof(IsPerGameHighlighted));
        NotifyActionHints();
    }

    public bool HandleTabSelectInput(NavigationCommand command)
    {
        switch (command)
        {
            case NavigationCommand.MoveUp:
            case NavigationCommand.MoveDown:
                SelectedTabIndex = 1 - SelectedTabIndex;
                OnPropertyChanged(nameof(IsGameInfoHighlighted));
                OnPropertyChanged(nameof(IsPerGameHighlighted));
                return true;
            case NavigationCommand.Activate:
                IsTabSelecting = false;
                if (SelectedTabIndex == 0)
                {
                    IsGameInfoTab = true;
                }
                else
                {
                    IsPerGameTab = true;
                }

                OnPropertyChanged(nameof(IsGameInfoHighlighted));
                OnPropertyChanged(nameof(IsPerGameHighlighted));
                return true;
            case NavigationCommand.Back:
                return false; // let InputRouter close the overlay
            default:
                return true;
        }
    }

    public void SelectTab(int index)
    {
        if (index is < 0 or > 1)
        {
            return;
        }

        if (IsPerGameTab && index == 0)
        {
            OnTabExited();
        }

        SelectedTabIndex = index;
        IsTabSelecting = false;
        IsGameInfoTab = index == 0;
        OnPropertyChanged(nameof(IsGameInfoHighlighted));
        OnPropertyChanged(nameof(IsPerGameHighlighted));
    }

    partial void OnIsPerGameTabChanged(bool value)
    {
        IsGameInfoTab = !value;
        OnPropertyChanged(nameof(IsPerGameSettingsActive));
        if (value && PerGameRows.Count == 0 && SelectedCard != null)
        {
            _perGameSettingsLoadTask = LoadPerGameSettingsAsync();
        }

        NotifyActionHints();
    }

    private async Task LoadPerGameSettingsAsync()
    {
        if (SelectedCard == null)
        {
            return;
        }

        try
        {
            Dictionary<string, object> config = await _backend.ReadPerGameConfigAsync(SelectedCard.Game);

            // Pull sys.files from global config as fallback
            Dictionary<string, object> globalConfig = await _backend.ReadGlobalConfigAsync() ?? new Dictionary<string, object>();

            string GetStr(string key, string fallback)
            {
                if (config.TryGetValue(key, out object? val) && val != null && val.ToString() != "")
                {
                    return Convert.ToString(val, CultureInfo.InvariantCulture) ?? fallback;
                }

                if (globalConfig.TryGetValue(key, out object? gval) && gval != null)
                {
                    return Convert.ToString(gval, CultureInfo.InvariantCulture) ?? fallback;
                }

                return fallback;
            }

            bool GetBool(string key, bool fallback)
            {
                if (config.TryGetValue(key, out object? val) && val is bool b)
                {
                    return b;
                }

                if (globalConfig.TryGetValue(key, out object? globalValue) && globalValue is bool globalBool)
                {
                    return globalBool;
                }

                return fallback;
            }

            PerGameRows.Clear();

            // Display
            PerGameRows.Add(new XemuConfigRowViewModel("display.window.startup_size", "Resolution", "Display",
                new[]
                    {
                        "640x480", "720x480", "1280x720", "1280x800", "1280x960", "1920x1080", "2560x1440", "2560x1600", "3840x2160"
                    }
                    .Select(s => new XemuComboBoxOption(s, s)).ToArray(),
                GetStr("display.window.startup_size", "1280x960")));
            PerGameRows.Add(new XemuConfigRowViewModel("display.quality.surface_scale", "Scale", null,
                new[]
                    {
                        "1", "2", "3", "4", "5", "6", "7", "8", "9", "10"
                    }
                    .Select(s => new XemuComboBoxOption(s, s)).ToArray(),
                GetStr("display.quality.surface_scale", "1")));
            PerGameRows.Add(new XemuConfigRowViewModel("display.window.fullscreen_on_startup", "Fullscreen", null,
                GetBool("display.window.fullscreen_on_startup", false)));
            PerGameRows.Add(new XemuConfigRowViewModel("display.window.fullscreen_exclusive", "Exclusive Fullscreen", null,
                GetBool("display.window.fullscreen_exclusive", false)));
            PerGameRows.Add(new XemuConfigRowViewModel("display.window.vsync", "VSync", null,
                GetBool("display.window.vsync", true)));
            PerGameRows.Add(new XemuConfigRowViewModel("display.renderer", "Renderer", null,
                new[]
                {
                    new XemuComboBoxOption("OPENGL", "OpenGL"), new XemuComboBoxOption("VULKAN", "Vulkan"), new XemuComboBoxOption("NULL", "Null")
                },
                GetStr("display.renderer", "OPENGL")));
            PerGameRows.Add(new XemuConfigRowViewModel("display.filtering", "Filtering", null,
                new[]
                {
                    new XemuComboBoxOption("linear", "Linear"), new XemuComboBoxOption("nearest", "Nearest")
                },
                GetStr("display.filtering", "linear")));
            PerGameRows.Add(new XemuConfigRowViewModel("display.ui.fit", "Fit", null,
                new[]
                {
                    new XemuComboBoxOption("center", "Center"), new XemuComboBoxOption("scale", "Scale"), new XemuComboBoxOption("stretch", "Stretch")
                },
                GetStr("display.ui.fit", "scale")));
            PerGameRows.Add(new XemuConfigRowViewModel("display.ui.aspect_ratio", "Aspect Ratio", null,
                new[]
                {
                    new XemuComboBoxOption("auto", "Auto"), new XemuComboBoxOption("native", "Native"), new XemuComboBoxOption("4x3", "4:3"),
                    new XemuComboBoxOption("16x9", "16:9")
                },
                GetStr("display.ui.aspect_ratio", "auto")));
            PerGameRows.Add(new XemuConfigRowViewModel("display.ui.auto_scale", "Auto Scale", null,
                GetBool("display.ui.auto_scale", true)));
            PerGameRows.Add(new XemuConfigRowViewModel("display.ui.show_menubar", "Menu Bar", null,
                GetBool("display.ui.show_menubar", true)));
            PerGameRows.Add(new XemuConfigRowViewModel("display.ui.hide_cursor", "Hide Cursor", null,
                GetBool("display.ui.hide_cursor", true)));

            // System
            PerGameRows.Add(new XemuConfigRowViewModel("sys.files.bootrom_path", "Boot ROM", "System",
                GetStr("sys.files.bootrom_path", "")));
            PerGameRows.Add(new XemuConfigRowViewModel("sys.files.flashrom_path", "BIOS", null,
                GetStr("sys.files.flashrom_path", "")));
            PerGameRows.Add(new XemuConfigRowViewModel("sys.files.hdd_path", "HDD Image", null,
                GetStr("sys.files.hdd_path", "")));
            PerGameRows.Add(new XemuConfigRowViewModel("sys.files.eeprom_path", "EEPROM", null,
                GetStr("sys.files.eeprom_path", Path.Combine(XemuBackend.InstallDir, "eeprom.bin"))));
            PerGameRows.Add(new XemuConfigRowViewModel("sys.mem_limit", "Mem Limit", null,
                new[]
                {
                    new XemuComboBoxOption("64", "64 MB"), new XemuComboBoxOption("128", "128 MB")
                },
                GetStr("sys.mem_limit", "64")));
            PerGameRows.Add(new XemuConfigRowViewModel("sys.avpack", "Video Mode", null,
                new[]
                {
                    new XemuComboBoxOption("hdtv", "HDTV"), new XemuComboBoxOption("composite", "Composite"), new XemuComboBoxOption("vga", "VGA"),
                    new XemuComboBoxOption("scart", "SCART")
                },
                GetStr("sys.avpack", "hdtv")));
            PerGameRows.Add(new XemuConfigRowViewModel("perf.hard_fpu", "Hard FPU", null,
                GetBool("perf.hard_fpu", true)));

            // Audio
            PerGameRows.Add(new XemuConfigRowViewModel("audio.use_dsp", "Use DSP", "Audio",
                GetBool("audio.use_dsp", false)));
            PerGameRows.Add(new XemuConfigRowViewModel("audio.hrtf", "HRTF", null,
                GetBool("audio.hrtf", true)));
            PerGameRows.Add(new XemuConfigRowViewModel("audio.volume_limit", "Volume", null,
                new[]
                    {
                        "0.5", "0.75", "1.0", "1.5", "2.0"
                    }
                    .Select(s => new XemuComboBoxOption(s, s)).ToArray(),
                GetStr("audio.volume_limit", "1.0")));

            // Performance
            PerGameRows.Add(new XemuConfigRowViewModel("perf.cache_shaders", "Cache Shaders", "Perf",
                GetBool("perf.cache_shaders", true)));

            // General
            PerGameRows.Add(new XemuConfigRowViewModel("general.skip_boot_anim", "Skip Boot Anim", "General",
                GetBool("general.skip_boot_anim", false)));
            PerGameRows.Add(new XemuConfigRowViewModel("general.show_welcome", "Show Welcome", null,
                GetBool("general.show_welcome", false)));

            // Network
            PerGameRows.Add(new XemuConfigRowViewModel("net.enable", "Enable Network", "Network",
                GetBool("net.enable", false)));

            // Input
            PerGameRows.Add(new XemuConfigRowViewModel("input.auto_bind", "Auto Bind", "Input",
                GetBool("input.auto_bind", true)));
            PerGameRows.Add(new XemuConfigRowViewModel("input.allow_vibration", "Vibration", null,
                GetBool("input.allow_vibration", true)));
            PerGameRows.Add(new XemuConfigRowViewModel("input.background_input_capture", "Background Input Capture", null,
                GetBool("input.background_input_capture", false)));

            SelectionHelper.SelectOnlyAt(PerGameRows, 0);
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuGameDetailsViewModel>("Failed to load per-game settings");
            Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
        }
    }

    public bool HandlePerGameInput(NavigationCommand command)
    {
        if (_editorRow != null)
        {
            return HandleEditorInput(command);
        }

        switch (command)
        {
            case NavigationCommand.MoveUp:
                MoveSelection(-1);
                return true;
            case NavigationCommand.MoveDown:
                MoveSelection(1);
                return true;
            case NavigationCommand.MoveLeft:
            case NavigationCommand.MoveRight:
                return true;
            case NavigationCommand.Activate:
                ActivateSelectedRow();
                return true;
            case NavigationCommand.CycleSort:
                SavePerGameSettings();
                return true;
            case NavigationCommand.Back:
                return false;
            default:
                return false;
        }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private async Task ResetToGlobalAsync()
    {
        if (SelectedCard == null)
        {
            return;
        }

        try
        {
            if (IsPerGameTab)
            {
                await _perGameSettingsLoadTask;
            }

            await _backend.ResetPerGameConfigAsync(SelectedCard.Game);
            PerGameRows.Clear();
            StatusMessage = "Global Settings Restored";
            await LoadPerGameSettingsAsync();
        }
        catch (Exception ex)
        {
            Logger.Error<XemuGameDetailsViewModel>("Failed to restore global Xemu settings for this game");
            Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
            StatusMessage = "Could not restore global settings.";
        }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private async Task RestoreDefaultsAsync()
    {
        if (SelectedCard == null)
        {
            return;
        }

        try
        {
            await _perGameSettingsLoadTask;
            Dictionary<string, object> defaults = _backend.GetDefaultConfig();
            Dictionary<string, object> global = await _backend.ReadGlobalConfigAsync() ?? new Dictionary<string, object>();
            foreach (string key in new[]
                     {
                         "sys.files.bootrom_path", "sys.files.flashrom_path", "sys.files.hdd_path", "sys.files.eeprom_path", "sys.files.dvd_path"
                     })
            {
                if (global.TryGetValue(key, out object? value) && value != null)
                {
                    defaults[key] = value;
                }
            }

            await _backend.WritePerGameConfigAsync(SelectedCard.Game, defaults);

            foreach (XemuConfigRowViewModel row in PerGameRows)
            {
                if (defaults.TryGetValue(row.Key, out object? value) && value != null)
                {
                    row.SetValue(value);
                    row.MarkAsSaved();
                }
            }

            StatusMessage = string.Empty;
            ShowSaveNotification("Xemu Defaults Restored");
        }
        catch (Exception ex)
        {
            Logger.Error<XemuGameDetailsViewModel>("Failed to restore Xemu defaults for this game");
            Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
            StatusMessage = "Could not restore Xemu defaults.";
        }
    }

    public void GoBackTab()
    {
        OnTabExited();
        IsTabSelecting = true;
        SelectedTabIndex = IsGameInfoTab ? 0 : 1;
        OnPropertyChanged(nameof(IsGameInfoHighlighted));
        OnPropertyChanged(nameof(IsPerGameHighlighted));
    }

    public event Action<int>? GameInfoScrollRequested;

    public void ScrollGameInfo(int delta) => GameInfoScrollRequested?.Invoke(delta);

    public void ToggleMoreInfo()
    {
        IsMoreInfoExpanded = !IsMoreInfoExpanded;
        if (IsMoreInfoExpanded
            && (!_moreInfoLoaded || !_descriptionLookupCompleted)
            && !IsLoadingMoreInfo
            && SelectedCard != null)
        {
            _ = LoadMoreInfoAsync(SelectedCard.Game, !_moreInfoLoaded);
        }
    }

    public void SelectPerGameRow(XemuConfigRowViewModel row)
    {
        if (!PerGameRows.Contains(row))
        {
            return;
        }

        SelectionHelper.SelectOnly(PerGameRows, row);
        RowSelectionChanged?.Invoke(row);
    }

    public void ActivatePerGameRow(XemuConfigRowViewModel row)
    {
        SelectPerGameRow(row);
        ActivateRow(row);
    }

    public void ActivateSelectedPerGameRow()
    {
        XemuConfigRowViewModel? row = PerGameRows.FirstOrDefault(r => r.IsSelected);
        if (row != null)
        {
            ActivateRow(row);
        }
    }

    private async Task LoadMoreInfoAsync(GameEntry game, bool loadXboxDetails = true)
    {
        int generation = ++_moreInfoLoadGeneration;
        IsLoadingMoreInfo = true;
        MoreInfoMessage = string.Empty;
        bool loadedDescription = false;
        bool fetchedXboxDetails = false;

        try
        {
            XboxDescription? description = null;
            try
            {
                description = await ResolveDescriptionAsync(game);
            }
            catch (Exception ex)
            {
                Logger.Warning<XemuGameDetailsViewModel>(
                    $"Failed to resolve a local description for '{game.Name}'");
                Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
                MoreInfoMessage = "Could not load the bundled game descriptions.";
            }

            if (generation != _moreInfoLoadGeneration || !ReferenceEquals(SelectedCard?.Game, game))
            {
                return;
            }

            if (description != null)
            {
                AppendMoreInfoRows(BuildMoreInfoRows(description));
                loadedDescription = true;
                _descriptionLookupCompleted = true;
            }

            if (loadXboxDetails && !string.IsNullOrWhiteSpace(game.TitleId))
            {
                try
                {
                    GameDetailedInfo? info = await XboxDatabase.GetFullGameInfo(
                        game.TitleId,
                        cacheDirectory: AppPaths.X360DataBaseCacheDirectory);

                    if (generation != _moreInfoLoadGeneration || !ReferenceEquals(SelectedCard?.Game, game))
                    {
                        return;
                    }

                    if (info != null)
                    {
                        AppendMoreInfoRows(BuildMoreInfoRows(info));
                        fetchedXboxDetails = true;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warning<XemuGameDetailsViewModel>(
                        $"Failed to load Xbox database details for '{game.Name}'");
                    Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
                    if (!HasMoreInfoRows && string.IsNullOrEmpty(MoreInfoMessage))
                    {
                        MoreInfoMessage = "Could not load additional Xbox database details.";
                    }
                }
            }

            if (!HasMoreInfoRows && string.IsNullOrEmpty(MoreInfoMessage))
            {
                MoreInfoMessage = "No detailed information was found for this game.";
            }
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuGameDetailsViewModel>($"Failed to load detailed information for '{game.Name}'");
            Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
            if (generation == _moreInfoLoadGeneration && ReferenceEquals(SelectedCard?.Game, game))
            {
                MoreInfoMessage = "Could not load additional game information.";
            }
        }
        finally
        {
            if (generation == _moreInfoLoadGeneration && ReferenceEquals(SelectedCard?.Game, game))
            {
                IsLoadingMoreInfo = false;
                _moreInfoLoaded |= loadedDescription || fetchedXboxDetails;
                _descriptionLookupCompleted |= loadedDescription;
            }
        }
    }

    private async Task<XboxDescription?> ResolveDescriptionAsync(GameEntry game)
    {
        XboxDescriptionCatalog catalog = await XboxDescriptionDatabase.LoadAsync();
        int? savedId = null;
        try
        {
            savedId = await _descriptionMatchStore.FindAsync(GetGameTitleId(game), game.Name);
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuGameDetailsViewModel>("Could not read saved game-description matches");
            Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
            MoreInfoMessage = "Saved matches could not be read; matching by title instead.";
        }

        if (savedId.HasValue)
        {
            XboxDescription? savedMatch = catalog.FindById(savedId.Value);
            if (savedMatch != null)
            {
                await RememberDescriptionMatchAsync(game, savedMatch);
                return savedMatch;
            }

            Logger.Warning<XemuGameDetailsViewModel>(
                $"Saved description ID {savedId.Value} was not found for '{game.Name}'");
        }

        IReadOnlyList<XboxDescription> titleIdMatches = catalog.FindByTitleId(GetGameTitleId(game));
        if (titleIdMatches.Count == 1)
        {
            await RememberDescriptionMatchAsync(game, titleIdMatches[0]);
            return titleIdMatches[0];
        }

        IReadOnlyList<XboxDescription> exactMatches = titleIdMatches.Count > 1
            ? titleIdMatches
            : catalog.FindExactNameMatches(game.Name);
        if (exactMatches.Count == 1)
        {
            await RememberDescriptionMatchAsync(game, exactMatches[0]);
            return exactMatches[0];
        }

        IReadOnlyList<XboxDescription> candidates = exactMatches;
        if (candidates.Count == 0)
        {
            string? query = await _modalService.ShowAsync<string?>(
                new VirtualKeyboardViewModel("Search Game Descriptions", game.Name, 80));
            if (string.IsNullOrWhiteSpace(query))
            {
                MoreInfoMessage = "No game description was selected.";
                return null;
            }

            candidates = catalog.Search(query);
            if (candidates.Count == 0)
            {
                MoreInfoMessage = $"No descriptions matched '{query}'. Press X to try another search.";
                return null;
            }
        }

        int? selectedId = await _modalService.ShowAsync<int?>(
            new XboxDescriptionPickerViewModel(game.Name, candidates));
        if (!selectedId.HasValue)
        {
            MoreInfoMessage = "No game description was selected.";
            return null;
        }

        XboxDescription? selected = catalog.FindById(selectedId.Value);
        if (selected == null)
        {
            throw new InvalidDataException($"Selected Xbox description ID {selectedId.Value} was not found.");
        }

        await RememberDescriptionMatchAsync(game, selected);
        return selected;
    }

    private async Task RememberDescriptionMatchAsync(GameEntry game, XboxDescription description)
    {
        string? titleId = GetGameTitleId(game);
        try
        {
            await _descriptionMatchStore.SaveAsync(titleId, game.Name, description.Id);
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuGameDetailsViewModel>(
                $"Could not remember the description match for '{game.Name}'");
            Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
            MoreInfoMessage = "Description found, but the match could not be saved.";
            return;
        }

        if (!string.IsNullOrWhiteSpace(titleId))
        {
            try
            {
                bool updated = await _descriptionSourceFileUpdater.AddTitleIdAsync(description.Id, titleId);
                if (updated)
                {
                    Logger.Info<XemuGameDetailsViewModel>(
                        $"Added title ID '{titleId}' to the descriptions source '{_descriptionSourceFileUpdater.SourceFilePath}'");
                }
            }
            catch (Exception ex)
            {
                Logger.Warning<XemuGameDetailsViewModel>(
                    $"Could not update the development descriptions source for '{game.Name}'");
                Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
                MoreInfoMessage = "Match saved locally, but the development descriptions source could not be updated.";
            }
        }
    }

    private async Task<bool?> TryUpdateDescriptionForRenamedGameAsync(
        string titleId,
        string previousName,
        string resolvedName)
    {
        try
        {
            XboxDescriptionCatalog catalog = await XboxDescriptionDatabase.LoadAsync();
            int? descriptionId = await _descriptionMatchStore.FindAsync(titleId, previousName);
            descriptionId ??= await _descriptionMatchStore.FindAsync(null, previousName);

            if (!descriptionId.HasValue)
            {
                IReadOnlyList<XboxDescription> exactMatches = catalog.FindExactNameMatches(resolvedName);
                if (exactMatches.Count != 1)
                {
                    return false;
                }

                descriptionId = exactMatches[0].Id;
            }

            if (catalog.FindById(descriptionId.Value) == null)
            {
                return false;
            }

            await _descriptionMatchStore.SaveAsync(titleId, resolvedName, descriptionId.Value);
            bool updated = await _descriptionSourceFileUpdater.AddTitleIdAsync(descriptionId.Value, titleId);
            if (updated)
            {
                Logger.Info<XemuGameDetailsViewModel>(
                    $"Added title ID '{titleId}' to the descriptions source '{_descriptionSourceFileUpdater.SourceFilePath}'");
            }

            return updated;
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuGameDetailsViewModel>(
                $"Could not update the descriptions source after renaming '{previousName}'");
            Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
            StatusMessage = "The file was renamed, but its descriptions catalog link could not be updated.";
            return null;
        }
    }

    private string? GetGameTitleId(GameEntry game)
        => game.TitleId
           ?? (string.IsNullOrWhiteSpace(game.Tag)
               ? null
               : _libraryService.Metadata.ResolveTitleIdFromTag(game.Tag));

    private void AppendMoreInfoRows(IEnumerable<GameInfoRow> rows)
    {
        HashSet<string> existingLabels = MoreInfoRows
            .Select(row => row.Label)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (GameInfoRow row in rows)
        {
            if (existingLabels.Add(row.Label))
            {
                MoreInfoRows.Add(row);
            }
        }

        HasMoreInfoRows = MoreInfoRows.Count > 0;
    }

    private static List<GameInfoRow> BuildMoreInfoRows(XboxDescription description)
    {
        List<GameInfoRow> rows = [];

        void AddRow(string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                rows.Add(new GameInfoRow(label, value.Trim()));
            }
        }

        string FormatReferences(IEnumerable<XboxDescriptionReference>? references)
        {
            return references == null
                ? string.Empty
                : string.Join(", ", references.Select(reference =>
                    string.IsNullOrWhiteSpace(reference.Name)
                        ? reference.Id?.ToString(CultureInfo.InvariantCulture)
                        : reference.Id.HasValue
                            ? $"{reference.Name} (ID {reference.Id.Value})"
                            : reference.Name));
        }

        AddRow("IGDB ID", description.Id.ToString(CultureInfo.InvariantCulture));
        AddRow("Title", description.Name);
        AddRow("Summary", description.Summary);
        AddRow("Game Modes", FormatReferences(description.GameModes));
        AddRow("Genres", FormatReferences(description.Genres));
        AddRow("Themes", FormatReferences(description.Themes));
        AddRow("Player Perspectives", FormatReferences(description.PlayerPerspectives));
        AddRow("Franchises", FormatReferences(description.Franchises));
        AddRow("Collections", FormatReferences(description.Collections));
        AddRow("IGDB Rating", description.Rating?.ToString("0.##", CultureInfo.InvariantCulture));
        AddRow("Aggregated Rating", description.AggregatedRating?.ToString("0.##", CultureInfo.InvariantCulture));
        AddRow("IGDB Slug", description.Slug);
        AddRow("IGDB URL", description.Url);

        if (description.MultiplayerModes is { Count: > 0 })
        {
            AddRow("Multiplayer Modes", string.Join(
                Environment.NewLine,
                description.MultiplayerModes.Select(mode => JsonSerializer.Serialize(mode, new JsonSerializerOptions
                {
                    WriteIndented = true
                }))));
        }

        if (description.ReleaseDates is { Count: > 0 })
        {
            List<string> releaseDates = [];
            foreach (XboxDescriptionReleaseDate release in description.ReleaseDates)
            {
                List<string> details = [];
                if (release.Date is long epoch && epoch >= -62135596800 && epoch <= 253402300799)
                {
                    details.Add(DateTimeOffset.FromUnixTimeSeconds(epoch)
                        .ToString("d MMM yyyy", CultureInfo.InvariantCulture));
                }
                else if (release.Year.HasValue)
                {
                    details.Add(release.Year.Value.ToString(CultureInfo.InvariantCulture));
                }

                if (release.Platform.HasValue)
                {
                    details.Add(release.Platform.Value == 11
                        ? "Original Xbox"
                        : $"Platform {release.Platform.Value}");
                }

                if (!string.IsNullOrWhiteSpace(release.ReleaseRegion?.Region))
                {
                    details.Add(release.ReleaseRegion.Region);
                }

                if (release.Id.HasValue)
                {
                    details.Add($"Release ID {release.Id.Value}");
                }

                if (details.Count > 0)
                {
                    releaseDates.Add(string.Join(" · ", details));
                }
            }

            AddRow("Release Dates", string.Join(Environment.NewLine, releaseDates));
        }

        if (description.InvolvedCompanies is { Count: > 0 })
        {
            List<string> companies = [];
            foreach (XboxDescriptionInvolvedCompany involved in description.InvolvedCompanies)
            {
                string role = involved.Developer == true && involved.Publisher == true
                    ? "Developer / Publisher"
                    : involved.Developer == true
                        ? "Developer"
                        : involved.Publisher == true
                            ? "Publisher"
                            : "Company";
                string company = FormatReferences(involved.Company == null ? null : [involved.Company]);
                if (involved.Id.HasValue)
                {
                    company = $"{company} (Credit ID {involved.Id.Value})";
                }

                if (!string.IsNullOrWhiteSpace(company))
                {
                    companies.Add($"{role}: {company}");
                }
            }

            AddRow("Involved Companies", string.Join(Environment.NewLine, companies));
        }

        if (description.Videos is { Count: > 0 })
        {
            List<string> videos = [];
            foreach (XboxDescriptionVideo video in description.Videos)
            {
                List<string> details = [];
                if (!string.IsNullOrWhiteSpace(video.Title))
                {
                    details.Add(video.Title);
                }

                if (!string.IsNullOrWhiteSpace(video.Name))
                {
                    details.Add(video.Name);
                }

                if (!string.IsNullOrWhiteSpace(video.Url))
                {
                    details.Add(video.Url);
                }

                if (!string.IsNullOrWhiteSpace(video.Thumbnail))
                {
                    details.Add($"Thumbnail: {video.Thumbnail}");
                }

                if (!string.IsNullOrWhiteSpace(video.VideoId))
                {
                    details.Add($"Video ID: {video.VideoId}");
                }

                if (video.Id.HasValue)
                {
                    details.Add($"IGDB ID: {video.Id.Value}");
                }

                if (details.Count > 0)
                {
                    videos.Add(string.Join(" · ", details));
                }
            }

            AddRow("Videos", string.Join(Environment.NewLine, videos));
        }

        if (description.AgeRatings is { Count: > 0 })
        {
            List<string> ageRatings = [];
            foreach (XboxDescriptionAgeRating ageRating in description.AgeRatings)
            {
                List<string> details = [];
                if (!string.IsNullOrWhiteSpace(ageRating.Organization?.Name))
                {
                    details.Add(ageRating.Organization.Name);
                }

                if (!string.IsNullOrWhiteSpace(ageRating.RatingCategory?.Rating))
                {
                    details.Add(ageRating.RatingCategory.Rating);
                }

                if (ageRating.Id.HasValue)
                {
                    details.Add($"Rating ID {ageRating.Id.Value}");
                }

                if (details.Count > 0)
                {
                    ageRatings.Add(string.Join(": ", details));
                }
            }

            AddRow("Age Ratings", string.Join(Environment.NewLine, ageRatings));
        }

        if (description.AdditionalProperties is { Count: > 0 })
        {
            foreach ((string key, JsonElement value) in description.AdditionalProperties)
            {
                AddRow($"Additional Data: {key}", JsonSerializer.Serialize(value, new JsonSerializerOptions
                {
                    WriteIndented = true
                }));
            }
        }

        return rows;
    }

    private static List<GameInfoRow> BuildMoreInfoRows(GameDetailedInfo info)
    {
        List<GameInfoRow> rows = new List<GameInfoRow>();

        void AddRow(string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                rows.Add(new GameInfoRow(label, value.Trim()));
            }
        }

        AddRow("Database ID", info.Id);
        AddRow("Full Title", info.Title?.Full);
        AddRow("Reduced Title", info.Title?.Reduced);
        AddRow("Genres", info.Genres is { Count: > 0 } ? string.Join(", ", info.Genres) : null);
        AddRow("Developer", info.Developer);
        AddRow("Publisher", info.Publisher);
        AddRow("Release Date", info.ReleaseDate);
        AddRow("User Rating", info.UserRating);
        AddRow("Short Description", info.Description?.Short);
        AddRow("Full Description", info.Description?.Full);

        if (info.Media != null)
        {
            for (int index = 0; index < info.Media.Count; index++)
            {
                Media media = info.Media[index];
                string mediaDetails = string.Join(" · ", new[]
                {
                    media.Title, media.Edition, media.Region, string.IsNullOrWhiteSpace(media.Id) ? null : $"Media ID: {media.Id}"
                }.Where(value => !string.IsNullOrWhiteSpace(value)));
                AddRow($"Media {index + 1}", mediaDetails);
            }
        }

        if (info.Artwork != null)
        {
            AddRow("Box Art URL", info.Artwork.Boxart);
            AddRow("Background URL", info.Artwork.Background);
            AddRow("Banner URL", info.Artwork.Banner);
            AddRow("Icon URL", info.Artwork.Icon);
            AddRow("Gallery URLs", info.Artwork.Gallery is { Count: > 0 }
                ? string.Join(Environment.NewLine, info.Artwork.Gallery)
                : null);
        }

        if (info.products?.Parent is { Count: > 0 } parentProducts)
        {
            AddRow("Parent Products", string.Join(Environment.NewLine, parentProducts.Select(product =>
                string.Join(" · ", new[]
                {
                    product.Title, product.Id
                }.Where(value => !string.IsNullOrWhiteSpace(value))))));
        }

        if (info.products?.Related is { Count: > 0 } relatedProducts)
        {
            AddRow("Related Products", string.Join(Environment.NewLine, relatedProducts.Select(product => product?.ToString())));
        }

        return rows;
    }

    private void MoveSelection(int delta)
    {
        int index = SelectionHelper.MoveSelection(PerGameRows, delta);
        if (index >= 0)
        {
            RowSelectionChanged?.Invoke(PerGameRows[index]);
        }
    }

    private void ActivateSelectedRow()
    {
        XemuConfigRowViewModel? row = PerGameRows.FirstOrDefault(r => r.IsSelected);
        if (row == null)
        {
            return;
        }

        ActivateRow(row);
    }

    private void ActivateRow(XemuConfigRowViewModel row)
    {
        if (!PerGameRows.Contains(row))
        {
            return;
        }

        if (row.IsToggle)
        {
            row.BoolValue = !row.BoolValue;
            return;
        }

        if (row.IsComboBox)
        {
            OpenEditor(row);
            return;
        }

        if (row.IsPath)
        {
            _ = BrowsePathAsync(row);
        }
    }

    private async Task BrowsePathAsync(XemuConfigRowViewModel row)
    {
        try
        {
            string? path = await _modalService.ShowAsync(new FileBrowserViewModel(row.Label, row.PathValue));
            if (path != null)
            {
                row.SetPath(path);
                Logger.Info<XemuGameDetailsViewModel>($"{row.Label} set to '{path}'");
            }
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format(LocalizationHelper.GetText("FileBrowser.OpenFailed"), ex.Message);
            Logger.Error<XemuGameDetailsViewModel>($"File browser failed for '{row.Label}'");
            Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
        }
    }

    public bool CanChangeName
    {
        get
        {
            return SelectedCard != null;
        }
    }

    public async Task RenameGameAsync()
    {
        if (SelectedCard == null)
        {
            return;
        }

        StatusMessage = string.Empty;
        IModalService modalService = App.Services.GetRequiredService<IModalService>();
        GameEntry game = SelectedCard.Game;

        // Step 1: Open keyboard (no confirm before)
        string? lookupInput = await modalService.ShowAsync<string?>(
            new VirtualKeyboardViewModel("Enter Game Name", game.Name, 60,
                IsAllowedGameLookupCharacter));

        if (string.IsNullOrWhiteSpace(lookupInput))
        {
            return;
        }

        // Step 2: Lookup in metadata
        (string? name, string? rating, string? titleId)? lookup = _libraryService.Metadata.Lookup(lookupInput);

        if (lookup == null)
        {
            // Not found → retry keyboard
            string? retry = await modalService.ShowAsync<string?>(
                new VirtualKeyboardViewModel("No match found. Try again.", lookupInput, 60,
                    IsAllowedGameLookupCharacter));

            if (string.IsNullOrWhiteSpace(retry))
            {
                return;
            }

            lookup = _libraryService.Metadata.Lookup(retry);
            if (lookup == null)
            {
                StatusMessage = "No match found!";
                return;
            }
        }

        string? newName = lookup.Value.name;
        if (string.IsNullOrWhiteSpace(newName) && !string.IsNullOrWhiteSpace(lookup.Value.titleId))
        {
            try
            {
                int? savedDescriptionId = await _descriptionMatchStore.FindAsync(lookup.Value.titleId, null);
                savedDescriptionId ??= await _descriptionMatchStore.FindAsync(null, game.Name);
                if (savedDescriptionId.HasValue)
                {
                    XboxDescriptionCatalog catalog = await XboxDescriptionDatabase.LoadAsync();
                    newName = catalog.FindById(savedDescriptionId.Value)?.Name;
                }
            }
            catch (Exception ex)
            {
                Logger.Warning<XemuGameDetailsViewModel>(
                    $"Could not resolve a saved game name for title ID '{lookup.Value.titleId}'");
                Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
                StatusMessage = "Could not read the saved game match.";
                return;
            }
        }

        if (string.IsNullOrWhiteSpace(newName))
        {
            StatusMessage = "Could not resolve a game name for that title ID or tag.";
            return;
        }

        string? resolvedTitleId = lookup.Value.titleId ?? GetGameTitleId(game);
        string safeFileName = XemuGameFileName.FromTitle(newName);
        if (string.IsNullOrWhiteSpace(safeFileName))
        {
            StatusMessage = "The game title cannot be used as a file name.";
            return;
        }

        if (!File.Exists(game.FilePath))
        {
            StatusMessage = $"Game file not found: {Path.GetFileName(game.FilePath)}";
            return;
        }

        string targetFileName = safeFileName + Path.GetExtension(game.FilePath);

        // Step 3: Confirm with FOUND game identity
        string? subtitle = BuildIdentitySubtitle(newName, lookup.Value.rating, resolvedTitleId);
        subtitle = string.IsNullOrWhiteSpace(subtitle)
            ? $"File name: {targetFileName}"
            : $"{subtitle}{Environment.NewLine}File name: {targetFileName}";
        bool confirmed = await modalService.ShowAsync<bool>(
            new ConfirmDialogViewModel("Do You Want To Change The File Name?", subtitle));

        if (!confirmed)
        {
            return;
        }

        try
        {
            string originalName = game.Name;
            string originalId = game.Id;
            string originalPath = game.FilePath;
            XemuGameRenameResult renameResult = XemuGameRenameService.Rename(
                game,
                newName,
                lookup.Value.rating,
                resolvedTitleId,
                _libraryService.Metadata);
            string? identityMigrationWarning = null;
            try
            {
                await _backend.MigrateGameIdentityAsync(originalPath, originalId, originalName, game);
            }
            catch (Exception ex)
            {
                Logger.Warning<XemuGameDetailsViewModel>(
                    "The game was renamed, but its saved settings or playtime could not be migrated.");
                Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
                identityMigrationWarning = " Saved settings or playtime could not be migrated.";
            }

            if (game.BoxArtPath == null)
            {
                _ = _libraryService.Metadata.DownloadBoxArtAsync(newName);
            }

            SelectedCard.Title = newName;
            SelectedCard.RefreshArt();
            SelectedCard.RefreshInfoLine();
            OnPropertyChanged(nameof(CanChangeName));
            InvalidateMoreInfo();
            if (IsMoreInfoExpanded)
            {
                _ = LoadMoreInfoAsync(game);
            }

            Logger.Info<XemuGameDetailsViewModel>($"Renamed to '{newName}' → {resolvedTitleId}, {lookup.Value.rating}");
            bool? descriptionUpdated = string.IsNullOrWhiteSpace(resolvedTitleId)
                ? false
                : await TryUpdateDescriptionForRenamedGameAsync(
                    resolvedTitleId,
                    originalName,
                    newName);

            if (descriptionUpdated.HasValue)
            {
                StatusMessage = !renameResult.FileWasRenamed
                    ? $"File is already named '{targetFileName}'.{identityMigrationWarning}"
                    : $"Renamed file to '{targetFileName}'.{identityMigrationWarning}";
                if (descriptionUpdated.Value)
                {
                    StatusMessage += " Linked the Xbox title ID in the descriptions catalog.";
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Error<XemuGameDetailsViewModel>("File rename failed");
            Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
            StatusMessage = $"Rename failed: {ex.Message}";
        }
    }

    private static string? BuildIdentitySubtitle(string? name, string? rating, string? titleId)
    {
        List<string> lines = new List<string>();
        if (!string.IsNullOrEmpty(name))
        {
            lines.Add($"Game Name: {name}");
        }

        if (!string.IsNullOrEmpty(rating))
        {
            lines.Add($"Comp: {rating}");
        }

        if (!string.IsNullOrEmpty(titleId))
        {
            lines.Add($"TitleID: {titleId}");
        }

        return lines.Count > 0 ? string.Join("\n", lines) : null;
    }

    private static bool IsAllowedGameLookupCharacter(char character)
        => char.IsLetterOrDigit(character)
           || character is ' ' or '.' or '-' or ':' or '/' or '_';

    private void OpenEditor(XemuConfigRowViewModel row)
    {
        row.StartEdit();
        _editorRow = row;
        EditorOpened?.Invoke(row);
    }

    private void CloseEditor()
    {
        if (_editorRow != null)
        {
            _editorRow.IsEditing = false;
        }

        _editorRow = null;
        EditorClosed?.Invoke();
    }

    private bool HandleEditorInput(NavigationCommand command)
    {
        XemuConfigRowViewModel? row = _editorRow;
        if (row == null)
        {
            return false;
        }

        switch (command)
        {
            case NavigationCommand.MoveUp:
                if (row.IsComboBox && row.ComboBoxOptions != null && row.ComboBoxOptions.Count > 0)
                {
                    int current = row.SelectedIndex < 0 ? 0 : row.SelectedIndex;
                    row.SelectedIndex = (current - 1 + row.ComboBoxOptions.Count) % row.ComboBoxOptions.Count;
                }

                return true;
            case NavigationCommand.MoveDown:
                if (row.IsComboBox && row.ComboBoxOptions != null && row.ComboBoxOptions.Count > 0)
                {
                    int current = row.SelectedIndex < 0 ? 0 : row.SelectedIndex;
                    row.SelectedIndex = (current + 1) % row.ComboBoxOptions.Count;
                }

                return true;
            case NavigationCommand.MoveLeft:
                if (row.IsComboBox && row.ComboBoxOptions != null && row.ComboBoxOptions.Count > 0)
                {
                    int current = row.SelectedIndex < 0 ? 0 : row.SelectedIndex;
                    row.SelectedIndex = (current - 1 + row.ComboBoxOptions.Count) % row.ComboBoxOptions.Count;
                }

                return true;
            case NavigationCommand.MoveRight:
                if (row.IsComboBox && row.ComboBoxOptions != null && row.ComboBoxOptions.Count > 0)
                {
                    int current = row.SelectedIndex < 0 ? 0 : row.SelectedIndex;
                    row.SelectedIndex = (current + 1) % row.ComboBoxOptions.Count;
                }

                return true;
            case NavigationCommand.Activate:
                CloseEditor();
                return true;
            case NavigationCommand.Back:
                row.CancelEdit();
                CloseEditor();
                return true;
            default:
                return true;
        }
    }

    public void SavePerGameSettings() => SavePerGameSettings("Settings Saved");

    private void SavePerGameSettings(string notification)
    {
        if (SelectedCard == null)
        {
            return;
        }

        GameEntry game = SelectedCard.Game;
        Dictionary<string, object> settings = new Dictionary<string, object>();
        foreach (XemuConfigRowViewModel row in PerGameRows)
        {
            settings[row.Key] = row.GetTomlValue();
        }

        TaskUtilities.RunSafely<XemuGameDetailsViewModel>(async () =>
        {
            try
            {
                await _backend.WritePerGameConfigAsync(game, settings);
                foreach (XemuConfigRowViewModel row in PerGameRows)
                {
                    row.MarkAsSaved();
                }

                await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
                {
                    StatusMessage = string.Empty;
                    ShowSaveNotification(notification);
                });
            }
            catch (Exception ex)
            {
                Logger.Error<XemuGameDetailsViewModel>("Failed to save per-game settings");
                Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
                await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
                {
                    StatusMessage = "Save failed!";
                });
            }
        }, "Saving per-game settings");
    }

    private void ShowSaveNotification(string message)
    {
        SaveNotificationMessage = message;
        IsSaveNotificationVisible = true;
        TaskUtilities.RunSafely<XemuGameDetailsViewModel>(async () =>
        {
            await Task.Delay(2000);
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
                IsSaveNotificationVisible = false);
        }, "Hiding save notification");
    }

    private void InvalidateMoreInfo()
    {
        _moreInfoLoadGeneration++;
        _moreInfoLoaded = false;
        _descriptionLookupCompleted = false;
        IsLoadingMoreInfo = false;
        HasMoreInfoRows = false;
        MoreInfoRows.Clear();
        MoreInfoMessage = string.Empty;
    }

    public void OnTabExited()
    {
        CloseEditor();
        SelectionHelper.ClearSelection(PerGameRows);
    }
}

public sealed record GameInfoRow(string Label, string Value);