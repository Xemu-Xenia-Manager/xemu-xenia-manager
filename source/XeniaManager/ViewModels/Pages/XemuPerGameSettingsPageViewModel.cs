using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.Services;
using XeniaManager.Xemu;

namespace XeniaManager.ViewModels.Pages;

public partial class XemuPerGameSettingsPageViewModel : ObservableObject
{
    private readonly XemuBackend _backend;
    private readonly XemuMetadata _metadata;
    private readonly GameEntry _game;

    [ObservableProperty] private string _gameName = "";
    [ObservableProperty] private string _gameIdInput = "";
    [ObservableProperty] private string _statusMessage = "";

    // Display
    [ObservableProperty] private string _resolution = "1280x960";
    [ObservableProperty] private string _surfaceScale = "1";
    [ObservableProperty] private bool _fullscreen;
    [ObservableProperty] private bool _vsync = true;
    [ObservableProperty] private string _renderer = "OPENGL";
    [ObservableProperty] private string _filtering = "linear";
    [ObservableProperty] private string _fit = "scale";
    [ObservableProperty] private string _aspectRatio = "auto";
    [ObservableProperty] private bool _autoScale = true;
    [ObservableProperty] private bool _showMenubar = true;
    [ObservableProperty] private bool _hideCursor = true;
    [ObservableProperty] private bool _hardFpu;

    // System Files
    [ObservableProperty] private string _bootRomPath = "";
    [ObservableProperty] private string _biosPath = "";
    [ObservableProperty] private string _hddPath = "";

    // Audio
    [ObservableProperty] private bool _useDsp;
    [ObservableProperty] private bool _hrtf = true;
    [ObservableProperty] private string _volumeLimit = "1.0";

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

    // Input
    [ObservableProperty] private bool _autoBind = true;
    [ObservableProperty] private bool _allowVibration = true;

    public List<string> Resolutions { get; } = new List<string>
    {
        "640x480",
        "720x480",
        "1280x720",
        "1280x800",
        "1280x960",
        "1920x1080",
        "2560x1440",
        "2560x1600",
        "3840x2160"
    };

    public XemuPerGameSettingsPageViewModel(GameEntry game, XemuMetadata metadata)
    {
        _game = game;
        _backend = App.Services.GetRequiredService<XemuBackend>();
        _metadata = metadata;

        GameName = game.Name;
        GameIdInput = game.Tag ?? game.TitleId ?? "";

        _ = LoadSettingsAsync();
    }

    private async Task LoadSettingsAsync()
    {
        Dictionary<string, object> perGame = await _backend.ReadPerGameConfigAsync(_game);
        Dictionary<string, object>? global = await _backend.ReadGlobalConfigAsync();

        Resolution = GetStr(perGame, "display.window.startup_size") ?? GetStr(global, "display.window.startup_size") ?? Resolution;
        SurfaceScale = GetStr(perGame, "display.quality.surface_scale") ?? GetStr(global, "display.quality.surface_scale") ?? SurfaceScale;
        Fullscreen = GetBool(perGame, "display.window.fullscreen_on_startup") ?? GetBool(global, "display.window.fullscreen_on_startup") ?? Fullscreen;
        Vsync = GetBool(perGame, "display.window.vsync") ?? GetBool(global, "display.window.vsync") ?? Vsync;
        Renderer = GetStr(perGame, "display.renderer") ?? GetStr(global, "display.renderer") ?? Renderer;
        Filtering = GetStr(perGame, "display.filtering") ?? GetStr(global, "display.filtering") ?? Filtering;
        Fit = GetStr(perGame, "display.ui.fit") ?? GetStr(global, "display.ui.fit") ?? Fit;
        AspectRatio = GetStr(perGame, "display.ui.aspect_ratio") ?? GetStr(global, "display.ui.aspect_ratio") ?? AspectRatio;
        AutoScale = GetBool(perGame, "display.ui.auto_scale") ?? GetBool(global, "display.ui.auto_scale") ?? AutoScale;
        ShowMenubar = GetBool(perGame, "display.ui.show_menubar") ?? GetBool(global, "display.ui.show_menubar") ?? ShowMenubar;
        HideCursor = GetBool(perGame, "display.ui.hide_cursor") ?? GetBool(global, "display.ui.hide_cursor") ?? HideCursor;
        HardFpu = GetBool(perGame, "sys.hard_fpu") ?? GetBool(global, "sys.hard_fpu") ?? HardFpu;
        BootRomPath = GetNonEmptyStr(perGame, "sys.files.bootrom_path") ?? GetNonEmptyStr(global, "sys.files.bootrom_path") ?? BootRomPath;
        BiosPath = GetNonEmptyStr(perGame, "sys.files.flashrom_path") ?? GetNonEmptyStr(global, "sys.files.flashrom_path") ?? BiosPath;
        HddPath = GetNonEmptyStr(perGame, "sys.files.hdd_path") ?? GetNonEmptyStr(global, "sys.files.hdd_path") ?? HddPath;
        UseDsp = GetBool(perGame, "audio.use_dsp") ?? GetBool(global, "audio.use_dsp") ?? UseDsp;
        Hrtf = GetBool(perGame, "audio.hrtf") ?? GetBool(global, "audio.hrtf") ?? Hrtf;
        VolumeLimit = GetStr(perGame, "audio.volume_limit") ?? GetStr(global, "audio.volume_limit") ?? VolumeLimit;
        CacheShaders = GetBool(perGame, "perf.cache_shaders") ?? GetBool(global, "perf.cache_shaders") ?? CacheShaders;
        MemLimit = GetStr(perGame, "sys.mem_limit") ?? GetStr(global, "sys.mem_limit") ?? MemLimit;
        Avpack = GetStr(perGame, "sys.avpack") ?? GetStr(global, "sys.avpack") ?? Avpack;
        SkipBootAnim = GetBool(perGame, "general.skip_boot_anim") ?? GetBool(global, "general.skip_boot_anim") ?? SkipBootAnim;
        ShowWelcome = GetBool(perGame, "general.show_welcome") ?? GetBool(global, "general.show_welcome") ?? ShowWelcome;
        NetworkEnable = GetBool(perGame, "net.enable") ?? GetBool(global, "net.enable") ?? NetworkEnable;
        AutoBind = GetBool(perGame, "input.auto_bind") ?? GetBool(global, "input.auto_bind") ?? AutoBind;
        AllowVibration = GetBool(perGame, "input.allow_vibration") ?? GetBool(global, "input.allow_vibration") ?? AllowVibration;

        StatusMessage = "";
    }

    private static string? GetStr(Dictionary<string, object>? config, string key)
        => config != null && config.TryGetValue(key, out object? val) && val != null ? val.ToString() : null;

    private static string? GetNonEmptyStr(Dictionary<string, object>? config, string key)
        => GetStr(config, key) is { Length: > 0 } value ? value : null;

    private static bool? GetBool(Dictionary<string, object>? config, string key)
        => config != null && config.TryGetValue(key, out object? val) && val is bool b ? b : (bool?)null;

    private Dictionary<string, object> BuildSettings()
    {
        return new Dictionary<string, object>
        {
            ["display.window.startup_size"] = Resolution,
            ["display.quality.surface_scale"] = int.Parse(SurfaceScale),
            ["display.window.fullscreen_on_startup"] = Fullscreen,
            ["display.window.vsync"] = Vsync,
            ["display.renderer"] = Renderer,
            ["display.filtering"] = Filtering,
            ["display.ui.fit"] = Fit,
            ["display.ui.aspect_ratio"] = AspectRatio,
            ["display.ui.auto_scale"] = AutoScale,
            ["display.ui.show_menubar"] = ShowMenubar,
            ["display.ui.hide_cursor"] = HideCursor,
            ["sys.hard_fpu"] = HardFpu,
            ["sys.files.bootrom_path"] = BootRomPath,
            ["sys.files.flashrom_path"] = BiosPath,
            ["sys.files.hdd_path"] = HddPath,
            ["audio.use_dsp"] = UseDsp,
            ["audio.hrtf"] = Hrtf,
            ["audio.volume_limit"] = VolumeLimit,
            ["perf.cache_shaders"] = CacheShaders,
            ["sys.mem_limit"] = MemLimit,
            ["sys.avpack"] = Avpack,
            ["general.skip_boot_anim"] = SkipBootAnim,
            ["general.show_welcome"] = ShowWelcome,
            ["net.enable"] = NetworkEnable,
            ["input.auto_bind"] = AutoBind,
            ["input.allow_vibration"] = AllowVibration
        };
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        await _backend.WritePerGameConfigAsync(_game, BuildSettings());
        StatusMessage = "Per-game settings saved!";
        await App.Services.GetRequiredService<NavigationService>().NavigateToTag("XemuLibrary");
    }

    [RelayCommand]
    private async Task SaveAndLaunchAsync()
    {
        await _backend.WritePerGameConfigAsync(_game, BuildSettings());
        await _backend.LaunchGameAsync(_game);
        await App.Services.GetRequiredService<NavigationService>().NavigateToTag("XemuLibrary");
    }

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