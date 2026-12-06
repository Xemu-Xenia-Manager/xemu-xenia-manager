using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.Xemu;

namespace XeniaManager.ViewModels.Pages;

public partial class XemuPerGameSettingsPageViewModel : ObservableObject
{
    private readonly XemuBackend _backend;
    private readonly XemuMetadata _metadata;
    private readonly GameEntry _game;

    public GameEntry Game
    {
        get
        {
            return _game;
        }
    }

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
    [ObservableProperty] private string _eepromPath = Path.Combine(XemuBackend.InstallDir, "eeprom.bin");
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
        GameIdInput = game.TitleId ?? "";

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
        BootRomPath = GetStr(perGame, "sys.files.bootrom_path") ?? GetStr(global, "sys.files.bootrom_path") ?? BootRomPath;
        BiosPath = GetStr(perGame, "sys.files.flashrom_path") ?? GetStr(global, "sys.files.flashrom_path") ?? BiosPath;
        EepromPath = GetStr(perGame, "sys.files.eeprom_path") ?? GetStr(global, "sys.files.eeprom_path") ?? EepromPath;
        HddPath = GetStr(perGame, "sys.files.hdd_path") ?? GetStr(global, "sys.files.hdd_path") ?? HddPath;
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

    private static bool? GetBool(Dictionary<string, object>? config, string key)
        => config != null && config.TryGetValue(key, out object? val) && val is bool b ? b : (bool?)null;

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        Dictionary<string, object> settings = new Dictionary<string, object>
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
            ["sys.files.eeprom_path"] = EepromPath,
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

        await _backend.WritePerGameConfigAsync(_game, settings);
        StatusMessage = "Per-game settings saved!";
    }

    public void DoLookup()
    {
        string input = GameIdInput?.Trim() ?? "";
        if (string.IsNullOrEmpty(input))
        {
            return;
        }

        // Try as Title ID (8 hex chars)
        if (input.Length == 8 && IsHex(input))
        {
            _game.TitleId = input.ToLowerInvariant();
            StatusMessage = $"Title ID: {_game.TitleId}";
            return;
        }

        // Try as Tag (e.g. "TC/013" or "TC_013")
        if (input.Contains('/') || input.Contains('_'))
        {
            string? tagTitleId = _metadata.ResolveTitleIdFromTag(input);
            if (tagTitleId != null)
            {
                _game.TitleId = tagTitleId;
                StatusMessage = $"Tag '{input}' → Title ID: {tagTitleId}";
                return;
            }
        }

        // Try as Name
        (string? rating, string? titleId) = _metadata.GetCompatibility(input);
        if (titleId != null)
        {
            _game.TitleId = titleId;
            if (rating != null)
            {
                _game.CompatibilityStatus = rating;
            }

            StatusMessage = $"Found: Title ID {titleId}{(rating != null ? $", {rating}" : "")}";
            return;
        }

        StatusMessage = "Not found — try a Title ID, Tag, or exact game name";
    }

    private static bool IsHex(string s)
    {
        foreach (char c in s)
        {
            if (!Uri.IsHexDigit(c))
            {
                return false;
            }
        }

        return true;
    }
}