using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.Logging;
using XeniaManager.Services;
using XeniaManager.Xemu;

namespace XeniaManager.ViewModels.Pages;

public partial class XemuPerGameSettingsPageViewModel : ObservableObject
{
    private static readonly string[] UiScaleOptions =
    {
        "0.5", "0.75", "1", "1.25", "1.5", "2"
    };

    private static readonly string[] VolumeLimitOptions =
    {
        "0.5", "0.75", "1.0", "1.5", "2.0"
    };

    private readonly XemuBackend _backend;
    private readonly XemuMetadata _metadata;
    private readonly GameEntry _game;
    private readonly Task _settingsLoadTask;

    [ObservableProperty] private string _gameName = "";
    [ObservableProperty] private string _gameIdInput = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private bool _isSettingsLoaded;

    // Display
    [ObservableProperty] private string _resolution = "1280x960";
    [ObservableProperty] private string _surfaceScale = "1";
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
    [ObservableProperty] private bool _hardFpu = true;

    // System Files
    [ObservableProperty] private string _bootRomPath = "";
    [ObservableProperty] private string _biosPath = "";
    [ObservableProperty] private string _hddPath = "";
    [ObservableProperty] private string _eepromPath = "";

    // Audio
    [ObservableProperty] private bool _useDsp;
    [ObservableProperty] private bool _useDspJit;
    [ObservableProperty] private bool _hrtf = true;
    [ObservableProperty] private string _volumeLimit = "1.0";
    [ObservableProperty] private string _audioWorkerCount = "0";

    // Performance
    [ObservableProperty] private bool _cacheShaders = true;

    // System
    [ObservableProperty] private string _memLimit = "64";
    [ObservableProperty] private string _avpack = "hdtv";

    // General
    [ObservableProperty] private bool _skipBootAnim;
    [ObservableProperty] private bool _showWelcome = true;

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

    public XemuPerGameSettingsPageViewModel(GameEntry game, XemuMetadata metadata)
    {
        _game = game;
        _backend = App.Services.GetRequiredService<XemuBackend>();
        _metadata = metadata;

        GameName = game.Name;
        GameIdInput = game.Tag ?? game.TitleId ?? "";

        _settingsLoadTask = LoadSettingsAsync();
    }

    private async Task LoadSettingsAsync()
    {
        try
        {
            Dictionary<string, object> perGame = await _backend.ReadPerGameConfigAsync(_game);
            Dictionary<string, object>? global = await _backend.ReadGlobalConfigAsync();
            ApplyConfig(perGame, global);

            StatusMessage = "";
            IsSettingsLoaded = true;
            SaveSettingsCommand.NotifyCanExecuteChanged();
            SaveAndLaunchCommand.NotifyCanExecuteChanged();
            ResetToGlobalCommand.NotifyCanExecuteChanged();
            RestoreDefaultsCommand.NotifyCanExecuteChanged();
        }
        catch (Exception ex)
        {
            Logger.Error<XemuPerGameSettingsPageViewModel>("Failed to load per-game Xemu settings.");
            Logger.LogExceptionDetails<XemuPerGameSettingsPageViewModel>(ex);
            StatusMessage = "Could not load settings; saving is disabled.";
        }
    }

    private void ApplyConfig(Dictionary<string, object> perGame, Dictionary<string, object>? global)
    {
        Resolution = GetStr(perGame, "display.window.startup_size") ?? GetStr(global, "display.window.startup_size") ?? "1280x960";
        SurfaceScale = GetStr(perGame, "display.quality.surface_scale") ?? GetStr(global, "display.quality.surface_scale") ?? SurfaceScale;
        Fullscreen = GetBool(perGame, "display.window.fullscreen_on_startup") ?? GetBool(global, "display.window.fullscreen_on_startup") ?? Fullscreen;
        FullscreenExclusive = GetBool(perGame, "display.window.fullscreen_exclusive") ??
                              GetBool(global, "display.window.fullscreen_exclusive") ?? FullscreenExclusive;
        Vsync = GetBool(perGame, "display.window.vsync") ?? GetBool(global, "display.window.vsync") ?? Vsync;
        Renderer = GetStr(perGame, "display.renderer") ?? GetStr(global, "display.renderer") ?? Renderer;
        Filtering = GetStr(perGame, "display.filtering") ?? GetStr(global, "display.filtering") ?? Filtering;
        Fit = GetStr(perGame, "display.ui.fit") ?? GetStr(global, "display.ui.fit") ?? Fit;
        AspectRatio = GetStr(perGame, "display.ui.aspect_ratio") ?? GetStr(global, "display.ui.aspect_ratio") ?? AspectRatio;
        AutoScale = GetBool(perGame, "display.ui.auto_scale") ?? GetBool(global, "display.ui.auto_scale") ?? AutoScale;
        ShowMenubar = GetBool(perGame, "display.ui.show_menubar") ?? GetBool(global, "display.ui.show_menubar") ?? ShowMenubar;
        ShowNotifications = GetBool(perGame, "display.ui.show_notifications") ?? GetBool(global, "display.ui.show_notifications") ?? ShowNotifications;
        UseAnimations = GetBool(perGame, "display.ui.use_animations") ?? GetBool(global, "display.ui.use_animations") ?? UseAnimations;
        HideCursor = GetBool(perGame, "display.ui.hide_cursor") ?? GetBool(global, "display.ui.hide_cursor") ?? HideCursor;
        UiScale = NormalizeNumericOption(
            GetStr(perGame, "display.ui.scale") ?? GetStr(global, "display.ui.scale"),
            UiScale,
            UiScaleOptions);
        HardFpu = GetBool(perGame, "perf.hard_fpu") ?? GetBool(global, "perf.hard_fpu") ?? HardFpu;
        BootRomPath = GetNonEmptyStr(perGame, "sys.files.bootrom_path") ?? GetNonEmptyStr(global, "sys.files.bootrom_path") ?? BootRomPath;
        BiosPath = GetNonEmptyStr(perGame, "sys.files.flashrom_path") ?? GetNonEmptyStr(global, "sys.files.flashrom_path") ?? BiosPath;
        HddPath = GetNonEmptyStr(perGame, "sys.files.hdd_path") ?? GetNonEmptyStr(global, "sys.files.hdd_path") ?? HddPath;
        EepromPath = GetNonEmptyStr(perGame, "sys.files.eeprom_path") ?? GetNonEmptyStr(global, "sys.files.eeprom_path") ?? EepromPath;
        UseDsp = GetBool(perGame, "audio.use_dsp") ?? GetBool(global, "audio.use_dsp") ?? UseDsp;
        Hrtf = GetBool(perGame, "audio.hrtf") ?? GetBool(global, "audio.hrtf") ?? Hrtf;
        VolumeLimit = NormalizeNumericOption(
            GetStr(perGame, "audio.volume_limit") ?? GetStr(global, "audio.volume_limit"),
            VolumeLimit,
            VolumeLimitOptions);
        UseDspJit = GetBool(perGame, "audio.use_dsp_jit") ?? GetBool(global, "audio.use_dsp_jit") ?? UseDspJit;
        AudioWorkerCount = GetStr(perGame, "audio.vp.num_workers") ?? GetStr(global, "audio.vp.num_workers") ?? AudioWorkerCount;
        CacheShaders = GetBool(perGame, "perf.cache_shaders") ?? GetBool(global, "perf.cache_shaders") ?? CacheShaders;
        MemLimit = GetStr(perGame, "sys.mem_limit") ?? GetStr(global, "sys.mem_limit") ?? MemLimit;
        Avpack = GetStr(perGame, "sys.avpack") ?? GetStr(global, "sys.avpack") ?? Avpack;
        SkipBootAnim = GetBool(perGame, "general.skip_boot_anim") ?? GetBool(global, "general.skip_boot_anim") ?? SkipBootAnim;
        ShowWelcome = GetBool(perGame, "general.show_welcome") ?? GetBool(global, "general.show_welcome") ?? ShowWelcome;
        NetworkEnable = GetBool(perGame, "net.enable") ?? GetBool(global, "net.enable") ?? NetworkEnable;
        NetworkBackend = GetStr(perGame, "net.backend") ?? GetStr(global, "net.backend") ?? NetworkBackend;
        NetworkPcapInterface = GetStr(perGame, "net.pcap.netif") ?? GetStr(global, "net.pcap.netif") ?? NetworkPcapInterface;
        NetworkUdpBindAddress = GetStr(perGame, "net.udp.bind_addr") ?? GetStr(global, "net.udp.bind_addr") ?? NetworkUdpBindAddress;
        NetworkUdpRemoteAddress = GetStr(perGame, "net.udp.remote_addr") ?? GetStr(global, "net.udp.remote_addr") ?? NetworkUdpRemoteAddress;
        AutoBind = GetBool(perGame, "input.auto_bind") ?? GetBool(global, "input.auto_bind") ?? AutoBind;
        AllowVibration = GetBool(perGame, "input.allow_vibration") ?? GetBool(global, "input.allow_vibration") ?? AllowVibration;
        BackgroundInputCapture = GetBool(perGame, "input.background_input_capture") ??
                                 GetBool(global, "input.background_input_capture") ?? BackgroundInputCapture;
        GamecontrollerDbPath = GetStr(perGame, "input.gamecontrollerdb_path") ?? GetStr(global, "input.gamecontrollerdb_path") ?? "";
    }

    private static string? GetStr(Dictionary<string, object>? config, string key)
        => config != null && config.TryGetValue(key, out object? val) && val != null
            ? Convert.ToString(val, CultureInfo.InvariantCulture)
            : null;

    private static string? GetNonEmptyStr(Dictionary<string, object>? config, string key)
        => GetStr(config, key) is { Length: > 0 } value ? value : null;

    private static bool? GetBool(Dictionary<string, object>? config, string key)
        => config != null && config.TryGetValue(key, out object? val) && val is bool b ? b : (bool?)null;

    internal static string NormalizeNumericOption(string? value, string fallback, IReadOnlyList<string> options)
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

        if (!int.TryParse(AudioWorkerCount, NumberStyles.Integer, CultureInfo.InvariantCulture, out int audioWorkerCount))
        {
            return SetInvalidNumericSetting("DSP Worker Threads");
        }

        settings = new Dictionary<string, object>
        {
            ["display.window.startup_size"] = Resolution,
            ["display.quality.surface_scale"] = surfaceScale,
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
            ["perf.hard_fpu"] = HardFpu,
            ["sys.files.bootrom_path"] = BootRomPath,
            ["sys.files.flashrom_path"] = BiosPath,
            ["sys.files.hdd_path"] = HddPath,
            ["sys.files.eeprom_path"] = EepromPath,
            ["audio.use_dsp"] = UseDsp,
            ["audio.use_dsp_jit"] = UseDspJit,
            ["audio.hrtf"] = Hrtf,
            ["audio.volume_limit"] = volumeLimit,
            ["audio.vp.num_workers"] = audioWorkerCount,
            ["perf.cache_shaders"] = CacheShaders,
            ["sys.mem_limit"] = MemLimit,
            ["sys.avpack"] = Avpack,
            ["general.skip_boot_anim"] = SkipBootAnim,
            ["general.show_welcome"] = ShowWelcome,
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
    private async Task SaveSettingsAsync()
    {
        if (!TryBuildSettings(out Dictionary<string, object> settings))
        {
            return;
        }

        try
        {
            await _backend.WritePerGameConfigAsync(_game, settings);
            await App.Services.GetRequiredService<NavigationService>().NavigateToTag("XemuLibrary");
        }
        catch (Exception ex)
        {
            Logger.Error<XemuPerGameSettingsPageViewModel>("Failed to save per-game Xemu settings.");
            Logger.LogExceptionDetails<XemuPerGameSettingsPageViewModel>(ex);
            StatusMessage = "Could not save per-game settings.";
        }
    }

    [RelayCommand]
    private async Task ResetToGlobalAsync()
    {
        StatusMessage = "";
        try
        {
            await _settingsLoadTask;
            await _backend.ResetPerGameConfigAsync(_game);
            Dictionary<string, object>? global = await _backend.ReadGlobalConfigAsync();
            ApplyConfig(new Dictionary<string, object>(), global);
            StatusMessage = "Global Settings Restored";
        }
        catch (Exception ex)
        {
            Logger.Error<XemuPerGameSettingsPageViewModel>("Failed to restore global Xemu settings for this game.");
            Logger.LogExceptionDetails<XemuPerGameSettingsPageViewModel>(ex);
            StatusMessage = "Could not restore global settings.";
        }
    }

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

            await _backend.WritePerGameConfigAsync(_game, defaults);
            ApplyConfig(defaults, global);
            StatusMessage = "Xemu Defaults Restored";
        }
        catch (Exception ex)
        {
            Logger.Error<XemuPerGameSettingsPageViewModel>("Failed to restore Xemu defaults for this game.");
            Logger.LogExceptionDetails<XemuPerGameSettingsPageViewModel>(ex);
            StatusMessage = "Could not restore Xemu defaults.";
        }
    }

    [RelayCommand(CanExecute = nameof(CanSaveSettings))]
    private async Task SaveAndLaunchAsync()
    {
        if (!TryBuildSettings(out Dictionary<string, object> settings))
        {
            return;
        }

        try
        {
            await _backend.WritePerGameConfigAsync(_game, settings);
        }
        catch (Exception ex)
        {
            Logger.Error<XemuPerGameSettingsPageViewModel>("Failed to save per-game Xemu settings before launch.");
            Logger.LogExceptionDetails<XemuPerGameSettingsPageViewModel>(ex);
            StatusMessage = "Could not save per-game settings.";
            return;
        }

        try
        {
            await _backend.LaunchGameAsync(_game);
            await App.Services.GetRequiredService<NavigationService>().NavigateToTag("XemuLibrary");
        }
        catch (Exception ex)
        {
            Logger.Error<XemuPerGameSettingsPageViewModel>("Failed to launch Xemu with per-game settings.");
            Logger.LogExceptionDetails<XemuPerGameSettingsPageViewModel>(ex);
            StatusMessage = "Settings were saved, but Xemu could not be launched.";
        }
    }

    private bool CanSaveSettings() => IsSettingsLoaded;

    public void DoLookup()
    {
        string input = GameIdInput?.Trim() ?? "";
        if (string.IsNullOrEmpty(input))
        {
            return;
        }

        (string? name, string? rating, string? titleId)? result = _metadata.Lookup(input);
        if (result == null)
        {
            StatusMessage = "Not found — try a Title ID, Tag, or game name";
            return;
        }

        (string? name, string? rating, string? titleId) = result.Value;

        if (titleId != null)
        {
            _game.TitleId = titleId;
        }

        if (rating != null)
        {
            _game.CompatibilityStatus = rating;
        }

        string displayName = name ?? _game.Tag ?? "?";
        string compatText = rating ?? "no compat data";
        StatusMessage = $"Found: {displayName} [{titleId}] {compatText}";

        // Download box art and refresh
        if (titleId != null)
        {
            _ = DownloadArtSafeAsync(titleId);
        }

        // Persist to game_info.json
        App.Services.GetRequiredService<XemuLibraryPageViewModel>().SaveGameInfo();
    }

    private async Task DownloadArtSafeAsync(string titleId)
    {
        try
        {
            await _metadata.DownloadBoxArtAsync(titleId);
            Avalonia.Threading.Dispatcher.UIThread.Invoke(() =>
            {
                _game.BoxArtPath = _metadata.GetBoxArtPath(titleId);
            });
        }
        catch { }
    }
}