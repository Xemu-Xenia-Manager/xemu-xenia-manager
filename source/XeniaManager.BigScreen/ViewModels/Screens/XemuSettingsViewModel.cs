using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using XeniaManager.BigScreen.Models;
using XeniaManager.BigScreen.Services;
using XeniaManager.BigScreen.Utilities;
using XeniaManager.BigScreen.ViewModels.Items;
using XeniaManager.Logging;
using XeniaManager.Xemu;

namespace XeniaManager.BigScreen.ViewModels.Screens;

public partial class XemuSettingsViewModel : ScreenViewModel
{
    public partial class SettingRow : ObservableObject
    {
        [ObservableProperty] private bool _isSelected;
        [ObservableProperty] private bool _isDirty;

        public string Label { get; }
        public string Section { get; }
        public string Key { get; }

        private readonly string[] _options;
        private int _currentIndex;
        private string _originalValue;

        public bool IsPath
        {
            get
            {
                return _options.Length == 1;
            }
        }

        public SettingRow(string label, string section, string key, string[] options, string originalValue)
        {
            Label = label;
            Section = section;
            Key = key;
            _options = options;
            _originalValue = originalValue;
            _currentIndex = Math.Max(0, Array.IndexOf(options, originalValue));
        }

        public string CurrentValue
        {
            get
            {
                return _options[_currentIndex];
            }
        }

        public bool IsToggle
        {
            get
            {
                return _options.Length == 2 && _options[0] == "true" && _options[1] == "false";
            }
        }

        public string DisplayValue
        {
            get
            {
                return IsToggle
                    ? (CurrentValue == "true" ? "On" : "Off")
                    : CurrentValue;
            }
        }

        public void Move(int delta)
        {
            int newIdx = (_currentIndex + delta + _options.Length) % _options.Length;
            if (newIdx != _currentIndex)
            {
                _currentIndex = newIdx;
                IsDirty = CurrentValue != _originalValue;
                OnPropertyChanged(nameof(CurrentValue));
                OnPropertyChanged(nameof(DisplayValue));
            }
        }

        public object GetTomlValue()
        {
            if (IsToggle)
            {
                return CurrentValue == "true";
            }

            if (int.TryParse(CurrentValue, out int i))
            {
                return i;
            }

            if (float.TryParse(CurrentValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float f))
            {
                return f;
            }

            return CurrentValue;
        }
    }

    private readonly IEmulatorBackend _backend;
    private readonly List<SettingRow> _rows = new List<SettingRow>();

    public ObservableCollection<SettingRow> Rows { get; } = new ObservableCollection<SettingRow>();

    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _hasChanges;

    public int SelectedIndex { get; private set; }

    public XemuSettingsViewModel(
        SettingsViewModel settings,
        IModalService modalService,
        IEmulatorBackend backend)
        : base(settings, modalService)
    {
        _backend = backend;
        _ = LoadSettingsAsync();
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
                    return val.ToString()!;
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

            string res = GetStr("display.window.startup_size", "1280x960");
            bool fs = GetBool("display.window.fullscreen_on_startup", false);
            bool vs = GetBool("display.window.vsync", true);
            string rend = GetStr("display.renderer", "OPENGL");
            string filt = GetStr("display.filtering", "linear");
            string fit = GetStr("display.ui.fit", "scale");
            string ar = GetStr("display.ui.aspect_ratio", "auto");
            bool ascale = GetBool("display.ui.auto_scale", true);
            bool menubar = GetBool("display.ui.show_menubar", true);
            bool hidecur = GetBool("display.ui.hide_cursor", true);
            string scale = GetStr("display.quality.surface_scale", "1");
            string bootrom = GetStr("sys.files.bootrom_path", "");
            string bios = GetStr("sys.files.flashrom_path", "");
            string hdd = GetStr("sys.files.hdd_path", "");
            bool dsp = GetBool("audio.use_dsp", false);
            bool hrtf = GetBool("audio.hrtf", true);
            string vol = GetStr("audio.volume_limit", "1.0");
            bool cache = GetBool("perf.cache_shaders", true);
            string mem = GetStr("sys.mem_limit", "64");
            string avpack = GetStr("sys.avpack", "hdtv");
            bool skip = GetBool("general.skip_boot_anim", false);
            bool welcome = GetBool("general.show_welcome", true);
            bool net = GetBool("net.enable", false);
            bool autobind = GetBool("input.auto_bind", true);
            bool vib = GetBool("input.allow_vibration", true);

            _rows.Clear();
            _rows.Add(new SettingRow("Resolution", "Display", "display.window.startup_size",
                new[]
                {
                    "640x480", "720x480", "1280x720", "1280x800", "1280x960", "1920x1080", "2560x1440", "2560x1600", "3840x2160"
                }, res));
            _rows.Add(new SettingRow("Scale", "Display", "display.quality.surface_scale",
                new[]
                {
                    "1", "2", "3", "4", "5", "6", "7", "8", "9", "10"
                }, scale));
            _rows.Add(new SettingRow("Fullscreen", "Display", "display.window.fullscreen_on_startup",
                new[]
                {
                    "false", "true"
                }, fs ? "true" : "false"));
            _rows.Add(new SettingRow("VSync", "Display", "display.window.vsync",
                new[]
                {
                    "true", "false"
                }, vs ? "true" : "false"));
            _rows.Add(new SettingRow("Renderer", "Display", "display.renderer",
                new[]
                {
                    "OPENGL", "VULKAN"
                }, rend));
            _rows.Add(new SettingRow("Filtering", "Display", "display.filtering",
                new[]
                {
                    "linear", "nearest"
                }, filt));
            _rows.Add(new SettingRow("Fit", "Display", "display.ui.fit",
                new[]
                {
                    "center", "scale", "stretch"
                }, fit));
            _rows.Add(new SettingRow("Aspect", "Display", "display.ui.aspect_ratio",
                new[]
                {
                    "auto", "native", "4x3", "16x9"
                }, ar));
            _rows.Add(new SettingRow("Auto Scale", "Display", "display.ui.auto_scale",
                new[]
                {
                    "true", "false"
                }, ascale ? "true" : "false"));
            _rows.Add(new SettingRow("Menu Bar", "Display", "display.ui.show_menubar",
                new[]
                {
                    "true", "false"
                }, menubar ? "true" : "false"));
            _rows.Add(new SettingRow("Hide Cursor", "Display", "display.ui.hide_cursor",
                new[]
                {
                    "true", "false"
                }, hidecur ? "true" : "false"));
            _rows.Add(new SettingRow("Boot ROM", "System", "sys.files.bootrom_path",
                new[]
                {
                    bootrom
                }, bootrom));
            _rows.Add(new SettingRow("BIOS", "System", "sys.files.flashrom_path",
                new[]
                {
                    bios
                }, bios));
            _rows.Add(new SettingRow("HDD Image", "System", "sys.files.hdd_path",
                new[]
                {
                    hdd
                }, hdd));
            _rows.Add(new SettingRow("Mem Limit", "System", "sys.mem_limit",
                new[]
                {
                    "64", "128"
                }, mem));
            _rows.Add(new SettingRow("Video Mode", "System", "sys.avpack",
                new[]
                {
                    "hdtv", "composite", "vga", "scart"
                }, avpack));
            _rows.Add(new SettingRow("Use DSP", "Audio", "audio.use_dsp",
                new[]
                {
                    "false", "true"
                }, dsp ? "true" : "false"));
            _rows.Add(new SettingRow("HRTF", "Audio", "audio.hrtf",
                new[]
                {
                    "true", "false"
                }, hrtf ? "true" : "false"));
            _rows.Add(new SettingRow("Volume", "Audio", "audio.volume_limit",
                new[]
                {
                    "0.5", "0.75", "1.0", "1.5", "2.0"
                }, vol));
            _rows.Add(new SettingRow("Cache Shaders", "Perf", "perf.cache_shaders",
                new[]
                {
                    "true", "false"
                }, cache ? "true" : "false"));
            _rows.Add(new SettingRow("Skip Boot", "General", "general.skip_boot_anim",
                new[]
                {
                    "false", "true"
                }, skip ? "true" : "false"));
            _rows.Add(new SettingRow("Welcome", "General", "general.show_welcome",
                new[]
                {
                    "true", "false"
                }, welcome ? "true" : "false"));
            _rows.Add(new SettingRow("Network", "Network", "net.enable",
                new[]
                {
                    "false", "true"
                }, net ? "true" : "false"));
            _rows.Add(new SettingRow("Auto Bind", "Input", "input.auto_bind",
                new[]
                {
                    "true", "false"
                }, autobind ? "true" : "false"));
            _rows.Add(new SettingRow("Vibration", "Input", "input.allow_vibration",
                new[]
                {
                    "true", "false"
                }, vib ? "true" : "false"));

            Rows.Clear();
            foreach (SettingRow row in _rows)
            {
                Rows.Add(row);
            }

            SelectedIndex = 0;
            Rows[0].IsSelected = true;
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuSettingsViewModel>("Failed to load Xemu settings");
            Logger.LogExceptionDetails<XemuSettingsViewModel>(ex);
        }
    }

    public void HandleInput(NavigationCommand command)
    {
        if (Rows.Count == 0)
        {
            return;
        }

        switch (command)
        {
            case NavigationCommand.MoveUp:
                MoveSelection(-1);
                break;
            case NavigationCommand.MoveDown:
                MoveSelection(1);
                break;
            case NavigationCommand.MoveLeft:
                Rows[SelectedIndex].Move(-1);
                break;
            case NavigationCommand.MoveRight:
                Rows[SelectedIndex].Move(1);
                break;
            case NavigationCommand.Activate:
                TaskUtilities.RunSafely<XemuSettingsViewModel>(SaveSettingsAsync, "Saving Xemu settings");
                break;
            case NavigationCommand.Back:
                break;
        }
    }

    private void MoveSelection(int delta)
    {
        SettingRow old = Rows[SelectedIndex];
        old.IsSelected = false;
        SelectedIndex = (SelectedIndex + delta + Rows.Count) % Rows.Count;
        Rows[SelectedIndex].IsSelected = true;
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        Dictionary<string, object> settings = new Dictionary<string, object>();
        foreach (SettingRow row in _rows)
        {
            if (!row.IsPath)
            {
                settings[row.Key] = row.GetTomlValue();
            }
        }

        try
        {
            await _backend.WriteGlobalConfigAsync(settings);
            StatusMessage = "Settings saved!";
            foreach (SettingRow row in _rows)
            {
                row.IsDirty = false;
            }
        }
        catch (Exception ex)
        {
            Logger.Error<XemuSettingsViewModel>("Failed to save Xemu settings");
            Logger.LogExceptionDetails<XemuSettingsViewModel>(ex);
            StatusMessage = "Save failed!";
        }
    }
}