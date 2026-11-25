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

        await _backend.WriteGlobalConfigAsync(new Dictionary<string, object>
        {
            ["sys.files.bootrom_path"] = bootRomPath,
            ["sys.mem_limit"] = "64",
            ["audio.volume_limit"] = 1.5f,
            ["display.window.vsync"] = true,
            ["general.covers_dir"] = coversDirectory
        });

        string toml = await File.ReadAllTextAsync(Path.Combine(_installDirectory, "xemu.toml"));
        Assert.That(toml, Does.Contain("[sys.files]"));
        Assert.That(toml, Does.Contain("bootrom_path ="));
        Assert.That(toml, Does.Contain("[display.window]"));

        Dictionary<string, object>? settings = await _backend.ReadGlobalConfigAsync();
        Assert.That(settings, Is.Not.Null);
        Assert.That(settings!["sys.files.bootrom_path"], Is.EqualTo(bootRomPath));
        Assert.That(settings["sys.mem_limit"], Is.EqualTo("64"));
        Assert.That(Convert.ToDouble(settings["audio.volume_limit"]), Is.EqualTo(1.5));
        Assert.That(settings["display.window.vsync"], Is.EqualTo(true));
        Assert.That(settings["general.covers_dir"], Is.EqualTo(coversDirectory));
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
        Assert.That(await File.ReadAllTextAsync(profilePath), Is.EqualTo(profileToml));
    }

    [Test]
    public async Task WritePerGameConfig_IncludesGlobalSystemFilePaths()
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
        Assert.That(settings["sys.files.bootrom_path"], Is.EqualTo(@"C:\Xbox\bootrom.bin"));
        Assert.That(settings["sys.files.flashrom_path"], Is.EqualTo(@"C:\Xbox\bios.bin"));
        Assert.That(settings["sys.files.hdd_path"], Is.EqualTo(@"C:\Xbox\hdd.qcow2"));
        Assert.That(settings["display.window.vsync"], Is.EqualTo(false));
    }

    [Test]
    public async Task BuildLaunchStartInfo_UsesGlobalDefaultAndOptionalPerGameConfig()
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
        Assert.That(globalStartInfo.ArgumentList, Is.EqualTo(new[]
        {
            "-config_path", Path.Combine(_installDirectory, "xemu.toml"), "-dvd_path", game.FilePath
        }));

        await _backend.WritePerGameConfigAsync(game, new Dictionary<string, object>
        {
            ["display.window.vsync"] = false
        });
        string perGamePath = Path.Combine(_installDirectory, "per-game", "game.toml");
        string originalPerGameToml = await File.ReadAllTextAsync(perGamePath);

        ProcessStartInfo perGameStartInfo = await _backend.BuildLaunchStartInfoAsync(game);
        Assert.That(perGameStartInfo.ArgumentList, Is.EqualTo(new[]
        {
            "-config_path", perGamePath, "-dvd_path", game.FilePath
        }));
        Assert.That(await File.ReadAllTextAsync(perGamePath), Is.EqualTo(originalPerGameToml));
    }

    [Test]
    public async Task BuildLaunchStartInfo_UsesEmptyGlobalConfigWhenNoPerGameConfigExists()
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

        Assert.That(startInfo.ArgumentList, Is.EqualTo(new[]
        {
            "-config_path", globalConfigPath, "-dvd_path", game.FilePath
        }));
        Assert.That(File.Exists(globalConfigPath), Is.True);
        Assert.That(new FileInfo(globalConfigPath).Length, Is.EqualTo(0));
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
        string perGamePath = Path.Combine(perGameDirectory, "game.toml");
        await File.WriteAllTextAsync(perGamePath, """
                                                  [display.window]
                                                  vsync = false
                                                  """);

        ProcessStartInfo startInfo = await backendWithProfile.BuildLaunchStartInfoAsync(game);
        Dictionary<string, object> settings = await backendWithProfile.ReadPerGameConfigAsync(game);

        Assert.That(startInfo.ArgumentList, Is.EqualTo(new[]
        {
            "-config_path", perGamePath, "-dvd_path", game.FilePath
        }));
        Assert.That(settings["general.games_dir"], Is.EqualTo(@"D:\Test Games"));
        Assert.That(settings["display.renderer"], Is.EqualTo("VULKAN"));
        Assert.That(settings["display.window.vsync"], Is.EqualTo(false));
        Assert.That(settings["sys.files.eeprom_path"], Is.EqualTo(profileEepromPath));
    }
}