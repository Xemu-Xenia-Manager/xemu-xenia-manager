using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.Xemu;

namespace XeniaManager.ViewModels.Pages;

public partial class XemuSettingsPageViewModel : ObservableObject
{
    private readonly XemuBackend _backend;

    // Display
    [ObservableProperty] private string _resolution = "1280x960";
    [ObservableProperty] private bool _fullscreen;
    [ObservableProperty] private bool _vsync = true;
    [ObservableProperty] private string _renderer = "OPENGL";
    [ObservableProperty] private string _filtering = "linear";
    [ObservableProperty] private string _fit = "scale";
    [ObservableProperty] private string _aspectRatio = "auto";
    [ObservableProperty] private bool _autoScale = true;
    [ObservableProperty] private bool _showMenubar = true;
    [ObservableProperty] private bool _hideCursor = true;
    [ObservableProperty] private string _surfaceScale = "1";

    // System Files
    [ObservableProperty] private string _bootRomPath = "";
    [ObservableProperty] private string _biosPath = "";
    [ObservableProperty] private string _hddPath = "";
    [ObservableProperty] private string _coversDir = "";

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
    [ObservableProperty] private bool _checkUpdates = true;
    [ObservableProperty] private string _screenshotDir = "";

    // Network
    [ObservableProperty] private bool _networkEnable;

    // Input
    [ObservableProperty] private bool _autoBind = true;
    [ObservableProperty] private bool _allowVibration = true;

    // Status
    [ObservableProperty] private string _statusMessage = "";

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

    public XemuSettingsPageViewModel()
    {
        _backend = App.Services.GetRequiredService<XemuBackend>();
        _ = LoadSettingsAsync();
    }

    private async Task LoadSettingsAsync()
    {
        Dictionary<string, object>? config = await _backend.ReadGlobalConfigAsync();
        if (config == null)
        {
            return;
        }

        Resolution = GetStr(config, "display.window.startup_size") ?? Resolution;
        Fullscreen = GetBool(config, "display.window.fullscreen_on_startup") ?? Fullscreen;
        Vsync = GetBool(config, "display.window.vsync") ?? Vsync;
        Renderer = GetStr(config, "display.renderer") ?? Renderer;
        Filtering = GetStr(config, "display.filtering") ?? Filtering;
        Fit = GetStr(config, "display.ui.fit") ?? Fit;
        AspectRatio = GetStr(config, "display.ui.aspect_ratio") ?? AspectRatio;
        AutoScale = GetBool(config, "display.ui.auto_scale") ?? AutoScale;
        ShowMenubar = GetBool(config, "display.ui.show_menubar") ?? ShowMenubar;
        HideCursor = GetBool(config, "display.ui.hide_cursor") ?? HideCursor;
        SurfaceScale = GetStr(config, "display.quality.surface_scale") ?? SurfaceScale;
        BootRomPath = GetStr(config, "sys.files.bootrom_path") ?? BootRomPath;
        BiosPath = GetStr(config, "sys.files.flashrom_path") ?? BiosPath;
        HddPath = GetStr(config, "sys.files.hdd_path") ?? HddPath;
        CoversDir = GetStr(config, "general.covers_dir") ?? CoversDir;
        UseDsp = GetBool(config, "audio.use_dsp") ?? UseDsp;
        Hrtf = GetBool(config, "audio.hrtf") ?? Hrtf;
        VolumeLimit = GetStr(config, "audio.volume_limit") ?? VolumeLimit;
        CacheShaders = GetBool(config, "perf.cache_shaders") ?? CacheShaders;
        MemLimit = GetStr(config, "sys.mem_limit") ?? MemLimit;
        Avpack = GetStr(config, "sys.avpack") ?? Avpack;
        SkipBootAnim = GetBool(config, "general.skip_boot_anim") ?? SkipBootAnim;
        ShowWelcome = GetBool(config, "general.show_welcome") ?? ShowWelcome;
        CheckUpdates = GetBool(config, "general.updates.check") ?? CheckUpdates;
        ScreenshotDir = GetStr(config, "general.screenshot_dir") ?? ScreenshotDir;
        NetworkEnable = GetBool(config, "net.enable") ?? NetworkEnable;
        AutoBind = GetBool(config, "input.auto_bind") ?? AutoBind;
        AllowVibration = GetBool(config, "input.allow_vibration") ?? AllowVibration;

        StatusMessage = "";
    }

    private static string? GetStr(Dictionary<string, object> config, string key)
        => config.TryGetValue(key, out object? val) && val != null ? val.ToString() : null;

    private static bool? GetBool(Dictionary<string, object> config, string key)
        => config.TryGetValue(key, out object? val) && val is bool b ? b : (bool?)null;

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        Dictionary<string, object> settings = new Dictionary<string, object>
        {
            ["display.window.startup_size"] = Resolution,
            ["display.window.fullscreen_on_startup"] = Fullscreen,
            ["display.window.vsync"] = Vsync,
            ["display.renderer"] = Renderer,
            ["display.filtering"] = Filtering,
            ["display.ui.fit"] = Fit,
            ["display.ui.aspect_ratio"] = AspectRatio,
            ["display.ui.auto_scale"] = AutoScale,
            ["display.ui.show_menubar"] = ShowMenubar,
            ["display.ui.hide_cursor"] = HideCursor,
            ["display.quality.surface_scale"] = int.Parse(SurfaceScale),
            ["sys.files.bootrom_path"] = BootRomPath,
            ["sys.files.flashrom_path"] = BiosPath,
            ["sys.files.hdd_path"] = HddPath,
            ["general.covers_dir"] = CoversDir,
            ["audio.use_dsp"] = UseDsp,
            ["audio.hrtf"] = Hrtf,
            ["audio.volume_limit"] = float.Parse(VolumeLimit, System.Globalization.CultureInfo.InvariantCulture),
            ["perf.cache_shaders"] = CacheShaders,
            ["sys.mem_limit"] = int.Parse(MemLimit),
            ["sys.avpack"] = Avpack,
            ["general.skip_boot_anim"] = SkipBootAnim,
            ["general.show_welcome"] = ShowWelcome,
            ["general.updates.check"] = CheckUpdates,
            ["general.screenshot_dir"] = ScreenshotDir,
            ["net.enable"] = NetworkEnable,
            ["input.auto_bind"] = AutoBind,
            ["input.allow_vibration"] = AllowVibration
        };

        await _backend.WriteGlobalConfigAsync(settings);
        StatusMessage = "Settings saved!";
    }
}