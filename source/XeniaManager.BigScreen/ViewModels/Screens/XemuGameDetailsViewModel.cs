using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.BigScreen.Models;
using XeniaManager.BigScreen.Models.Settings;
using XeniaManager.BigScreen.Services;
using XeniaManager.BigScreen.Utilities;
using XeniaManager.BigScreen.ViewModels.Items;
using XeniaManager.BigScreen.ViewModels.Modals;
using XeniaManager.Core.Services;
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
    private XemuConfigRowViewModel? _editorRow;

    public ObservableCollection<XemuConfigRowViewModel> PerGameRows { get; } = [];

    public VirtualMouseService VirtualMouse { get; }

    [ObservableProperty] private XemuCardViewModel? _selectedCard;

    [ObservableProperty] private bool _isGameInfoTab = true;

    [ObservableProperty] private bool _isPerGameTab;

    [ObservableProperty] private string _statusMessage = "";

    [ObservableProperty] private bool _isSaveNotificationVisible;

    [ObservableProperty] private bool _isTabSelecting = true;
    [ObservableProperty] private int _selectedTabIndex;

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

    public event Action<XemuConfigRowViewModel>? RowSelectionChanged;
    public event Action<XemuConfigRowViewModel>? EditorOpened;
    public event Action? EditorClosed;
    public event Action<XemuConfigRowViewModel>? BrowseRequested;

    public XemuGameDetailsViewModel(
        SettingsViewModel settings,
        IModalService modalService,
        XemuLibraryService libraryService,
        IEmulatorBackend backend)
        : base(settings, modalService)
    {
        _libraryService = libraryService;
        _backend = backend;
        VirtualMouse = new VirtualMouseService(App.Services.GetRequiredService<IGamepadInputService>());
    }

    public void SetCard(XemuCardViewModel card)
    {
        SelectedCard = card;
        IsGameInfoTab = true;
        IsPerGameTab = false;
        card.EnsureBackCoverLoaded();
        OnPropertyChanged(nameof(CanRename));
        IsTabSelecting = true;
        SelectedTabIndex = 0;
        OnPropertyChanged(nameof(IsGameInfoHighlighted));
        OnPropertyChanged(nameof(IsPerGameHighlighted));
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

    partial void OnIsGameInfoTabChanged(bool value) => IsPerGameTab = !value;

    partial void OnIsPerGameTabChanged(bool value)
    {
        IsGameInfoTab = !value;
        if (value && PerGameRows.Count == 0 && SelectedCard != null)
        {
            _ = LoadPerGameSettingsAsync();
        }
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
                    return val.ToString()!;
                }

                if (globalConfig.TryGetValue(key, out object? gval) && gval != null)
                {
                    return gval.ToString()!;
                }

                return fallback;
            }

            bool GetBool(string key, bool fallback)
            {
                if (config.TryGetValue(key, out object? val) && val is bool b)
                {
                    return b;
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
            PerGameRows.Add(new XemuConfigRowViewModel("display.window.exclusive_fullscreen", "Exclusive Fullscreen", null,
                GetBool("display.window.exclusive_fullscreen", false)));
            PerGameRows.Add(new XemuConfigRowViewModel("display.window.vsync", "VSync", null,
                GetBool("display.window.vsync", true)));
            PerGameRows.Add(new XemuConfigRowViewModel("display.renderer", "Renderer", null,
                new[]
                {
                    new XemuComboBoxOption("OPENGL", "OpenGL"), new XemuComboBoxOption("VULKAN", "Vulkan")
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
            PerGameRows.Add(new XemuConfigRowViewModel("sys.hard_fpu", "Hard FPU", null,
                GetBool("sys.hard_fpu", false)));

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
                GetBool("general.show_welcome", true)));

            // Network
            PerGameRows.Add(new XemuConfigRowViewModel("net.enable", "Enable Network", "Network",
                GetBool("net.enable", false)));

            // Input
            PerGameRows.Add(new XemuConfigRowViewModel("input.auto_bind", "Auto Bind", "Input",
                GetBool("input.auto_bind", true)));
            PerGameRows.Add(new XemuConfigRowViewModel("input.allow_vibration", "Vibration", null,
                GetBool("input.allow_vibration", true)));

            SelectionHelper.SelectOnlyAt(PerGameRows, 0);
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuGameDetailsViewModel>("Failed to load per-game settings");
            Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
        }
    }

    public void SwitchTab()
    {
        if (IsGameInfoTab)
        {
            IsGameInfoTab = false;
        }
        else
        {
            IsPerGameTab = false;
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
                CycleSelectedCombo(-1);
                return true;
            case NavigationCommand.MoveRight:
                CycleSelectedCombo(1);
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
            BrowseRequested?.Invoke(row);
        }
    }

    public bool CanRename
    {
        get
        {
            if (SelectedCard == null)
            {
                return false;
            }

            return string.IsNullOrEmpty(SelectedCard.Game.BackCoverUrl);
        }
    }

    public async Task RenameGameAsync()
    {
        if (SelectedCard == null)
        {
            return;
        }

        IModalService modalService = App.Services.GetRequiredService<IModalService>();
        GameEntry game = SelectedCard.Game;

        // Step 1: Open keyboard (no confirm before)
        string? newName = await modalService.ShowAsync<string?>(
            new VirtualKeyboardViewModel("Enter Game Name", game.Name, 60,
                c => char.IsLetterOrDigit(c) || c == ' ' || c == '.' || c == '-'));

        if (string.IsNullOrWhiteSpace(newName))
        {
            return;
        }

        // Step 2: Lookup in metadata
        (string? name, string? rating, string? titleId)? lookup = _libraryService.Metadata.Lookup(newName);

        if (lookup == null)
        {
            // Not found → retry keyboard
            string? retry = await modalService.ShowAsync<string?>(
                new VirtualKeyboardViewModel("No match found. Try again.", newName, 60,
                    c => char.IsLetterOrDigit(c) || c == ' ' || c == '.' || c == '-'));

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

            newName = retry;
        }

        // Step 3: Confirm with FOUND game identity
        string? subtitle = BuildIdentitySubtitle(lookup.Value.name, lookup.Value.rating, lookup.Value.titleId);
        bool confirmed = await modalService.ShowAsync<bool>(
            new ConfirmDialogViewModel("Do You Want To Change The File Name?", subtitle));

        if (!confirmed)
        {
            return;
        }

        // Step 4: File.Move + re-enrich
        try
        {
            string dir = Path.GetDirectoryName(game.FilePath)!;
            string extension = Path.GetExtension(game.FilePath);
            string newPath = Path.Combine(dir, newName + extension);

            if (File.Exists(newPath))
            {
                StatusMessage = "File already exists!";
                return;
            }

            File.Move(game.FilePath, newPath);

            game.Name = newName;
            game.FilePath = newPath;
            game.CompatibilityStatus = lookup.Value.rating;
            game.TitleId = lookup.Value.titleId;
            if (lookup.Value.titleId != null)
            {
                game.Tag = _libraryService.Metadata.GetTagFromTitleId(lookup.Value.titleId);
            }

            game.BoxArtPath = _libraryService.Metadata.GetBoxArtPath(newName);
            if (game.BoxArtPath == null)
            {
                _ = _libraryService.Metadata.DownloadBoxArtAsync(newName);
            }

            SelectedCard.Title = newName;
            SelectedCard.EnsureBackgroundLoaded();
            OnPropertyChanged(nameof(CanRename));

            Logger.Info<XemuGameDetailsViewModel>($"Renamed to '{newName}' → {lookup.Value.titleId}, {lookup.Value.rating}");
        }
        catch (Exception ex)
        {
            Logger.Error<XemuGameDetailsViewModel>("File rename failed");
            Logger.LogExceptionDetails<XemuGameDetailsViewModel>(ex);
            StatusMessage = "Rename failed!";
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

    private void CycleSelectedCombo(int delta)
    {
        XemuConfigRowViewModel? row = PerGameRows.FirstOrDefault(r => r.IsSelected);
        if (row is not { IsComboBox: true })
        {
            return;
        }

        if (row.ComboBoxOptions == null || row.ComboBoxOptions.Count == 0)
        {
            return;
        }

        int current = row.SelectedIndex < 0 ? 0 : row.SelectedIndex;
        row.SelectedIndex = (current + delta + row.ComboBoxOptions.Count) % row.ComboBoxOptions.Count;
    }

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

    private void SavePerGameSettings()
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
                    ShowSaveNotification();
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

    private void ShowSaveNotification()
    {
        IsSaveNotificationVisible = true;
        TaskUtilities.RunSafely<XemuGameDetailsViewModel>(async () =>
        {
            await Task.Delay(2000);
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
                IsSaveNotificationVisible = false);
        }, "Hiding save notification");
    }

    public void OnTabExited()
    {
        CloseEditor();
        SelectionHelper.ClearSelection(PerGameRows);
    }
}