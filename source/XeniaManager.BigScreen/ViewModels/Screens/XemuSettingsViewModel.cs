using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using XeniaManager.BigScreen.Models;
using XeniaManager.BigScreen.Services;
using XeniaManager.BigScreen.Utilities;
using XeniaManager.BigScreen.ViewModels.Items;
using XeniaManager.BigScreen.ViewModels.Modals;
using XeniaManager.Core.Services;
using XeniaManager.Core.Utilities;
using XeniaManager.Logging;
using XeniaManager.Xemu;

namespace XeniaManager.BigScreen.ViewModels.Screens;

public partial class XemuSettingsViewModel : ScreenViewModel
{
    private readonly IEmulatorBackend _backend;
    private readonly IModalService _modalService;
    private readonly Task _settingsLoadTask;
    private XemuConfigRowViewModel? _editorRow;

    public ObservableCollection<XemuConfigRowViewModel> Rows { get; } = [];

    [ObservableProperty] private string _statusMessage = "";

    [ObservableProperty] private bool _isSaveNotificationVisible;
    [ObservableProperty] private string _saveNotificationMessage = "Settings Saved";

    public bool HasStatusMessage
    {
        get
        {
            return !string.IsNullOrWhiteSpace(StatusMessage);
        }
    }

    public event Action<XemuConfigRowViewModel>? RowSelectionChanged;
    public event Action<XemuConfigRowViewModel>? EditorOpened;
    public event Action? EditorClosed;

    public XemuSettingsViewModel(
        SettingsViewModel settings,
        IModalService modalService,
        IEmulatorBackend backend)
        : base(settings, modalService)
    {
        _backend = backend;
        _modalService = modalService;
        _settingsLoadTask = LoadSettingsAsync();
    }

    private async Task LoadSettingsAsync()
    {
        try
        {
            Dictionary<string, object>? config = await _backend.ReadGlobalConfigAsync();

            string GetStr(string key, string fallback)
            {
                if (config != null && config.TryGetValue(key, out object? val) && val != null)
                {
                    return Convert.ToString(val, CultureInfo.InvariantCulture) ?? fallback;
                }

                return fallback;
            }

            bool GetBool(string key, bool fallback)
            {
                if (config != null && config.TryGetValue(key, out object? val) && val is bool b)
                {
                    return b;
                }

                return fallback;
            }

            // Display
            Rows.Add(new XemuConfigRowViewModel("display.window.startup_size", "Resolution", "Display",
                new[]
                    {
                        "640x480", "720x480", "1280x720", "1280x800", "1280x960", "1920x1080", "2560x1440", "2560x1600", "3840x2160"
                    }
                    .Select(s => new XemuComboBoxOption(s, s)).ToArray(),
                GetStr("display.window.startup_size", "1280x960")));
            Rows.Add(new XemuConfigRowViewModel("display.quality.surface_scale", "Scale", null,
                new[]
                    {
                        "1", "2", "3", "4", "5", "6", "7", "8", "9", "10"
                    }
                    .Select(s => new XemuComboBoxOption(s, s)).ToArray(),
                GetStr("display.quality.surface_scale", "1")));
            Rows.Add(new XemuConfigRowViewModel("display.window.fullscreen_on_startup", "Fullscreen", null,
                GetBool("display.window.fullscreen_on_startup", false)));
            Rows.Add(new XemuConfigRowViewModel("display.window.fullscreen_exclusive", "Exclusive Fullscreen", null,
                GetBool("display.window.fullscreen_exclusive", false)));
            Rows.Add(new XemuConfigRowViewModel("display.window.vsync", "VSync", null,
                GetBool("display.window.vsync", true)));
            Rows.Add(new XemuConfigRowViewModel("display.renderer", "Renderer", null,
                new[]
                {
                    new XemuComboBoxOption("OPENGL", "OpenGL"), new XemuComboBoxOption("VULKAN", "Vulkan"), new XemuComboBoxOption("NULL", "Null")
                },
                GetStr("display.renderer", "OPENGL")));
            Rows.Add(new XemuConfigRowViewModel("display.filtering", "Filtering", null,
                new[]
                {
                    new XemuComboBoxOption("linear", "Linear"), new XemuComboBoxOption("nearest", "Nearest")
                },
                GetStr("display.filtering", "linear")));
            Rows.Add(new XemuConfigRowViewModel("display.ui.fit", "Fit", null,
                new[]
                {
                    new XemuComboBoxOption("center", "Center"), new XemuComboBoxOption("scale", "Scale"), new XemuComboBoxOption("stretch", "Stretch")
                },
                GetStr("display.ui.fit", "scale")));
            Rows.Add(new XemuConfigRowViewModel("display.ui.aspect_ratio", "Aspect Ratio", null,
                new[]
                {
                    new XemuComboBoxOption("auto", "Auto"), new XemuComboBoxOption("native", "Native"), new XemuComboBoxOption("4x3", "4:3"),
                    new XemuComboBoxOption("16x9", "16:9")
                },
                GetStr("display.ui.aspect_ratio", "auto")));
            Rows.Add(new XemuConfigRowViewModel("display.ui.auto_scale", "Auto Scale", null,
                GetBool("display.ui.auto_scale", true)));
            Rows.Add(new XemuConfigRowViewModel("display.ui.show_menubar", "Menu Bar", null,
                GetBool("display.ui.show_menubar", true)));
            Rows.Add(new XemuConfigRowViewModel("display.ui.hide_cursor", "Hide Cursor", null,
                GetBool("display.ui.hide_cursor", true)));

            // System
            Rows.Add(new XemuConfigRowViewModel("sys.files.bootrom_path", "Boot ROM", "System",
                GetStr("sys.files.bootrom_path", "")));
            Rows.Add(new XemuConfigRowViewModel("sys.files.flashrom_path", "BIOS", null,
                GetStr("sys.files.flashrom_path", "")));
            Rows.Add(new XemuConfigRowViewModel("sys.files.hdd_path", "HDD Image", null,
                GetStr("sys.files.hdd_path", "")));
            Rows.Add(new XemuConfigRowViewModel("sys.files.eeprom_path", "EEPROM", null,
                GetStr("sys.files.eeprom_path", Path.Combine(XemuBackend.InstallDir, "eeprom.bin"))));
            Rows.Add(new XemuConfigRowViewModel("sys.mem_limit", "Mem Limit", null,
                new[]
                {
                    new XemuComboBoxOption("64", "64 MB"), new XemuComboBoxOption("128", "128 MB")
                },
                GetStr("sys.mem_limit", "64")));
            Rows.Add(new XemuConfigRowViewModel("sys.avpack", "Video Mode", null,
                new[]
                {
                    new XemuComboBoxOption("hdtv", "HDTV"), new XemuComboBoxOption("composite", "Composite"), new XemuComboBoxOption("vga", "VGA"),
                    new XemuComboBoxOption("scart", "SCART")
                },
                GetStr("sys.avpack", "hdtv")));
            Rows.Add(new XemuConfigRowViewModel("perf.hard_fpu", "Hard FPU", null,
                GetBool("perf.hard_fpu", true)));

            // Audio
            Rows.Add(new XemuConfigRowViewModel("audio.use_dsp", "Use DSP", "Audio",
                GetBool("audio.use_dsp", false)));
            Rows.Add(new XemuConfigRowViewModel("audio.hrtf", "HRTF", null,
                GetBool("audio.hrtf", true)));
            Rows.Add(new XemuConfigRowViewModel("audio.volume_limit", "Volume", null,
                new[]
                    {
                        "0.5", "0.75", "1.0", "1.5", "2.0"
                    }
                    .Select(s => new XemuComboBoxOption(s, s)).ToArray(),
                GetStr("audio.volume_limit", "1.0")));

            // Performance
            Rows.Add(new XemuConfigRowViewModel("perf.cache_shaders", "Cache Shaders", "Perf",
                GetBool("perf.cache_shaders", true)));

            // General
            Rows.Add(new XemuConfigRowViewModel("general.skip_boot_anim", "Skip Boot Anim", "General",
                GetBool("general.skip_boot_anim", false)));
            Rows.Add(new XemuConfigRowViewModel("general.show_welcome", "Show Welcome", null,
                GetBool("general.show_welcome", true)));

            // Network
            Rows.Add(new XemuConfigRowViewModel("net.enable", "Enable Network", "Network",
                GetBool("net.enable", false)));

            // Input
            Rows.Add(new XemuConfigRowViewModel("input.auto_bind", "Auto Bind", "Input",
                GetBool("input.auto_bind", true)));
            Rows.Add(new XemuConfigRowViewModel("input.allow_vibration", "Vibration", null,
                GetBool("input.allow_vibration", true)));
            Rows.Add(new XemuConfigRowViewModel("input.background_input_capture", "Background Input Capture", null,
                GetBool("input.background_input_capture", false)));

            foreach (XemuConfigRowViewModel row in Rows)
            {
                row.ValueChanged += OnRowValueChanged;
            }

            SelectionHelper.SelectOnlyAt(Rows, 0);
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuSettingsViewModel>("Failed to load Xemu settings");
            Logger.LogExceptionDetails<XemuSettingsViewModel>(ex);
        }
    }

    private void OnRowValueChanged()
    {
    }

    public bool HandleInput(NavigationCommand command)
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
                SaveSettings();
                return true;
            case NavigationCommand.Back:
                return false;
            default:
                return false;
        }
    }

    public void SelectRow(XemuConfigRowViewModel row)
    {
        if (!Rows.Contains(row))
        {
            return;
        }

        SelectionHelper.SelectOnly(Rows, row);
        RowSelectionChanged?.Invoke(row);
    }

    public void ActivateRow(XemuConfigRowViewModel row)
    {
        if (!Rows.Contains(row))
        {
            return;
        }

        SelectRow(row);
        if (row.IsPath)
        {
            _ = BrowsePathAsync(row);
        }
    }

    private void MoveSelection(int delta)
    {
        int index = SelectionHelper.MoveSelection(Rows, delta);
        if (index >= 0)
        {
            RowSelectionChanged?.Invoke(Rows[index]);
        }
    }

    private void ActivateSelectedRow()
    {
        XemuConfigRowViewModel? row = Rows.FirstOrDefault(r => r.IsSelected);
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
            _ = BrowsePathAsync(row);
        }
    }

    private async Task BrowsePathAsync(XemuConfigRowViewModel row)
    {
        StatusMessage = string.Empty;
        try
        {
            string? path = await _modalService.ShowAsync(new FileBrowserViewModel(row.Label, row.PathValue));
            if (path != null)
            {
                row.SetPath(path);
                Logger.Info<XemuSettingsViewModel>($"{row.Label} set to '{path}'");
            }
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format(LocalizationHelper.GetText("FileBrowser.OpenFailed"), ex.Message);
            Logger.Error<XemuSettingsViewModel>($"File browser failed for '{row.Label}'");
            Logger.LogExceptionDetails<XemuSettingsViewModel>(ex);
        }
    }

    partial void OnStatusMessageChanged(string value) => OnPropertyChanged(nameof(HasStatusMessage));

    private void OpenEditor(XemuConfigRowViewModel row)
    {
        row.StartEdit();
        _editorRow = row;
        EditorOpened?.Invoke(row);
    }

    private void CloseEditor()
    {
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

    private void SaveSettings() => PersistSettings("Settings Saved");

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private async Task RestoreDefaultsAsync()
    {
        StatusMessage = string.Empty;
        try
        {
            await _settingsLoadTask;
            Dictionary<string, object> defaults = _backend.GetDefaultConfig();
            Dictionary<string, object>? global = await _backend.ReadGlobalConfigAsync();
            foreach (string key in new[]
                     {
                         "sys.files.bootrom_path", "sys.files.flashrom_path", "sys.files.hdd_path", "sys.files.eeprom_path", "sys.files.dvd_path"
                     })
            {
                if (global != null && global.TryGetValue(key, out object? value) && value != null)
                {
                    defaults[key] = value;
                }
            }

            await _backend.WriteGlobalConfigAsync(defaults);
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
            {
                foreach (XemuConfigRowViewModel row in Rows)
                {
                    if (defaults.TryGetValue(row.Key, out object? value) && value != null)
                    {
                        row.SetValue(value);
                    }

                    row.MarkAsSaved();
                }

                StatusMessage = string.Empty;
                ShowSaveNotification("Xemu Defaults Restored");
            });
        }
        catch (Exception ex)
        {
            Logger.Error<XemuSettingsViewModel>("Failed to restore Xemu defaults");
            Logger.LogExceptionDetails<XemuSettingsViewModel>(ex);
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
                StatusMessage = "Could not restore Xemu defaults.");
        }
    }

    private void PersistSettings(string notification)
    {
        TaskUtilities.RunSafely<XemuSettingsViewModel>(
            () => PersistSettingsAsync(notification),
            "Saving Xemu settings");
    }

    private async Task PersistSettingsAsync(string notification)
    {
        Dictionary<string, object> settings = new Dictionary<string, object>();
        foreach (XemuConfigRowViewModel row in Rows)
        {
            settings[row.Key] = row.GetTomlValue();
        }

        try
        {
            await _backend.WriteGlobalConfigAsync(settings);
            foreach (XemuConfigRowViewModel row in Rows)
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
            Logger.Error<XemuSettingsViewModel>("Failed to save Xemu settings");
            Logger.LogExceptionDetails<XemuSettingsViewModel>(ex);
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
            {
                StatusMessage = "Save failed!";
            });
        }
    }

    private void ShowSaveNotification(string message)
    {
        SaveNotificationMessage = message;
        IsSaveNotificationVisible = true;
        TaskUtilities.RunSafely<XemuSettingsViewModel>(async () =>
        {
            await Task.Delay(2000);
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
                IsSaveNotificationVisible = false);
        }, "Hiding save notification");
    }

    public void OnScreenEntered() => SelectionHelper.SelectOnlyAt(Rows, 0);

    public void OnScreenExited()
    {
        CloseEditor();
        SelectionHelper.ClearSelection(Rows);
    }
}