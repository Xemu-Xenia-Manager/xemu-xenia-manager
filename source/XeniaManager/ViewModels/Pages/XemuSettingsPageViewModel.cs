using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.Logging;
using XeniaManager.Xemu;

namespace XeniaManager.ViewModels.Pages;

public partial class XemuSettingsPageViewModel : ObservableObject
{
    private static readonly string[] VolumeLimitOptions =
    {
        "0.5", "0.75", "1.0", "1.5", "2.0"
    };

    private readonly XemuBackend _backend;
    private readonly Task _settingsLoadTask;
    private CancellationTokenSource? _statusMessageCancellation;

    // Display
    [ObservableProperty] private string _resolution = "1280x960";
    [ObservableProperty] private bool _fullscreen;
    [ObservableProperty] private bool _fullscreenExclusive;
    [ObservableProperty] private bool _vsync = true;
    [ObservableProperty] private string _renderer = "OPENGL";
    [ObservableProperty] private string _filtering = "linear";
    [ObservableProperty] private string _fit = "scale";
    [ObservableProperty] private string _aspectRatio = "auto";
    [ObservableProperty] private bool _autoScale = true;
    [ObservableProperty] private bool _showMenubar = true;
    [ObservableProperty] private bool _showNotifications = true;
    [ObservableProperty] private bool _useAnimations = true;
    [ObservableProperty] private bool _hideCursor = true;
    [ObservableProperty] private string _uiScale = "1";
    [ObservableProperty] private string _surfaceScale = "1";

    // System Files
    [ObservableProperty] private string _bootRomPath = "";
    [ObservableProperty] private string _biosPath = "";
    [ObservableProperty] private string _hddPath = "";
    [ObservableProperty] private string _eepromPath = "";
    [ObservableProperty] private string _coversDir = "";

    // Audio
    [ObservableProperty] private bool _useDsp;
    [ObservableProperty] private bool _useDspJit;
    [ObservableProperty] private bool _hrtf = true;
    [ObservableProperty] private string _volumeLimit = "1.0";
    [ObservableProperty] private string _audioWorkerCount = "0";

    // Performance
    [ObservableProperty] private bool _cacheShaders = true;
    [ObservableProperty] private bool _hardFpu = true;

    // System
    [ObservableProperty] private string _memLimit = "64";
    [ObservableProperty] private string _avpack = "hdtv";

    // General
    [ObservableProperty] private bool _skipBootAnim;
    [ObservableProperty] private bool _showWelcome = true;
    [ObservableProperty] private bool _checkUpdates = true;
    [ObservableProperty] private string _screenshotDir = "";

    // Network
    [ObservableProperty] private bool _networkEnable;
    [ObservableProperty] private string _networkBackend = "nat";
    [ObservableProperty] private string _networkPcapInterface = "";
    [ObservableProperty] private string _networkUdpBindAddress = "0.0.0.0:9368";
    [ObservableProperty] private string _networkUdpRemoteAddress = "1.2.3.4:9368";

    // Input
    [ObservableProperty] private bool _autoBind = true;
    [ObservableProperty] private bool _allowVibration = true;
    [ObservableProperty] private bool _backgroundInputCapture;
    [ObservableProperty] private string _gamecontrollerDbPath = "";

    // Status
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _isSettingsLoaded;

    public List<string> Resolutions { get; } = new List<string>
    {
        "last_used",
        "640x480",
        "720x480",
        "1280x720",
        "1280x800",
        "1280x960",
        "1920x1080",
        "2560x1440",
        "2560x1600",
        "2560x1920",
        "3840x2160"
    };

    public XemuSettingsPageViewModel()
    {
        _backend = App.Services.GetRequiredService<XemuBackend>();
        _settingsLoadTask = LoadSettingsAsync();
    }

    private async Task LoadSettingsAsync()
    {
        try
        {
            Dictionary<string, object> config = await _backend.ReadGlobalConfigAsync()
                                                ?? new Dictionary<string, object>();
            ApplyConfig(config);

            StatusMessage = "";
            IsSettingsLoaded = true;
            SaveSettingsCommand.NotifyCanExecuteChanged();
        }
        catch (Exception ex)
        {
            Logger.Error<XemuSettingsPageViewModel>("Failed to load global Xemu settings.");
            Logger.LogExceptionDetails<XemuSettingsPageViewModel>(ex);
            StatusMessage = "Could not load settings; saving is disabled.";
        }
    }

    private void ApplyConfig(Dictionary<string, object> config)
    {
        Resolution = GetStr(config, "display.window.startup_size") ?? "1280x960";
        Fullscreen = GetBool(config, "display.window.fullscreen_on_startup") ?? false;
        FullscreenExclusive = GetBool(config, "display.window.fullscreen_exclusive") ?? false;
        Vsync = GetBool(config, "display.window.vsync") ?? true;
        Renderer = GetStr(config, "display.renderer") ?? "OPENGL";
        Filtering = GetStr(config, "display.filtering") ?? "linear";
        Fit = GetStr(config, "display.ui.fit") ?? "scale";
        AspectRatio = GetStr(config, "display.ui.aspect_ratio") ?? "auto";
        AutoScale = GetBool(config, "display.ui.auto_scale") ?? true;
        ShowMenubar = GetBool(config, "display.ui.show_menubar") ?? true;
        ShowNotifications = GetBool(config, "display.ui.show_notifications") ?? true;
        UseAnimations = GetBool(config, "display.ui.use_animations") ?? true;
        HideCursor = GetBool(config, "display.ui.hide_cursor") ?? true;
        UiScale = GetStr(config, "display.ui.scale") ?? "1";
        SurfaceScale = GetStr(config, "display.quality.surface_scale") ?? "1";
        BootRomPath = GetStr(config, "sys.files.bootrom_path") ?? "";
        BiosPath = GetStr(config, "sys.files.flashrom_path") ?? "";
        HddPath = GetStr(config, "sys.files.hdd_path") ?? "";
        EepromPath = GetStr(config, "sys.files.eeprom_path") ?? "";
        CoversDir = GetStr(config, "general.covers_dir") ?? "";
        UseDsp = GetBool(config, "audio.use_dsp") ?? false;
        UseDspJit = GetBool(config, "audio.use_dsp_jit") ?? false;
        Hrtf = GetBool(config, "audio.hrtf") ?? true;
        VolumeLimit = NormalizeNumericOption(GetStr(config, "audio.volume_limit"), "1.0", VolumeLimitOptions);
        AudioWorkerCount = GetStr(config, "audio.vp.num_workers") ?? "0";
        CacheShaders = GetBool(config, "perf.cache_shaders") ?? true;
        HardFpu = GetBool(config, "perf.hard_fpu") ?? true;
        MemLimit = GetStr(config, "sys.mem_limit") ?? "64";
        Avpack = GetStr(config, "sys.avpack") ?? "hdtv";
        SkipBootAnim = GetBool(config, "general.skip_boot_anim") ?? false;
        ShowWelcome = GetBool(config, "general.show_welcome") ?? true;
        CheckUpdates = GetBool(config, "general.updates.check") ?? true;
        ScreenshotDir = GetStr(config, "general.screenshot_dir") ?? "";
        NetworkEnable = GetBool(config, "net.enable") ?? false;
        NetworkBackend = GetStr(config, "net.backend") ?? "nat";
        NetworkPcapInterface = GetStr(config, "net.pcap.netif") ?? "";
        NetworkUdpBindAddress = GetStr(config, "net.udp.bind_addr") ?? "0.0.0.0:9368";
        NetworkUdpRemoteAddress = GetStr(config, "net.udp.remote_addr") ?? "1.2.3.4:9368";
        AutoBind = GetBool(config, "input.auto_bind") ?? true;
        AllowVibration = GetBool(config, "input.allow_vibration") ?? true;
        BackgroundInputCapture = GetBool(config, "input.background_input_capture") ?? false;
        GamecontrollerDbPath = GetStr(config, "input.gamecontrollerdb_path") ?? "";
    }

    private static string? GetStr(Dictionary<string, object> config, string key)
        => config.TryGetValue(key, out object? val) && val != null
            ? Convert.ToString(val, CultureInfo.InvariantCulture)
            : null;

    private static bool? GetBool(Dictionary<string, object> config, string key)
        => config.TryGetValue(key, out object? val) && val is bool b ? b : (bool?)null;

    private bool TryBuildSettings(out Dictionary<string, object> settings)
    {
        settings = new Dictionary<string, object>();
        if (!int.TryParse(SurfaceScale, NumberStyles.Integer, CultureInfo.InvariantCulture, out int surfaceScale))
        {
            return SetInvalidNumericSetting("Resolution Scale");
        }

        if (!double.TryParse(UiScale, NumberStyles.Float, CultureInfo.InvariantCulture, out double uiScale)
            || !double.IsFinite(uiScale))
        {
            return SetInvalidNumericSetting("UI Scale");
        }

        if (!double.TryParse(VolumeLimit, NumberStyles.Float, CultureInfo.InvariantCulture, out double volumeLimit)
            || !double.IsFinite(volumeLimit))
        {
            return SetInvalidNumericSetting("Volume Limit");
        }

        if (!int.TryParse(AudioWorkerCount, NumberStyles.Integer, CultureInfo.InvariantCulture,
                out int audioWorkerCount))
        {
            return SetInvalidNumericSetting("DSP Worker Threads");
        }

        settings = new Dictionary<string, object>
        {
            ["display.window.startup_size"] = Resolution,
            ["display.window.fullscreen_on_startup"] = Fullscreen,
            ["display.window.fullscreen_exclusive"] = FullscreenExclusive,
            ["display.window.vsync"] = Vsync,
            ["display.renderer"] = Renderer,
            ["display.filtering"] = Filtering,
            ["display.ui.fit"] = Fit,
            ["display.ui.aspect_ratio"] = AspectRatio,
            ["display.ui.auto_scale"] = AutoScale,
            ["display.ui.show_menubar"] = ShowMenubar,
            ["display.ui.show_notifications"] = ShowNotifications,
            ["display.ui.use_animations"] = UseAnimations,
            ["display.ui.hide_cursor"] = HideCursor,
            ["display.ui.scale"] = uiScale,
            ["display.quality.surface_scale"] = surfaceScale,
            ["sys.files.bootrom_path"] = BootRomPath,
            ["sys.files.flashrom_path"] = BiosPath,
            ["sys.files.hdd_path"] = HddPath,
            ["sys.files.eeprom_path"] = EepromPath,
            ["general.covers_dir"] = CoversDir,
            ["audio.use_dsp"] = UseDsp,
            ["audio.use_dsp_jit"] = UseDspJit,
            ["audio.hrtf"] = Hrtf,
            ["audio.volume_limit"] = volumeLimit,
            ["audio.vp.num_workers"] = audioWorkerCount,
            ["perf.cache_shaders"] = CacheShaders,
            ["perf.hard_fpu"] = HardFpu,
            ["sys.mem_limit"] = MemLimit,
            ["sys.avpack"] = Avpack,
            ["general.skip_boot_anim"] = SkipBootAnim,
            ["general.show_welcome"] = ShowWelcome,
            ["general.updates.check"] = CheckUpdates,
            ["general.screenshot_dir"] = ScreenshotDir,
            ["net.enable"] = NetworkEnable,
            ["net.backend"] = NetworkBackend,
            ["net.pcap.netif"] = NetworkPcapInterface,
            ["net.udp.bind_addr"] = NetworkUdpBindAddress,
            ["net.udp.remote_addr"] = NetworkUdpRemoteAddress,
            ["input.auto_bind"] = AutoBind,
            ["input.allow_vibration"] = AllowVibration,
            ["input.background_input_capture"] = BackgroundInputCapture,
            ["input.gamecontrollerdb_path"] = GamecontrollerDbPath
        };
        return true;
    }

    private bool SetInvalidNumericSetting(string settingName)
    {
        StatusMessage = $"Select a valid {settingName} value before saving.";
        return false;
    }

    [RelayCommand(CanExecute = nameof(CanSaveSettings))]
    private async Task SaveSettingsAsync() => await PersistSettingsAsync("Settings Saved");

    [RelayCommand]
    private async Task RestoreDefaultsAsync()
    {
        StatusMessage = "";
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
            ApplyConfig(defaults);
            ShowSavedMessage("Xemu Defaults Restored");
        }
        catch (Exception ex)
        {
            Logger.Error<XemuSettingsPageViewModel>("Failed to restore Xemu defaults.");
            Logger.LogExceptionDetails<XemuSettingsPageViewModel>(ex);
            StatusMessage = "Could not restore Xemu defaults.";
        }
    }

    private async Task PersistSettingsAsync(string successMessage)
    {
        if (!TryBuildSettings(out Dictionary<string, object> settings))
        {
            return;
        }

        StatusMessage = "";
        try
        {
            await _backend.WriteGlobalConfigAsync(settings);
            ShowSavedMessage(successMessage);
        }
        catch (Exception ex)
        {
            Logger.Error<XemuSettingsPageViewModel>("Failed to save global Xemu settings.");
            Logger.LogExceptionDetails<XemuSettingsPageViewModel>(ex);
            StatusMessage = "Could not save global settings.";
        }
    }

    private bool CanSaveSettings() => IsSettingsLoaded;

    private static string NormalizeNumericOption(
        string? value,
        string fallback,
        IReadOnlyList<string> options)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        foreach (string option in options)
        {
            if (string.Equals(value, option, StringComparison.Ordinal))
            {
                return option;
            }

            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double numericValue)
                && double.TryParse(option, NumberStyles.Float, CultureInfo.InvariantCulture, out double numericOption)
                && numericValue.Equals(numericOption))
            {
                return option;
            }
        }

        return value;
    }

    private void ShowSavedMessage(string message)
    {
        CancellationTokenSource cancellation = new CancellationTokenSource();
        CancellationTokenSource? previousCancellation = _statusMessageCancellation;
        _statusMessageCancellation = cancellation;
        previousCancellation?.Cancel();

        StatusMessage = message;
        _ = ClearSavedMessageAsync(cancellation);
    }

    private async Task ClearSavedMessageAsync(CancellationTokenSource cancellation)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5), cancellation.Token);
            if (ReferenceEquals(_statusMessageCancellation, cancellation))
            {
                StatusMessage = "";
                _statusMessageCancellation = null;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            cancellation.Dispose();
        }
    }
}