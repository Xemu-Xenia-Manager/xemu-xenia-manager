using System.Diagnostics;
using XeniaManager.Xemu;

namespace XeniaManager.Tests.Xemu;

[TestFixture]
public class XemuBackendConfigTests
{
    private string _installDirectory = string.Empty;
    private XemuBackend _backend = null!;

    [SetUp]
    public void SetUp()
    {
        string testRoot = Path.Combine(Path.GetTempPath(), $"xemu-config-tests-{Guid.NewGuid():N}");
        _installDirectory = Path.Combine(testRoot, "xemu");
        Directory.CreateDirectory(_installDirectory);
        _backend = new XemuBackend(_installDirectory, Array.Empty<string>());
    }

    [TearDown]
    public void TearDown()
    {
        string testRoot = Directory.GetParent(_installDirectory)!.FullName;
        if (Directory.Exists(testRoot))
        {
            Directory.Delete(testRoot, true);
        }
    }

    [Test]
    public async Task GlobalConfig_RoundTripsSettingsAsToml()
    {
        const string bootRomPath = @"C:\Games\bootrom.bin";
        const string coversDirectory = @"C:\Artwork";
        const string eepromPath = @"C:\Games\eeprom.bin";

        await _backend.WriteGlobalConfigAsync(new Dictionary<string, object>
        {
            ["sys.files.bootrom_path"] = bootRomPath,
            ["sys.mem_limit"] = "64",
            ["audio.volume_limit"] = 1.5f,
            ["display.window.vsync"] = true,
            ["display.window.fullscreen_exclusive"] = true,
            ["display.renderer"] = "NULL",
            ["display.filtering"] = "linear",
            ["display.setup_nvidia_profile"] = true,
            ["display.vulkan.force_physical_device"] = "test-gpu",
            ["display.ui.scale"] = 1.5d,
            ["audio.use_dsp_jit"] = true,
            ["audio.vp.num_workers"] = 4,
            ["net.backend"] = "udp",
            ["input.background_input_capture"] = true,
            ["sys.files.eeprom_path"] = eepromPath,
            ["perf.hard_fpu"] = false,
            ["general.covers_dir"] = coversDirectory
        });

        string toml = await File.ReadAllTextAsync(Path.Combine(_installDirectory, "xemu.toml"));
        Assert.That(toml, Does.Contain("[sys.files]"));
        Assert.That(toml, Does.Contain("bootrom_path ="));
        Assert.That(toml, Does.Contain($"bootrom_path = '{bootRomPath}'"));
        Assert.That(toml, Does.Contain($"eeprom_path = '{eepromPath}'"));
        Assert.That(toml, Does.Contain("dvd_path = ''"));
        Assert.That(toml, Does.Not.Contain("filtering ="));
        Assert.That(toml, Does.Not.Contain("setup_nvidia_profile"));
        Assert.That(toml, Does.Contain("[display.window]"));

        Dictionary<string, object>? settings = await _backend.ReadGlobalConfigAsync();
        Assert.That(settings, Is.Not.Null);
        Assert.That(settings!["sys.files.bootrom_path"], Is.EqualTo(bootRomPath));
        Assert.That(settings["sys.mem_limit"], Is.EqualTo("64"));
        Assert.That(Convert.ToDouble(settings["audio.volume_limit"]), Is.EqualTo(1.5));
        Assert.That(settings["display.window.vsync"], Is.EqualTo(true));
        Assert.That(settings["display.window.fullscreen_exclusive"], Is.EqualTo(true));
        Assert.That(settings["display.renderer"], Is.EqualTo("NULL"));
        Assert.That(settings.ContainsKey("display.filtering"), Is.False);
        Assert.That(settings.ContainsKey("display.setup_nvidia_profile"), Is.False);
        Assert.That(settings["display.vulkan.force_physical_device"], Is.EqualTo("test-gpu"));
        Assert.That(Convert.ToDouble(settings["display.ui.scale"]), Is.EqualTo(1.5));
        Assert.That(settings["audio.use_dsp_jit"], Is.EqualTo(true));
        Assert.That(settings["audio.vp.num_workers"], Is.EqualTo(4L));
        Assert.That(settings["net.backend"], Is.EqualTo("udp"));
        Assert.That(settings["input.background_input_capture"], Is.EqualTo(true));
        Assert.That(settings["sys.files.eeprom_path"], Is.EqualTo(eepromPath));
        Assert.That(settings["sys.files.flashrom_path"], Is.EqualTo(string.Empty));
        Assert.That(settings["sys.files.hdd_path"], Is.EqualTo(string.Empty));
        Assert.That(settings["sys.files.dvd_path"], Is.EqualTo(string.Empty));
        Assert.That(settings["perf.hard_fpu"], Is.EqualTo(false));
        Assert.That(settings["general.covers_dir"], Is.EqualTo(coversDirectory));
    }

    [Test]
    public async Task GlobalAndPerGameConfig_PersistAcrossBackendInstances()
    {
        GameEntry game = new GameEntry
        {
            Id = "restart-game",
            FilePath = "restart-game.iso"
        };
        await _backend.WriteGlobalConfigAsync(new Dictionary<string, object>
        {
            ["display.window.vsync"] = true,
            ["sys.files.bootrom_path"] = @"C:\Xbox\bootrom.bin"
        });
        await _backend.WritePerGameConfigAsync(game, new Dictionary<string, object>
        {
            ["display.window.vsync"] = false
        });

        XemuBackend restartedBackend = new XemuBackend(_installDirectory, Array.Empty<string>());
        Dictionary<string, object>? global = await restartedBackend.ReadGlobalConfigAsync();
        Dictionary<string, object> perGame = await restartedBackend.ReadPerGameConfigAsync(game);

        Assert.That(global, Is.Not.Null);
        Assert.That(global!["display.window.vsync"], Is.EqualTo(true));
        Assert.That(global["sys.files.bootrom_path"], Is.EqualTo(@"C:\Xbox\bootrom.bin"));
        Assert.That(perGame["display.window.vsync"], Is.EqualTo(false));

        ProcessStartInfo startInfo = await restartedBackend.BuildLaunchStartInfoAsync(game);
        string runtimeConfig = await File.ReadAllTextAsync(startInfo.ArgumentList[1]);
        Assert.That(runtimeConfig, Does.Contain(@"bootrom_path = 'C:\Xbox\bootrom.bin'"));
        Assert.That(runtimeConfig, Does.Contain("vsync = false"));
    }

    [Test]
    public void GetDefaultConfig_UsesGameLaunchFriendlyWelcomeAndClearedSystemFilePaths()
    {
        Dictionary<string, object> defaults = _backend.GetDefaultConfig();

        Assert.That(defaults["general.show_welcome"], Is.EqualTo(false));
        Assert.That(defaults["sys.files.bootrom_path"], Is.EqualTo(string.Empty));
        Assert.That(defaults["sys.files.flashrom_path"], Is.EqualTo(string.Empty));
        Assert.That(defaults["sys.files.hdd_path"], Is.EqualTo(string.Empty));
        Assert.That(defaults["sys.files.dvd_path"], Is.EqualTo(string.Empty));
        Assert.That(defaults["sys.files.eeprom_path"],
            Is.EqualTo(Path.Combine(_installDirectory, "eeprom.bin")));
    }

    [Test]
    public void GetGlobalDefaultsPreservingNonFirmwarePaths_ClearsFirmwareAndRetainsOtherPaths()
    {
        Dictionary<string, object> currentSettings = new Dictionary<string, object>
        {
            ["sys.files.bootrom_path"] = @"C:\Xbox\bootrom.bin",
            ["sys.files.flashrom_path"] = @"C:\Xbox\bios.bin",
            ["sys.files.hdd_path"] = @"C:\Xbox\hdd.qcow",
            ["sys.files.eeprom_path"] = @"C:\Xbox\eeprom.bin",
            ["sys.files.dvd_path"] = @"C:\Games\disc.iso",
            ["general.covers_dir"] = @"C:\Artwork\Covers",
            ["general.screenshot_dir"] = @"C:\Artwork\Screenshots",
            ["general.games_dir"] = @"C:\Games",
            ["input.gamecontrollerdb_path"] = @"C:\Controllers\gamecontrollerdb.txt"
        };

        Dictionary<string, object> defaults = XemuBackend.WithPreservedNonFirmwarePaths(
            _backend.GetDefaultConfig(),
            currentSettings);

        Assert.That(defaults["sys.files.bootrom_path"], Is.EqualTo(string.Empty));
        Assert.That(defaults["sys.files.flashrom_path"], Is.EqualTo(string.Empty));
        Assert.That(defaults["sys.files.hdd_path"], Is.EqualTo(string.Empty));
        Assert.That(defaults["sys.files.eeprom_path"], Is.EqualTo(currentSettings["sys.files.eeprom_path"]));
        Assert.That(defaults["sys.files.dvd_path"], Is.EqualTo(currentSettings["sys.files.dvd_path"]));
        Assert.That(defaults["general.covers_dir"], Is.EqualTo(currentSettings["general.covers_dir"]));
        Assert.That(defaults["general.screenshot_dir"], Is.EqualTo(currentSettings["general.screenshot_dir"]));
        Assert.That(defaults["general.games_dir"], Is.EqualTo(currentSettings["general.games_dir"]));
        Assert.That(defaults["input.gamecontrollerdb_path"], Is.EqualTo(currentSettings["input.gamecontrollerdb_path"]));
    }

    [Test]
    public async Task GlobalConfig_UsesEscapedStringWhenSystemPathContainsApostrophe()
    {
        const string bootRomPath = "C:\\Xbox's\\bootrom.bin";
        await _backend.WriteGlobalConfigAsync(new Dictionary<string, object>
        {
            ["sys.files.bootrom_path"] = bootRomPath
        });

        string toml = await File.ReadAllTextAsync(Path.Combine(_installDirectory, "xemu.toml"));
        Assert.That(toml, Does.Contain("bootrom_path = \"C:\\\\Xbox's\\\\bootrom.bin\""));

        Dictionary<string, object>? settings = await _backend.ReadGlobalConfigAsync();
        Assert.That(settings!["sys.files.bootrom_path"], Is.EqualTo(bootRomPath));
    }

    [Test]
    public void EnsureEepromFile_ReplacesZeroedInstallFileWithExistingRoamingEeprom()
    {
        string installDirectory = Path.Combine(_installDirectory, "eeprom-repair");
        Directory.CreateDirectory(installDirectory);
        string destinationPath = Path.Combine(installDirectory, "eeprom.bin");
        string roamingEepromPath = Path.Combine(_installDirectory, "roaming-eeprom.bin");
        string bundledEepromPath = Path.Combine(_installDirectory, "bundled-eeprom.bin");
        byte[] corruptEeprom = new byte[256];
        byte[] validRoamingEeprom = Enumerable.Range(1, 256).Select(value => (byte)value).ToArray();
        File.WriteAllBytes(destinationPath, corruptEeprom);
        File.WriteAllBytes(roamingEepromPath, validRoamingEeprom);
        File.WriteAllBytes(bundledEepromPath, new byte[256]);

        XemuBackend.EnsureEepromFile(installDirectory, roamingEepromPath, bundledEepromPath);

        Assert.That(File.ReadAllBytes(destinationPath), Is.EqualTo(validRoamingEeprom));
    }

    [Test]
    public void EnsureEepromFile_UsesBundledSeedWhenRoamingEepromIsUnavailable()
    {
        string installDirectory = Path.Combine(_installDirectory, "eeprom-seed");
        string roamingEepromPath = Path.Combine(_installDirectory, "missing-roaming-eeprom.bin");
        string bundledEepromPath = Path.Combine(_installDirectory, "bundled-eeprom.bin");
        byte[] bundledEeprom = Enumerable.Range(1, 256).Select(value => (byte)(255 - value)).ToArray();
        File.WriteAllBytes(bundledEepromPath, bundledEeprom);

        XemuBackend.EnsureEepromFile(installDirectory, roamingEepromPath, bundledEepromPath);

        Assert.That(
            File.ReadAllBytes(Path.Combine(installDirectory, "eeprom.bin")),
            Is.EqualTo(bundledEeprom));
    }

    [Test]
    public void EnsureEepromFile_ReportsMissingOrInvalidSeedsInsteadOfWritingZeros()
    {
        string installDirectory = Path.Combine(_installDirectory, "eeprom-no-seed");
        string roamingEepromPath = Path.Combine(_installDirectory, "missing-roaming-eeprom.bin");
        string bundledEepromPath = Path.Combine(_installDirectory, "invalid-bundled-eeprom.bin");
        File.WriteAllBytes(bundledEepromPath, new byte[256]);

        Assert.Throws<InvalidDataException>(() =>
            XemuBackend.EnsureEepromFile(installDirectory, roamingEepromPath, bundledEepromPath));
        Assert.That(File.Exists(Path.Combine(installDirectory, "eeprom.bin")), Is.False);
    }

    [Test]
    public async Task GlobalConfig_DefaultsMissingOrEmptyEepromPathToInstallDirectory()
    {
        Directory.CreateDirectory(_installDirectory);
        await File.WriteAllTextAsync(Path.Combine(_installDirectory, "xemu.toml"), """
                                                                                   [sys.files]
                                                                                   eeprom_path = ''
                                                                                   """);

        Dictionary<string, object>? settings = await _backend.ReadGlobalConfigAsync();

        Assert.That(settings, Is.Not.Null);
        Assert.That(settings!["sys.files.eeprom_path"],
            Is.EqualTo(Path.Combine(_installDirectory, "eeprom.bin")));
    }

    [Test]
    public void ConfigSchema_UsesXemuRendererAndInstallEepromDefaults()
    {
        ConfigSchema schema = _backend.GetConfigSchema();
        ConfigField renderer = schema.Sections
            .Single(section => section.Key == "display")
            .Fields.Single(field => field.Key == "renderer");
        ConfigField eeprom = schema.Sections
            .Single(section => section.Key == "sys.files")
            .Fields.Single(field => field.Key == "eeprom_path");

        Assert.That(renderer.EnumValues, Is.EqualTo(new[]
        {
            "OPENGL", "VULKAN", "NULL"
        }));
        Assert.That(renderer.Default, Is.EqualTo("OPENGL"));
        Assert.That(eeprom.Default, Is.EqualTo(Path.Combine(_installDirectory, "eeprom.bin")));
    }

    [Test]
    public async Task GlobalConfig_PreservesExistingProfileAndDoesNotReplaceItsPathsWithEmptyValues()
    {
        string profilePath = Path.Combine(Directory.GetParent(_installDirectory)!.FullName, "xemu.toml");
        string profileEepromPath = Path.Combine(Directory.GetParent(_installDirectory)!.FullName, "profile-eeprom.bin");
        string profileBootromPath = Path.Combine(Directory.GetParent(_installDirectory)!.FullName, "profile-bootrom.bin");
        string profileToml = $$"""
                               [general]
                               games_dir = 'D:\Test Games'

                               [input]
                               gamepad_mappings = [{ gamepad_id = 'test-controller' }]

                               [input.bindings]
                               port1 = 'test-controller'

                               [display]
                               renderer = 'VULKAN'

                               [display.vulkan]
                               preferred_physical_device = 'test-gpu'

                               [display.window]
                               startup_size = '3840x2160'
                               vsync = false

                               [sys.files]
                               bootrom_path = '{{profileBootromPath}}'
                               eeprom_path = '{{profileEepromPath}}'
                               """;
        await File.WriteAllTextAsync(profilePath, profileToml);

        XemuBackend backendWithProfile = new XemuBackend(_installDirectory, new[]
        {
            profilePath
        });
        await backendWithProfile.WriteGlobalConfigAsync(new Dictionary<string, object>
        {
            ["display.window.startup_size"] = "1280x720",
            ["sys.files.bootrom_path"] = string.Empty
        });

        Dictionary<string, object>? settings = await backendWithProfile.ReadGlobalConfigAsync();
        Assert.That(settings, Is.Not.Null);
        Assert.That(settings!["general.games_dir"], Is.EqualTo(@"D:\Test Games"));
        Assert.That(settings["input.gamepad_mappings"], Is.Not.Null);
        Assert.That(await File.ReadAllTextAsync(Path.Combine(_installDirectory, "xemu.toml")),
            Does.Contain("test-controller"));
        Assert.That(settings["input.bindings.port1"], Is.EqualTo("test-controller"));
        Assert.That(settings["display.renderer"], Is.EqualTo("VULKAN"));
        Assert.That(settings["display.vulkan.preferred_physical_device"], Is.EqualTo("test-gpu"));
        Assert.That(settings["display.window.startup_size"], Is.EqualTo("1280x720"));
        Assert.That(settings["display.window.vsync"], Is.EqualTo(false));
        Assert.That(settings["sys.files.bootrom_path"], Is.EqualTo(profileBootromPath));
        Assert.That(settings["sys.files.eeprom_path"], Is.EqualTo(profileEepromPath));
        Assert.That(settings["sys.files.flashrom_path"], Is.EqualTo(string.Empty));
        Assert.That(settings["sys.files.hdd_path"], Is.EqualTo(string.Empty));
        Assert.That(settings["sys.files.dvd_path"], Is.EqualTo(string.Empty));
        Assert.That(await File.ReadAllTextAsync(profilePath), Is.EqualTo(profileToml));
    }

    [Test]
    public async Task GlobalAndPerGameConfig_PreserveArrayTablesAndUneditedSystemPaths()
    {
        string profilePath = Path.Combine(Directory.GetParent(_installDirectory)!.FullName, "xemu.toml");
        string eepromPath = Path.Combine(Directory.GetParent(_installDirectory)!.FullName, "profile-eeprom.bin");
        await File.WriteAllTextAsync(profilePath, $$"""
                                                    [general]
                                                    show_welcome = false

                                                    [[input.gamepad_mappings]]
                                                    gamepad_id = 'synthetic-controller'

                                                    [input.bindings]
                                                    port1_driver = 'usb-xbox-gamepad'

                                                    [display]
                                                    renderer = 'VULKAN'

                                                    [display.vulkan]
                                                    preferred_physical_device = 'synthetic-gpu'

                                                    [sys.files]
                                                    eeprom_path = '{{eepromPath}}'
                                                    """);

        XemuBackend backendWithProfile = new XemuBackend(_installDirectory, new[]
        {
            profilePath
        });
        await backendWithProfile.WriteGlobalConfigAsync(new Dictionary<string, object>
        {
            ["display.window.startup_size"] = "1920x1080",
            ["perf.hard_fpu"] = true
        });

        Dictionary<string, object>? global = await backendWithProfile.ReadGlobalConfigAsync();
        Assert.That(global, Is.Not.Null);
        Assert.That(global!["input.gamepad_mappings"], Is.Not.Null);
        Assert.That(global["input.bindings.port1_driver"], Is.EqualTo("usb-xbox-gamepad"));
        Assert.That(global["display.vulkan.preferred_physical_device"], Is.EqualTo("synthetic-gpu"));
        Assert.That(global["sys.files.eeprom_path"], Is.EqualTo(eepromPath));
        Assert.That(global["perf.hard_fpu"], Is.EqualTo(true));

        GameEntry game = new GameEntry
        {
            Id = "game",
            FilePath = "game.iso"
        };
        await backendWithProfile.WritePerGameConfigAsync(game, new Dictionary<string, object>
        {
            ["net.enable"] = false,
            ["perf.hard_fpu"] = false,
            ["display.window.fullscreen_exclusive"] = true
        });

        Dictionary<string, object> perGame = await backendWithProfile.ReadPerGameConfigAsync(game);
        Assert.That(perGame.ContainsKey("input.gamepad_mappings"), Is.False);
        Assert.That(perGame.ContainsKey("display.vulkan.preferred_physical_device"), Is.False);
        Assert.That(perGame.ContainsKey("sys.files.eeprom_path"), Is.False);
        Assert.That(perGame.ContainsKey("net.enable"), Is.False);
        Assert.That(perGame["perf.hard_fpu"], Is.EqualTo(false));
        Assert.That(perGame["display.window.fullscreen_exclusive"], Is.EqualTo(true));
    }

    [Test]
    public async Task WritePerGameConfig_PersistsOnlySettingsThatDifferFromGlobal()
    {
        GameEntry game = new GameEntry
        {
            Id = "game",
            FilePath = "game.iso"
        };
        await _backend.WriteGlobalConfigAsync(new Dictionary<string, object>
        {
            ["sys.files.bootrom_path"] = @"C:\Xbox\bootrom.bin",
            ["sys.files.flashrom_path"] = @"C:\Xbox\bios.bin",
            ["sys.files.hdd_path"] = @"C:\Xbox\hdd.qcow2"
        });

        await _backend.WritePerGameConfigAsync(game, new Dictionary<string, object>
        {
            ["display.window.vsync"] = false
        });

        Dictionary<string, object> settings = await _backend.ReadPerGameConfigAsync(game);
        Assert.That(settings.ContainsKey("sys.files.bootrom_path"), Is.False);
        Assert.That(settings.ContainsKey("sys.files.flashrom_path"), Is.False);
        Assert.That(settings.ContainsKey("sys.files.hdd_path"), Is.False);
        Assert.That(settings.ContainsKey("sys.files.eeprom_path"), Is.False);
        Assert.That(settings.ContainsKey("sys.files.dvd_path"), Is.False);
        Assert.That(settings["display.window.vsync"], Is.EqualTo(false));

        ProcessStartInfo startInfo = await _backend.BuildLaunchStartInfoAsync(game);
        string runtimeConfig = await File.ReadAllTextAsync(startInfo.ArgumentList[1]);
        Assert.That(runtimeConfig, Does.Contain(@"bootrom_path = 'C:\Xbox\bootrom.bin'"));
        Assert.That(runtimeConfig, Does.Contain(@"flashrom_path = 'C:\Xbox\bios.bin'"));
        Assert.That(runtimeConfig, Does.Contain(@"hdd_path = 'C:\Xbox\hdd.qcow2'"));
        Assert.That(runtimeConfig, Does.Contain("vsync = false"));
    }

    [Test]
    public async Task ResetPerGameConfig_RemovesOverridesSoCurrentGlobalSettingsApply()
    {
        GameEntry game = new GameEntry
        {
            Id = "reset-game",
            FilePath = "reset-game.iso"
        };
        await _backend.WriteGlobalConfigAsync(new Dictionary<string, object>
        {
            ["display.window.vsync"] = true
        });
        await _backend.WritePerGameConfigAsync(game, new Dictionary<string, object>
        {
            ["display.window.vsync"] = false
        });

        await _backend.WriteGlobalConfigAsync(new Dictionary<string, object>
        {
            ["display.window.vsync"] = false
        });
        await _backend.ResetPerGameConfigAsync(game);

        Assert.That(await _backend.ReadPerGameConfigAsync(game), Is.Empty);
        ProcessStartInfo startInfo = await _backend.BuildLaunchStartInfoAsync(game);
        string runtimeConfig = await File.ReadAllTextAsync(startInfo.ArgumentList[1]);
        Assert.That(runtimeConfig, Does.Contain("vsync = false"));
    }

    [Test]
    public async Task DefaultConfig_CanBePersistedDirectlyForGlobalAndPerGameResets()
    {
        GameEntry game = new GameEntry
        {
            Id = "defaults-game",
            FilePath = "defaults-game.iso"
        };
        Dictionary<string, object> defaults = _backend.GetDefaultConfig();

        await _backend.WriteGlobalConfigAsync(new Dictionary<string, object>
        {
            ["display.window.vsync"] = false,
            ["audio.volume_limit"] = 2.0
        });
        await _backend.WriteGlobalConfigAsync(defaults);
        Dictionary<string, object>? global = await _backend.ReadGlobalConfigAsync();
        Assert.That(global!["display.window.vsync"], Is.EqualTo(true));
        Assert.That(Convert.ToDouble(global["audio.volume_limit"]), Is.EqualTo(1.0));

        await _backend.WriteGlobalConfigAsync(new Dictionary<string, object>
        {
            ["display.window.vsync"] = false,
            ["audio.volume_limit"] = 2.0
        });
        await _backend.WritePerGameConfigAsync(game, defaults);
        Dictionary<string, object> perGame = await _backend.ReadPerGameConfigAsync(game);
        Assert.That(perGame["display.window.vsync"], Is.EqualTo(true));
        Assert.That(Convert.ToDouble(perGame["audio.volume_limit"]), Is.EqualTo(1.0));
    }

    [Test]
    public async Task BuildLaunchStartInfo_UsesDisposableGlobalOrPerGameConfigSnapshots()
    {
        GameEntry game = new GameEntry
        {
            Id = "game",
            FilePath = @"C:\Games\game disc.iso"
        };

        await _backend.WriteGlobalConfigAsync(new Dictionary<string, object>
        {
            ["display.window.vsync"] = true
        });

        ProcessStartInfo globalStartInfo = await _backend.BuildLaunchStartInfoAsync(game);
        Assert.That(globalStartInfo.UseShellExecute, Is.True);
        string globalRuntimePath = globalStartInfo.ArgumentList[1];
        Assert.That(globalStartInfo.ArgumentList, Is.EqualTo(new[]
        {
            "-config_path", globalRuntimePath, "-dvd_path", game.FilePath
        }));
        Assert.That(globalRuntimePath, Does.Contain(Path.Combine(_installDirectory, "runtime-configs")));
        Assert.That(File.Exists(globalRuntimePath), Is.True);

        await _backend.WritePerGameConfigAsync(game, new Dictionary<string, object>
        {
            ["display.window.vsync"] = false
        });
        string perGamePath = Directory.GetFiles(
            Path.Combine(_installDirectory, "per-game"), "game-*.toml").Single();
        string originalPerGameToml = await File.ReadAllTextAsync(perGamePath);

        ProcessStartInfo perGameStartInfo = await _backend.BuildLaunchStartInfoAsync(game);
        string perGameRuntimePath = perGameStartInfo.ArgumentList[1];
        Assert.That(perGameStartInfo.ArgumentList, Is.EqualTo(new[]
        {
            "-config_path", perGameRuntimePath, "-dvd_path", game.FilePath
        }));
        Assert.That(perGameRuntimePath, Does.Contain(Path.Combine(_installDirectory, "runtime-configs")));
        Assert.That(await File.ReadAllTextAsync(perGamePath), Is.EqualTo(originalPerGameToml));
    }

    [Test]
    public async Task BuildLaunchStartInfo_WritesRequiredSystemFileEntriesWhenNoConfigExists()
    {
        GameEntry game = new GameEntry
        {
            Id = "game",
            FilePath = "game.iso"
        };
        string perGameDirectory = Path.Combine(_installDirectory, "per-game");
        Directory.CreateDirectory(perGameDirectory);
        await File.WriteAllTextAsync(Path.Combine(perGameDirectory, "game.toml"), string.Empty);
        string globalConfigPath = Path.Combine(_installDirectory, "xemu.toml");

        ProcessStartInfo startInfo = await _backend.BuildLaunchStartInfoAsync(game);
        string runtimeConfigPath = startInfo.ArgumentList[1];

        Assert.That(startInfo.ArgumentList, Is.EqualTo(new[]
        {
            "-config_path", runtimeConfigPath, "-dvd_path", game.FilePath
        }));
        Assert.That(File.Exists(globalConfigPath), Is.False);
        string runtimeToml = await File.ReadAllTextAsync(runtimeConfigPath);
        Assert.That(runtimeToml, Does.Contain("[sys.files]"));
        Assert.That(runtimeToml, Does.Contain("eeprom_path ="));
        Dictionary<string, object>? settings = await _backend.ReadGlobalConfigAsync();
        Assert.That(settings, Is.Not.Null);
        Assert.That(settings!["sys.files.bootrom_path"], Is.EqualTo(string.Empty));
        Assert.That(settings["sys.files.flashrom_path"], Is.EqualTo(string.Empty));
        Assert.That(settings["sys.files.eeprom_path"], Is.EqualTo(Path.Combine(_installDirectory, "eeprom.bin")));
        Assert.That(settings["sys.files.hdd_path"], Is.EqualTo(string.Empty));
        Assert.That(settings["sys.files.dvd_path"], Is.EqualTo(string.Empty));
    }

    [Test]
    public async Task BuildLaunchStartInfo_MergesGlobalProfileIntoExistingPerGameConfig()
    {
        string profilePath = Path.Combine(Directory.GetParent(_installDirectory)!.FullName, "xemu.toml");
        string profileEepromPath = Path.Combine(Directory.GetParent(_installDirectory)!.FullName, "profile-eeprom.bin");
        await File.WriteAllTextAsync(profilePath, $$"""
                                                    [general]
                                                    games_dir = 'D:\Test Games'

                                                    [display]
                                                    renderer = 'VULKAN'

                                                    [display.window]
                                                    vsync = true

                                                    [sys.files]
                                                    eeprom_path = '{{profileEepromPath}}'
                                                    """);

        XemuBackend backendWithProfile = new XemuBackend(_installDirectory, new[]
        {
            profilePath
        });
        GameEntry game = new GameEntry
        {
            Id = "game",
            FilePath = "game.iso"
        };
        string perGameDirectory = Path.Combine(_installDirectory, "per-game");
        Directory.CreateDirectory(perGameDirectory);
        string legacyPerGamePath = Path.Combine(perGameDirectory, "game.toml");
        await File.WriteAllTextAsync(legacyPerGamePath, """
                                                        [display.window]
                                                        vsync = false
                                                        """);

        ProcessStartInfo startInfo = await backendWithProfile.BuildLaunchStartInfoAsync(game);
        string runtimeConfigPath = startInfo.ArgumentList[1];

        Assert.That(startInfo.ArgumentList, Is.EqualTo(new[]
        {
            "-config_path", runtimeConfigPath, "-dvd_path", game.FilePath
        }));
        string perGamePath = Directory.GetFiles(perGameDirectory, "game-*.toml").Single();
        string sparsePerGameToml = await File.ReadAllTextAsync(perGamePath);
        Assert.That(sparsePerGameToml, Does.Contain("vsync = false"));
        Assert.That(sparsePerGameToml, Does.Not.Contain("games_dir"));
        Assert.That(sparsePerGameToml, Does.Not.Contain("renderer"));
        Assert.That(File.Exists(legacyPerGamePath), Is.False);

        string runtimeToml = await File.ReadAllTextAsync(runtimeConfigPath);
        Assert.That(runtimeToml, Does.Contain("games_dir ="));
        Assert.That(runtimeToml, Does.Contain("renderer = \"VULKAN\""));
        Assert.That(runtimeToml, Does.Contain(profileEepromPath));
        Assert.That(runtimeToml, Does.Contain("eeprom_path ="));
        Assert.That(runtimeToml, Does.Contain("vsync = false"));

        await backendWithProfile.PersistExitedConfigAsync(runtimeConfigPath, perGamePath);
        Dictionary<string, object> settings = await backendWithProfile.ReadPerGameConfigAsync(game);
        Assert.That(settings.ContainsKey("general.games_dir"), Is.False);
        Assert.That(settings.ContainsKey("display.renderer"), Is.False);
        Assert.That(settings["display.window.vsync"], Is.EqualTo(false));
        Assert.That(settings.ContainsKey("sys.files.eeprom_path"), Is.False);
    }

    [Test]
    public async Task PersistExitedConfig_MergesSparseXemuWriteWithoutLosingDefaultsOrLaunchDvdPath()
    {
        string profilePath = Path.Combine(Directory.GetParent(_installDirectory)!.FullName, "xemu.toml");
        await File.WriteAllTextAsync(profilePath, """
                                                  [[input.gamepad_mappings]]
                                                  gamepad_id = 'synthetic-controller'

                                                  [input.bindings]
                                                  port1 = 'synthetic-controller'
                                                  """);
        XemuBackend backendWithProfile = new XemuBackend(_installDirectory, new[]
        {
            profilePath
        });
        await backendWithProfile.WriteGlobalConfigAsync(new Dictionary<string, object>
        {
            ["display.renderer"] = "NULL",
            ["sys.files.bootrom_path"] = @"C:\Xbox\bootrom.bin"
        });

        string runtimeConfigPath = Path.Combine(_installDirectory, "sparse-runtime.toml");
        await File.WriteAllTextAsync(runtimeConfigPath, """
                                                        [input]
                                                        gamepad_mappings = []

                                                        [general]
                                                        last_viewed_menu_index = 6

                                                        [sys.files]
                                                        bootrom_path = 'D:\Xbox\bootrom.bin'
                                                        dvd_path = 'D:\Xbox\Games\launched.iso'
                                                        """);

        await backendWithProfile.PersistExitedConfigAsync(
            runtimeConfigPath,
            Path.Combine(_installDirectory, "xemu.toml"));

        Dictionary<string, object>? settings = await backendWithProfile.ReadGlobalConfigAsync();
        Assert.That(settings, Is.Not.Null);
        Assert.That(settings!["general.last_viewed_menu_index"], Is.EqualTo(6L));
        Assert.That(settings["display.renderer"], Is.EqualTo("NULL"));
        Assert.That(settings["sys.files.bootrom_path"], Is.EqualTo(@"D:\Xbox\bootrom.bin"));
        Assert.That(settings["sys.files.dvd_path"], Is.EqualTo(string.Empty));
        Assert.That(settings["input.gamepad_mappings"], Is.Not.Null);
        Assert.That(settings["input.bindings.port1"], Is.EqualTo("synthetic-controller"));
        Assert.That(await File.ReadAllTextAsync(Path.Combine(_installDirectory, "xemu.toml")),
            Does.Contain("synthetic-controller"));
        Assert.That(settings.ContainsKey("input.peripherals.port4.peripheral_type_0"), Is.True);
        Assert.That(settings.ContainsKey("display.vulkan.validation_layers"), Is.True);
        Assert.That(settings.ContainsKey("audio.vp.num_workers"), Is.True);
        Assert.That(settings["sys.mem_limit"], Is.EqualTo("64"));
    }
}