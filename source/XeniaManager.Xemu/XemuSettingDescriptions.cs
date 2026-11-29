namespace XeniaManager.Xemu;

public static class XemuSettingDescriptions
{
    private static readonly IReadOnlyDictionary<string, string> Descriptions = new Dictionary<string, string>
    {
        ["display.window.startup_size"] = "Sets Xemu's startup window size.",
        ["display.quality.surface_scale"] = "Raises rendering resolution and GPU load as the scale increases.",
        ["display.window.fullscreen_on_startup"] = "Starts Xemu in fullscreen mode.",
        ["display.window.fullscreen_exclusive"] = "Uses exclusive fullscreen; turn it off if display switching or focus causes problems.",
        ["display.window.vsync"] = "Synchronizes frames with the display to reduce tearing; it may add latency.",
        ["display.renderer"] = "OPENGL is the default. VULKAN needs compatible graphics drivers; NULL does not render a normal picture.",
        ["display.filtering"] = "Linear smooths pixels; nearest keeps edges sharp and pixelated.",
        ["display.ui.fit"] = "Chooses whether the game image is centered, scaled, or stretched to fit.",
        ["display.ui.aspect_ratio"] = "Selects the displayed aspect ratio; Auto follows the game's output.",
        ["display.ui.auto_scale"] = "Automatically adjusts image scaling to fit the window.",
        ["display.ui.show_menubar"] = "Shows or hides Xemu's menu bar.",
        ["display.ui.show_notifications"] = "Shows or hides Xemu notifications.",
        ["display.ui.use_animations"] = "Enables or disables Xemu interface animations.",
        ["display.ui.scale"] = "Changes the size of Xemu's interface.",
        ["display.ui.hide_cursor"] = "Hides the mouse cursor while Xemu is running.",
        ["sys.files.bootrom_path"] = "Selects the Boot ROM file. A missing or incorrect path can prevent Xemu from starting.",
        ["sys.files.flashrom_path"] = "Selects the BIOS/flash ROM file. A missing or incorrect path can prevent Xemu from starting.",
        ["sys.files.eeprom_path"] = "Selects the EEPROM that stores console settings. Keep a backup before changing or moving it.",
        ["sys.files.hdd_path"] = "Selects the virtual hard disk. Use the intended image and back it up to protect its data.",
        ["sys.files.dvd_path"] = "Selects a DVD image; game launches from the manager provide this automatically.",
        ["general.covers_dir"] = "Optional folder where Xemu can look for cover artwork.",
        ["audio.use_dsp"] = "Enables Xemu's DSP audio processing.",
        ["audio.use_dsp_jit"] = "Uses just-in-time compilation for DSP processing; change only if troubleshooting audio compatibility.",
        ["audio.hrtf"] = "Enables headphone-oriented 3D audio processing.",
        ["audio.volume_limit"] = "Sets the audio volume multiplier. Higher values can make output unexpectedly loud or distorted.",
        ["audio.vp.num_workers"] = "Sets audio worker threads; 0 lets Xemu choose automatically.",
        ["perf.cache_shaders"] = "Caches compiled shaders to reduce later compilation; uses disk space.",
        ["perf.hard_fpu"] = "Changes floating-point accuracy behavior; keep the default unless troubleshooting a specific game.",
        ["sys.mem_limit"] = "Selects emulated memory size; changing it can affect game compatibility.",
        ["sys.avpack"] = "Selects the emulated Xbox video cable/AV pack; some games respond differently to each mode.",
        ["general.skip_boot_anim"] = "Skips the Xbox startup animation.",
        ["general.show_welcome"] = "Shows Xemu's welcome/menu screen. Leave this off for direct game launches from the manager.",
        ["general.updates.check"] = "Allows Xemu to check for its own updates.",
        ["general.screenshot_dir"] = "Selects where Xemu saves screenshots; blank uses Xemu's default location.",
        ["net.enable"] = "Enables emulated networking. Network modes require matching configuration on the other system.",
        ["net.backend"] = "NAT is the simplest option. UDP and PCAP need additional network setup; incorrect settings can prevent connectivity.",
        ["net.pcap.netif"] = "Selects the PCAP network interface; it is used only with the PCAP backend.",
        ["net.udp.bind_addr"] = "Sets the local UDP address and port; configure only when using the UDP backend.",
        ["net.udp.remote_addr"] = "Sets the remote UDP address and port; it must match the peer when using UDP.",
        ["input.auto_bind"] = "Automatically binds detected controllers to Xemu ports.",
        ["input.allow_vibration"] = "Allows controller vibration.",
        ["input.background_input_capture"] = "Captures input when Xemu is not focused; this can take input away from other apps.",
        ["input.gamecontrollerdb_path"] = "Optional controller mapping database file; an incompatible file can cause incorrect mappings."
    };

    public static string GetDescription(string key) => Descriptions[key];
}