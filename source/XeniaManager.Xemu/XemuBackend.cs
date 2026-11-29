using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Tomlyn;
using Tomlyn.Model;

namespace XeniaManager.Xemu;

public class XemuBackend : IEmulatorBackend
{
    private const string GitHubApiUrl = "https://api.github.com/repos/xemu-project/xemu/releases/latest";
    private const string AssetName = "xemu-win-x86_64-release.zip";
    private const string VersionFileName = "installed_version.txt";
    private const int EepromSize = 256;

    private const string DefaultConfigToml = """
                                             [general]
                                             show_welcome = false
                                             screenshot_dir = ""
                                             games_dir = ""
                                             skip_boot_anim = false
                                             last_viewed_menu_index = 0
                                             user_token = ""

                                             [general.updates]
                                             check = true

                                             [general.snapshots]
                                             filter_current_game = false

                                             [general.snapshots.shortcuts]
                                             f5 = ""
                                             f6 = ""
                                             f7 = ""
                                             f8 = ""

                                             [input]
                                             gamecontrollerdb_path = ""
                                             auto_bind = true
                                             allow_vibration = true
                                             background_input_capture = false
                                             gamepad_mappings = []

                                             [input.bindings]
                                             port1_driver = ""
                                             port1 = ""
                                             port2_driver = ""
                                             port2 = ""
                                             port3_driver = ""
                                             port3 = ""
                                             port4_driver = ""
                                             port4 = ""

                                             [input.keyboard_controller_scancode_map]
                                             a = 4
                                             b = 5
                                             x = 27
                                             y = 28
                                             dpad_left = 80
                                             dpad_up = 82
                                             dpad_right = 79
                                             dpad_down = 81
                                             back = 42
                                             start = 40
                                             white = 30
                                             black = 31
                                             lstick_btn = 32
                                             rstick_btn = 33
                                             guide = 34
                                             lstick_up = 8
                                             lstick_left = 22
                                             lstick_right = 9
                                             lstick_down = 7
                                             ltrigger = 26
                                             rstick_up = 12
                                             rstick_left = 13
                                             rstick_right = 15
                                             rstick_down = 14
                                             rtrigger = 18

                                             [input.peripherals.port1]
                                             peripheral_type_0 = 0
                                             peripheral_param_0 = ""
                                             peripheral_type_1 = 0
                                             peripheral_param_1 = ""

                                             [input.peripherals.port2]
                                             peripheral_type_0 = 0
                                             peripheral_param_0 = ""
                                             peripheral_type_1 = 0
                                             peripheral_param_1 = ""

                                             [input.peripherals.port3]
                                             peripheral_type_0 = 0
                                             peripheral_param_0 = ""
                                             peripheral_type_1 = 0
                                             peripheral_param_1 = ""

                                             [input.peripherals.port4]
                                             peripheral_type_0 = 0
                                             peripheral_param_0 = ""
                                             peripheral_type_1 = 0
                                             peripheral_param_1 = ""

                                             [display]
                                             renderer = "OPENGL"

                                             [display.vulkan]
                                             validation_layers = false
                                             debug_shaders = false
                                             assert_on_validation_msg = false
                                             force_physical_device = ""

                                             [display.quality]
                                             surface_scale = 1

                                             [display.window]
                                             fullscreen_on_startup = false
                                             fullscreen_exclusive = false
                                             startup_size = "1280x960"
                                             last_width = 640
                                             last_height = 480
                                             vsync = true

                                             [display.ui]
                                             show_menubar = true
                                             show_notifications = true
                                             hide_cursor = true
                                             use_animations = true
                                             fit = "scale"
                                             aspect_ratio = "auto"
                                             scale = 1.0
                                             auto_scale = true

                                             [display.debug.video]
                                             transparency = false
                                             x_pos = 100.0
                                             y_pos = 100.0
                                             x_winsize = 600.0
                                             y_winsize = 150.0
                                             advanced_tree_state = false

                                             [audio]
                                             use_dsp = false
                                             use_dsp_jit = false
                                             hrtf = true
                                             volume_limit = 1.0

                                             [audio.vp]
                                             num_workers = 0

                                             [net]
                                             enable = false
                                             backend = "nat"

                                             [net.pcap]
                                             netif = ""

                                             [net.udp]
                                             bind_addr = "0.0.0.0:9368"
                                             remote_addr = "1.2.3.4:9368"

                                             [net.nat]
                                             forward_ports = []

                                             [sys]
                                             mem_limit = "64"
                                             avpack = "hdtv"

                                             [sys.files]
                                             bootrom_path = ""
                                             flashrom_path = ""
                                             eeprom_path = ""
                                             hdd_path = ""
                                             dvd_path = ""

                                             [perf]
                                             hard_fpu = true
                                             cache_shaders = true
                                             """;

    private static readonly string[] SystemFileKeys =
    {
        "bootrom_path", "flashrom_path", "eeprom_path", "hdd_path", "dvd_path"
    };

    private static readonly string[] GlobalDefaultPathKeysToPreserve =
    {
        "sys.files.eeprom_path", "sys.files.dvd_path", "general.covers_dir", "general.screenshot_dir", "general.games_dir", "input.gamecontrollerdb_path"
    };

    public static string InstallDir
    {
        get
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Xemu-Xenia-manager", "xemu");
        }
    }

    private readonly string _installDir;

    private string VersionFilePath
    {
        get
        {
            return Path.Combine(_installDir, VersionFileName);
        }
    }

    private string ConfigPath
    {
        get
        {
            return Path.Combine(_installDir, "xemu.toml");
        }
    }

    private string PerGameDir
    {
        get
        {
            return Path.Combine(_installDir, "per-game");
        }
    }

    private string RuntimeConfigDir
    {
        get
        {
            return Path.Combine(_installDir, "runtime-configs");
        }
    }

    private static string PlaytimePath
    {
        get
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Xemu-Xenia-manager", "playtime.json");
        }
    }

    private readonly string[] _profilePaths;

    public XemuBackend() : this(InstallDir, GetProfilePaths(InstallDir))
    {
    }

    internal XemuBackend(string installDir) : this(installDir, Array.Empty<string>())
    {
    }

    internal XemuBackend(string installDir, string[] profilePaths)
    {
        _installDir = installDir;
        _profilePaths = profilePaths;
    }

    public string Name
    {
        get
        {
            return "xemu";
        }
    }

    public string DisplayName
    {
        get
        {
            return "Xemu (Original Xbox)";
        }
    }

    public bool RequiresSetup
    {
        get
        {
            return true;
        }
    }

    public string GetExecutablePath()
        => Path.Combine(_installDir, "xemu.exe");

    public Task<bool> IsInstalledAsync()
        => Task.FromResult(File.Exists(GetExecutablePath()));

    public async Task InstallAsync()
    {
        (string downloadUrl, string version) = await GetLatestReleaseAsync();
        await DownloadAndExtractAsync(downloadUrl, version);
    }

    public async Task UpdateAsync()
    {
        (string downloadUrl, string latestVersion) = await GetLatestReleaseAsync();
        string? installedVersion = GetInstalledVersion();

        if (installedVersion == latestVersion)
        {
            return;
        }

        await DownloadAndExtractAsync(downloadUrl, latestVersion);
    }

    public async Task<bool> IsUpdateAvailableAsync()
    {
        try
        {
            (_, string latestVersion) = await GetLatestReleaseAsync();
            string? installedVersion = GetInstalledVersion();
            return installedVersion != latestVersion;
        }
        catch
        {
            return false;
        }
    }

    public string? GetInstalledVersion()
    {
        try
        {
            if (File.Exists(VersionFilePath))
            {
                return File.ReadAllText(VersionFilePath).Trim();
            }
        }
        catch { }

        return null;
    }

    // --- Library scanning ---
    public async Task<List<GameEntry>> ScanLibraryAsync(string folder)
    {
        List<GameEntry> games = new List<GameEntry>();
        string[] extensions = new[]
        {
            ".iso", ".xiso"
        };

        if (!Directory.Exists(folder))
        {
            return games;
        }

        foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            if (!extensions.Contains(Path.GetExtension(file).ToLower()))
            {
                continue;
            }

            games.Add(new GameEntry
            {
                Id = Path.GetFileNameWithoutExtension(file),
                Name = Path.GetFileNameWithoutExtension(file),
                FilePath = file,
                Emulator = "xemu"
            });
        }

        await AttachPlaytimeAsync(games);
        return games;
    }

    // --- Playtime tracking ---
    public async Task AttachPlaytimeAsync(List<GameEntry> games)
    {
        Dictionary<string, PlaytimeEntry> data = await LoadPlaytimeAsync();
        bool migratedLegacyEntries = false;
        foreach (IGrouping<string, GameEntry> sameName in games
                     .GroupBy(game => game.Name, StringComparer.OrdinalIgnoreCase))
        {
            GameEntry[] sameNameGames = sameName
                .OrderBy(game => Path.GetFullPath(game.FilePath), StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (data.TryGetValue(sameName.Key, out PlaytimeEntry? legacyEntry))
            {
                GameEntry legacyOwner = sameNameGames.FirstOrDefault(game =>
                    !data.ContainsKey(GetPlaytimeKey(game.FilePath))) ?? sameNameGames[0];
                string ownerKey = GetPlaytimeKey(legacyOwner.FilePath);
                if (!data.ContainsKey(ownerKey))
                {
                    data[ownerKey] = legacyEntry;
                }

                data.Remove(sameName.Key);
                migratedLegacyEntries = true;
            }

            foreach (GameEntry game in sameNameGames)
            {
                if (data.TryGetValue(GetPlaytimeKey(game.FilePath), out PlaytimeEntry? entry))
                {
                    game.LastPlayed = entry.LastPlayed;
                    game.TimePlayed = entry.TimePlayed;
                }
            }
        }

        if (migratedLegacyEntries)
        {
            await SavePlaytimeAsync(data);
        }
    }

    private static string GetPlaytimeKey(string path)
        => $"path:{GetPathIdentity(path)}";

    private static string GetPathIdentity(string path)
    {
        string normalizedPath = Path.GetFullPath(path).ToUpperInvariant();
        byte[] pathBytes = Encoding.UTF8.GetBytes(normalizedPath);
        return Convert.ToHexString(SHA256.HashData(pathBytes));
    }

    private async Task<Dictionary<string, PlaytimeEntry>> LoadPlaytimeAsync()
    {
        try
        {
            if (File.Exists(PlaytimePath))
            {
                string json = await File.ReadAllTextAsync(PlaytimePath);
                return JsonSerializer.Deserialize<Dictionary<string, PlaytimeEntry>>(json) ?? new Dictionary<string, PlaytimeEntry>();
            }
        }
        catch { }

        return new Dictionary<string, PlaytimeEntry>();
    }

    private async Task SavePlaytimeAsync(Dictionary<string, PlaytimeEntry> data)
    {
        try
        {
            string? dir = Path.GetDirectoryName(PlaytimePath);
            if (dir != null)
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(data, new JsonSerializerOptions
            {
                WriteIndented = true
            });
            await File.WriteAllTextAsync(PlaytimePath, json);
        }
        catch { }
    }

    // --- Config schema ---
    public ConfigSchema GetConfigSchema() =>
        new ConfigSchema
        {
            Sections = new List<ConfigSection>
            {
                new ConfigSection
                {
                    Key = "display",
                    DisplayName = "Display",
                    Fields = new List<ConfigField>
                    {
                        new ConfigField
                        {
                            Key = "renderer",
                            DisplayName = "Renderer",
                            Type = "enum",
                            EnumValues = new List<string>
                            {
                                "OPENGL",
                                "VULKAN",
                                "NULL"
                            },
                            Default = "OPENGL"
                        }
                    }
                },
                new ConfigSection
                {
                    Key = "display.window",
                    DisplayName = "Display",
                    Fields = new List<ConfigField>
                    {
                        new ConfigField
                        {
                            Key = "startup_size",
                            DisplayName = "Resolution",
                            Type = "enum",
                            EnumValues = new List<string>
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
                            },
                            Default = "1280x960"
                        },
                        new ConfigField
                        {
                            Key = "fullscreen_on_startup",
                            DisplayName = "Fullscreen",
                            Type = "bool",
                            Default = false
                        },
                        new ConfigField
                        {
                            Key = "vsync",
                            DisplayName = "VSync",
                            Type = "bool",
                            Default = true
                        },
                        new ConfigField
                        {
                            Key = "fullscreen_exclusive",
                            DisplayName = "Exclusive Fullscreen",
                            Type = "bool",
                            Default = false
                        }
                    }
                },
                new ConfigSection
                {
                    Key = "sys.files",
                    DisplayName = "System Files",
                    Fields = new List<ConfigField>
                    {
                        new ConfigField
                        {
                            Key = "bootrom_path",
                            DisplayName = "MCPX Boot ROM",
                            Type = "string"
                        },
                        new ConfigField
                        {
                            Key = "flashrom_path",
                            DisplayName = "BIOS",
                            Type = "string"
                        },
                        new ConfigField
                        {
                            Key = "hdd_path",
                            DisplayName = "HDD Image",
                            Type = "string"
                        },
                        new ConfigField
                        {
                            Key = "eeprom_path",
                            DisplayName = "EEPROM",
                            Type = "string",
                            Default = Path.Combine(_installDir, "eeprom.bin")
                        }
                    }
                },
                new ConfigSection
                {
                    Key = "perf",
                    DisplayName = "Performance",
                    Fields = new List<ConfigField>
                    {
                        new ConfigField
                        {
                            Key = "hard_fpu",
                            DisplayName = "Hard FPU",
                            Type = "bool",
                            Default = true
                        },
                        new ConfigField
                        {
                            Key = "cache_shaders",
                            DisplayName = "Cache Shaders",
                            Type = "bool",
                            Default = true
                        }
                    }
                }
            }
        };

    // --- Global config ---
    public async Task<Dictionary<string, object>?> ReadGlobalConfigAsync()
    {
        TomlTable config = await LoadGlobalConfigAsync();
        Dictionary<string, object> settings = FlattenToml(config);
        return settings.Count == 0 ? null : settings;
    }

    public async Task WriteGlobalConfigAsync(Dictionary<string, object> settings)
    {
        Directory.CreateDirectory(_installDir);
        TomlTable config = await LoadGlobalConfigAsync();
        ApplySettings(config, settings);
        EnsureSystemFileEntries(config);
        NormalizeKnownTypes(config);
        await WriteTomlAtomicallyAsync(ConfigPath, config);
    }

    // --- Per-game config ---
    private string PerGamePath(GameEntry game)
        => Path.Combine(PerGameDir, $"game-{GetPathIdentity(game.FilePath)}.toml");

    private string LegacyPerGamePath(string gameId)
        => Path.Combine(PerGameDir, $"{SanitizeId(gameId)}.toml");

    private async Task EnsurePerGameConfigMigratedAsync(GameEntry game, TomlTable global)
    {
        string currentPath = PerGamePath(game);
        string legacyPath = LegacyPerGamePath(game.Id);
        if (File.Exists(currentPath) || !File.Exists(legacyPath))
        {
            return;
        }

        await MigratePerGameConfigAsync(legacyPath, currentPath, global);
    }

    private async Task MigratePerGameConfigAsync(string sourcePath, string destinationPath, TomlTable global)
    {
        TomlTable source = Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(sourcePath));
        TomlTable migrated = CreateOverrides(global, source);
        if (File.Exists(destinationPath))
        {
            TomlTable destination = Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(destinationPath));
            MergeToml(migrated, destination);
        }

        await WriteTomlAtomicallyAsync(destinationPath, migrated);
        File.Delete(sourcePath);
    }

    public Dictionary<string, object> GetDefaultConfig()
    {
        TomlTable config = Toml.ToModel<TomlTable>(DefaultConfigToml);
        EnsureSystemFileEntries(config);
        NormalizeKnownTypes(config);
        return FlattenToml(config);
    }

    public static Dictionary<string, object> WithPreservedNonFirmwarePaths(
        Dictionary<string, object> defaults,
        Dictionary<string, object>? currentSettings)
    {
        Dictionary<string, object> preservedDefaults = new Dictionary<string, object>(defaults);
        if (currentSettings == null)
        {
            return preservedDefaults;
        }

        foreach (string key in GlobalDefaultPathKeysToPreserve)
        {
            if (currentSettings.TryGetValue(key, out object? value) && value != null)
            {
                preservedDefaults[key] = value;
            }
        }

        return preservedDefaults;
    }

    public async Task WritePerGameConfigAsync(GameEntry game, Dictionary<string, object> settings)
    {
        Directory.CreateDirectory(PerGameDir);
        TomlTable global = await LoadGlobalConfigAsync();
        await EnsurePerGameConfigMigratedAsync(game, global);
        string path = PerGamePath(game);
        TomlTable overrides = File.Exists(path)
            ? Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(path))
            : new TomlTable();

        foreach ((string key, object? value) in settings)
        {
            if (value == null)
            {
                throw new ArgumentException($"Config value for '{key}' cannot be null.", nameof(settings));
            }

            if (TomlValuesEqual(GetTomlValue(global, key), value))
            {
                RemoveTomlValue(overrides, key);
            }
            else
            {
                SetTomlValue(overrides, key, value);
            }
        }

        await WriteTomlAtomicallyAsync(path, overrides);
    }

    public async Task<Dictionary<string, object>> ReadPerGameConfigAsync(GameEntry game)
    {
        TomlTable global = await LoadGlobalConfigAsync();
        await EnsurePerGameConfigMigratedAsync(game, global);
        string path = PerGamePath(game);
        if (!File.Exists(path))
        {
            return new Dictionary<string, object>();
        }

        return FlattenToml(Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(path)));
    }

    public Task ResetPerGameConfigAsync(GameEntry game)
    {
        string path = PerGamePath(game);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        string legacyPath = LegacyPerGamePath(game.Id);
        if (File.Exists(legacyPath))
        {
            File.Delete(legacyPath);
        }

        return Task.CompletedTask;
    }

    public async Task MigrateGameIdentityAsync(
        string previousPath,
        string previousId,
        string previousName,
        GameEntry game)
    {
        TomlTable global = await LoadGlobalConfigAsync();
        string oldConfigPath = Path.Combine(PerGameDir, $"game-{GetPathIdentity(previousPath)}.toml");
        if (!File.Exists(oldConfigPath))
        {
            oldConfigPath = LegacyPerGamePath(previousId);
        }

        string newConfigPath = PerGamePath(game);
        if (!PathsEqual(oldConfigPath, newConfigPath) && File.Exists(oldConfigPath))
        {
            await MigratePerGameConfigAsync(oldConfigPath, newConfigPath, global);
        }

        Dictionary<string, PlaytimeEntry> playtime = await LoadPlaytimeAsync();
        string oldPlaytimeKey = GetPlaytimeKey(previousPath);
        string newPlaytimeKey = GetPlaytimeKey(game.FilePath);
        if (playtime.TryGetValue(oldPlaytimeKey, out PlaytimeEntry? oldEntry))
        {
            MergePlaytimeEntry(playtime, newPlaytimeKey, oldEntry);
            if (!string.Equals(oldPlaytimeKey, newPlaytimeKey, StringComparison.Ordinal))
            {
                playtime.Remove(oldPlaytimeKey);
            }
        }
        else if (playtime.TryGetValue(previousName, out oldEntry))
        {
            MergePlaytimeEntry(playtime, newPlaytimeKey, oldEntry);
            playtime.Remove(previousName);
        }

        await SavePlaytimeAsync(playtime);
    }

    // --- Launch (with playtime tracking) ---
    public async Task LaunchGameAsync(GameEntry game, Dictionary<string, object>? perGameSettings = null)
    {
        (string RuntimeConfigPath, string PersistentConfigPath) launchConfig = await PrepareLaunchConfigAsync(game);
        ProcessStartInfo psi = CreateLaunchStartInfo(game, launchConfig.RuntimeConfigPath);
        DateTime startTime = DateTime.Now;
        bool processStarted = false;
        bool runtimeConfigMerged = false;
        try
        {
            using Process? process = Process.Start(psi);
            if (process == null)
            {
                return;
            }

            processStarted = true;

            await process.WaitForExitAsync();
            await PersistExitedConfigAsync(
                launchConfig.RuntimeConfigPath,
                launchConfig.PersistentConfigPath);
            runtimeConfigMerged = true;
        }
        finally
        {
            if (!processStarted || runtimeConfigMerged)
            {
                File.Delete(launchConfig.RuntimeConfigPath);
            }
        }

        TimeSpan elapsed = DateTime.Now - startTime;

        // Save playtime
        Dictionary<string, PlaytimeEntry> data = await LoadPlaytimeAsync();
        string playtimeKey = GetPlaytimeKey(game.FilePath);
        if (data.TryGetValue(playtimeKey, out PlaytimeEntry? entry))
        {
            entry.TimePlayed += elapsed;
            entry.LastPlayed = startTime;
        }
        else
        {
            data[playtimeKey] = new PlaytimeEntry
            {
                LastPlayed = startTime,
                TimePlayed = elapsed
            };
        }

        await SavePlaytimeAsync(data);

        // Update the game entry in memory
        game.LastPlayed = startTime;
        game.TimePlayed += elapsed;
    }

    internal async Task<ProcessStartInfo> BuildLaunchStartInfoAsync(GameEntry game)
    {
        (string RuntimeConfigPath, string PersistentConfigPath) launchConfig = await PrepareLaunchConfigAsync(game);
        return CreateLaunchStartInfo(game, launchConfig.RuntimeConfigPath);
    }

    private async Task<(string RuntimeConfigPath, string PersistentConfigPath)> PrepareLaunchConfigAsync(GameEntry game)
    {
        Directory.CreateDirectory(_installDir);
        TomlTable config = await LoadGlobalConfigAsync();
        await EnsurePerGameConfigMigratedAsync(game, config);
        string persistentConfigPath = ConfigPath;
        string perGamePath = PerGamePath(game);
        if (File.Exists(perGamePath) && new FileInfo(perGamePath).Length > 0)
        {
            MergeToml(config, Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(perGamePath)));
            persistentConfigPath = perGamePath;
        }

        string installEepromPath = Path.Combine(_installDir, "eeprom.bin");
        if (File.Exists(installEepromPath)
            && !IsValidEepromFile(installEepromPath))
        {
            EnsureEepromFile(_installDir, GetRoamingEepromPath(), GetBundledEepromPath());
        }

        EnsureSystemFileEntries(config);
        NormalizeKnownTypes(config);
        Directory.CreateDirectory(RuntimeConfigDir);
        string runtimeConfigPath = Path.Combine(
            RuntimeConfigDir,
            $"{SanitizeId(game.Id)}-{Guid.NewGuid():N}.toml");
        await WriteTomlAtomicallyAsync(runtimeConfigPath, config);
        return (runtimeConfigPath, persistentConfigPath);
    }

    private ProcessStartInfo CreateLaunchStartInfo(GameEntry game, string configPath)
    {
        ProcessStartInfo psi = new ProcessStartInfo(GetExecutablePath())
        {
            UseShellExecute = true
        };

        psi.ArgumentList.Add("-config_path");
        psi.ArgumentList.Add(configPath);
        psi.ArgumentList.Add("-dvd_path");
        psi.ArgumentList.Add(game.FilePath);
        return psi;
    }

    public Task<SetupCheckResult> GetSetupStatusAsync()
        => Task.FromResult(new SetupCheckResult
        {
            Complete = File.Exists(GetExecutablePath())
        });

    // --- Private helpers ---
    private static async Task<(string url, string version)> GetLatestReleaseAsync()
    {
        using HttpClient client = new HttpClient();
        client.DefaultRequestHeaders.Add("User-Agent", "XemuXeniaManager");

        string json = await client.GetStringAsync(GitHubApiUrl);
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;

        string version = root.GetProperty("tag_name").GetString()?.TrimStart('v') ?? "unknown";

        JsonElement assets = root.GetProperty("assets");
        foreach (JsonElement asset in assets.EnumerateArray())
        {
            string? name = asset.GetProperty("name").GetString();
            if (name == AssetName)
            {
                string url = asset.GetProperty("browser_download_url").GetString()!;
                return (url, version);
            }
        }

        throw new Exception($"Asset '{AssetName}' not found in latest release");
    }

    private async Task DownloadAndExtractAsync(string downloadUrl, string version)
    {
        using HttpClient client = new HttpClient();
        client.DefaultRequestHeaders.Add("User-Agent", "XemuXeniaManager");

        string zipPath = Path.Combine(Path.GetTempPath(), $"xemu-{version}.zip");
        byte[] bytes = await client.GetByteArrayAsync(downloadUrl);
        await File.WriteAllBytesAsync(zipPath, bytes);

        Directory.CreateDirectory(_installDir);
        ZipFile.ExtractToDirectory(zipPath, _installDir, true);
        EnsureEepromFile(_installDir, GetRoamingEepromPath(), GetBundledEepromPath());
        File.WriteAllText(VersionFilePath, version);
        File.Delete(zipPath);
    }

    internal static void EnsureEepromFile(string installDir, string roamingEepromPath, string bundledEepromPath)
    {
        Directory.CreateDirectory(installDir);
        string destinationPath = Path.Combine(installDir, "eeprom.bin");
        if (IsValidEepromFile(destinationPath))
        {
            return;
        }

        string? sourcePath = new[]
            {
                roamingEepromPath, bundledEepromPath
            }
            .FirstOrDefault(path => !PathsEqual(path, destinationPath) && IsValidEepromFile(path));
        if (sourcePath == null)
        {
            throw new InvalidDataException(
                "Could not initialize Xemu's EEPROM: no valid existing or bundled 256-byte EEPROM was found.");
        }

        string temporaryPath = Path.Combine(installDir, $".eeprom.{Guid.NewGuid():N}.tmp");
        try
        {
            File.Copy(sourcePath, temporaryPath);
            File.Move(temporaryPath, destinationPath, true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static bool IsValidEepromFile(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        byte[] contents = File.ReadAllBytes(path);
        return contents.Length == EepromSize && contents.Any(value => value != 0);
    }

    private static string GetRoamingEepromPath()
        => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "xemu", "xemu", "eeprom.bin");

    private static string GetBundledEepromPath()
        => Path.Combine(AppContext.BaseDirectory, "assets", "eeprom.bin");

    private static string SanitizeId(string id)
        => string.Join("_", id.Split(Path.GetInvalidFileNameChars()));

    private static void MergePlaytimeEntry(
        Dictionary<string, PlaytimeEntry> data,
        string key,
        PlaytimeEntry incoming)
    {
        if (data.TryGetValue(key, out PlaytimeEntry? existing))
        {
            existing.TimePlayed += incoming.TimePlayed;
            if (incoming.LastPlayed > existing.LastPlayed)
            {
                existing.LastPlayed = incoming.LastPlayed;
            }
        }
        else
        {
            data[key] = incoming;
        }
    }

    private async Task<TomlTable> LoadGlobalConfigAsync()
    {
        TomlTable config = Toml.ToModel<TomlTable>(DefaultConfigToml);
        string? profileEepromPath = null;

        foreach (string profilePath in _profilePaths)
        {
            if (!File.Exists(profilePath))
            {
                continue;
            }

            TomlTable profile = Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(profilePath));
            MergeToml(config, profile);
            profileEepromPath = GetTomlValue(config, "sys.files.eeprom_path")?.ToString();
        }

        if (File.Exists(ConfigPath))
        {
            TomlTable managerConfig = Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(ConfigPath));
            MergeToml(config, managerConfig);

            string? managerEepromPath = GetTomlValue(config, "sys.files.eeprom_path")?.ToString();
            string generatedEepromPath = Path.Combine(_installDir, "eeprom.bin");
            if (!string.IsNullOrWhiteSpace(profileEepromPath)
                && !string.IsNullOrWhiteSpace(managerEepromPath)
                && PathsEqual(managerEepromPath, generatedEepromPath))
            {
                SetTomlValue(config, "sys.files.eeprom_path", profileEepromPath);
            }
        }

        EnsureSystemFileEntries(config);
        NormalizeKnownTypes(config);
        return config;
    }

    private static string[] GetProfilePaths(string installDir)
    {
        string? parentDirectory = Directory.GetParent(installDir)?.FullName;
        string backupPath = parentDirectory == null
            ? Path.Combine(installDir, "xemu.toml")
            : Path.Combine(parentDirectory, "xemu.toml");
        string roamingPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "xemu", "xemu", "xemu.toml");

        return new[]
            {
                backupPath, roamingPath
            }
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    internal async Task PersistExitedConfigAsync(string runtimeConfigPath, string persistentConfigPath)
    {
        TomlTable global = await LoadGlobalConfigAsync();
        TomlTable config = Toml.ToModel<TomlTable>(Toml.FromModel(global));
        if (!PathsEqual(persistentConfigPath, ConfigPath) && File.Exists(persistentConfigPath))
        {
            MergeToml(config, Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(persistentConfigPath)));
        }

        object? configuredDvdPath = GetTomlValue(config, "sys.files.dvd_path");
        TomlTable runtimeConfig = Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(runtimeConfigPath));
        MergeToml(config, runtimeConfig);
        if (configuredDvdPath != null)
        {
            SetTomlValue(config, "sys.files.dvd_path", configuredDvdPath);
        }

        EnsureSystemFileEntries(config);
        NormalizeKnownTypes(config);
        TomlTable output = PathsEqual(persistentConfigPath, ConfigPath)
            ? config
            : CreateOverrides(global, config);
        await WriteTomlAtomicallyAsync(persistentConfigPath, output);
    }

    private static async Task WriteTomlAtomicallyAsync(string path, TomlTable config)
    {
        string directory = Path.GetDirectoryName(path)
                           ?? throw new InvalidOperationException($"TOML path '{path}' has no parent directory.");
        Directory.CreateDirectory(directory);
        string tempPath = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllTextAsync(tempPath, SerializeConfigToml(config));
            File.Move(tempPath, path, true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static string SerializeConfigToml(TomlTable config)
    {
        RemoveUnrequestedDisplaySettings(config);
        string[] lines = Toml.FromModel(config).Split('\n');
        if (GetTomlValue(config, "sys.files") is not TomlTable files)
        {
            return string.Join("\n", lines);
        }

        bool inSystemFiles = false;
        for (int index = 0; index < lines.Length; index++)
        {
            string line = lines[index];
            string trimmedLine = line.Trim();
            if (trimmedLine.StartsWith("[", StringComparison.Ordinal))
            {
                inSystemFiles = string.Equals(trimmedLine, "[sys.files]", StringComparison.Ordinal);
            }

            if (!inSystemFiles)
            {
                continue;
            }

            foreach (string key in SystemFileKeys)
            {
                if (!files.TryGetValue(key, out object? value)
                    || value is not string pathValue
                    || !CanWriteTomlLiteralString(pathValue))
                {
                    continue;
                }

                string assignment = $"{key} = ";
                if (!trimmedLine.StartsWith(assignment, StringComparison.Ordinal))
                {
                    continue;
                }

                int indentationLength = line.Length - line.TrimStart().Length;
                string lineEnding = line.EndsWith('\r') ? "\r" : string.Empty;
                lines[index] = $"{line[..indentationLength]}{assignment}'{pathValue}'{lineEnding}";
                break;
            }
        }

        return string.Join("\n", lines);
    }

    private static void RemoveUnrequestedDisplaySettings(TomlTable config)
    {
        if (config.TryGetValue("display", out object? displayValue) && displayValue is TomlTable display)
        {
            display.Remove("filtering");
            display.Remove("setup_nvidia_profile");
        }
    }

    private static bool CanWriteTomlLiteralString(string value)
        => !value.Contains('\'')
           && !value.Any(character => (character < ' ' && character != '\t') || character == '\u007f');

    private void EnsureSystemFileEntries(TomlTable config)
    {
        if (!config.TryGetValue("sys", out object? sysValue))
        {
            sysValue = new TomlTable();
            config["sys"] = sysValue;
        }

        if (sysValue is not TomlTable sys)
        {
            throw new InvalidDataException("The Xemu TOML 'sys' value must be a table.");
        }

        if (!sys.TryGetValue("files", out object? filesValue))
        {
            filesValue = new TomlTable();
            sys["files"] = filesValue;
        }

        if (filesValue is not TomlTable files)
        {
            throw new InvalidDataException("The Xemu TOML 'sys.files' value must be a table.");
        }

        foreach (string key in SystemFileKeys)
        {
            if (key == "eeprom_path")
            {
                if (!files.TryGetValue(key, out object? eepromValue)
                    || eepromValue == null
                    || (eepromValue is string eepromPath && string.IsNullOrWhiteSpace(eepromPath)))
                {
                    files[key] = Path.Combine(_installDir, "eeprom.bin");
                }
            }
            else if (!files.ContainsKey(key))
            {
                files[key] = string.Empty;
            }
        }
    }

    private static void MergeToml(TomlTable destination, TomlTable source)
    {
        foreach (KeyValuePair<string, object> entry in source)
        {
            if (entry.Value is TomlTable sourceTable)
            {
                if (!destination.TryGetValue(entry.Key, out object? existing)
                    || existing is not TomlTable destinationTable)
                {
                    destinationTable = new TomlTable();
                    destination[entry.Key] = destinationTable;
                }

                MergeToml(destinationTable, sourceTable);
            }
            else
            {
                if (entry.Value is TomlArray sourceArray
                    && sourceArray.Count == 0
                    && destination.TryGetValue(entry.Key, out object? existingArray)
                    && existingArray is TomlArray destinationArray
                    && destinationArray.Count > 0)
                {
                    continue;
                }

                destination[entry.Key] = entry.Value;
            }
        }
    }

    private static void NormalizeKnownTypes(TomlTable config)
    {
        object? memoryLimit = GetTomlValue(config, "sys.mem_limit");
        if (memoryLimit != null && memoryLimit is not string)
        {
            SetTomlValue(config, "sys.mem_limit", Convert.ToString(memoryLimit, CultureInfo.InvariantCulture)!);
        }

        object? volumeLimit = GetTomlValue(config, "audio.volume_limit");
        if (volumeLimit is string volumeText
            && double.TryParse(volumeText, NumberStyles.Float, CultureInfo.InvariantCulture, out double volume))
        {
            SetTomlValue(config, "audio.volume_limit", volume);
        }
    }

    private static Dictionary<string, object> FlattenToml(TomlTable table, string prefix = "")
    {
        Dictionary<string, object> result = new Dictionary<string, object>();
        foreach (KeyValuePair<string, object> entry in table)
        {
            string key = prefix.Length == 0 ? entry.Key : $"{prefix}.{entry.Key}";
            if (entry.Value is TomlTable nestedTable)
            {
                foreach (KeyValuePair<string, object> nestedEntry in FlattenToml(nestedTable, key))
                {
                    result[nestedEntry.Key] = nestedEntry.Value;
                }
            }
            else if (entry.Value != null)
            {
                result[key] = entry.Value;
            }
        }

        return result;
    }

    private static void ApplySettings(TomlTable config, Dictionary<string, object> settings)
    {
        foreach ((string fullKey, object? value) in settings)
        {
            if (value is null)
            {
                throw new ArgumentException($"Config value for '{fullKey}' cannot be null.", nameof(settings));
            }

            object? existingValue = GetTomlValue(config, fullKey);
            bool isPathSetting = fullKey.EndsWith("_path", StringComparison.Ordinal)
                                 || fullKey.EndsWith("_dir", StringComparison.Ordinal);
            if (isPathSetting
                && value is string path
                && string.IsNullOrWhiteSpace(path)
                && existingValue is string existingPath
                && !string.IsNullOrWhiteSpace(existingPath))
            {
                continue;
            }

            SetTomlValue(config, fullKey, value);
        }
    }

    private static TomlTable CreateOverrides(TomlTable baseline, TomlTable effective)
    {
        TomlTable overrides = new TomlTable();
        foreach (KeyValuePair<string, object> entry in effective)
        {
            if (entry.Value is TomlTable effectiveChild)
            {
                TomlTable baselineChild = baseline.TryGetValue(entry.Key, out object? baselineValue)
                                          && baselineValue is TomlTable child
                    ? child
                    : new TomlTable();
                TomlTable childOverrides = CreateOverrides(baselineChild, effectiveChild);
                if (childOverrides.Count > 0)
                {
                    overrides[entry.Key] = childOverrides;
                }
            }
            else if (!baseline.TryGetValue(entry.Key, out object? baselineEntry)
                     || !TomlValuesEqual(baselineEntry, entry.Value))
            {
                overrides[entry.Key] = entry.Value;
            }
        }

        return overrides;
    }

    private static bool TomlValuesEqual(object? left, object? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left == null || right == null)
        {
            return false;
        }

        if (IsNumber(left) && IsNumber(right))
        {
            return Convert.ToDouble(left, CultureInfo.InvariantCulture)
                .Equals(Convert.ToDouble(right, CultureInfo.InvariantCulture));
        }

        if (left is IList leftItems && right is IList rightItems)
        {
            if (leftItems.Count != rightItems.Count)
            {
                return false;
            }

            for (int index = 0; index < leftItems.Count; index++)
            {
                if (!TomlValuesEqual(leftItems[index], rightItems[index]))
                {
                    return false;
                }
            }

            return true;
        }

        return Equals(left, right);
    }

    private static bool IsNumber(object value)
        => value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;

    private static void RemoveTomlValue(TomlTable config, string fullKey)
    {
        string[] segments = fullKey.Split('.');
        TomlTable current = config;
        for (int index = 0; index < segments.Length - 1; index++)
        {
            if (!current.TryGetValue(segments[index], out object? child) || child is not TomlTable childTable)
            {
                return;
            }

            current = childTable;
        }

        current.Remove(segments[^1]);
    }

    private static object? GetTomlValue(TomlTable config, string fullKey)
    {
        string[] segments = fullKey.Split('.');
        TomlTable current = config;
        for (int index = 0; index < segments.Length - 1; index++)
        {
            if (!current.TryGetValue(segments[index], out object? child) || child is not TomlTable childTable)
            {
                return null;
            }

            current = childTable;
        }

        return current.TryGetValue(segments[^1], out object? value) ? value : null;
    }

    private static void SetTomlValue(TomlTable config, string fullKey, object value)
    {
        string[] segments = fullKey.Split('.');
        if (segments.Length < 2 || segments.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException($"Config key '{fullKey}' must be a dotted TOML key.", nameof(fullKey));
        }

        TomlTable current = config;
        for (int index = 0; index < segments.Length - 1; index++)
        {
            if (!current.TryGetValue(segments[index], out object? child) || child is not TomlTable childTable)
            {
                childTable = new TomlTable();
                current[segments[index]] = childTable;
            }

            current = childTable;
        }

        current[segments[^1]] = value;
    }

    private static bool PathsEqual(string first, string second)
        => string.Equals(
            Path.GetFullPath(first),
            Path.GetFullPath(second),
            StringComparison.OrdinalIgnoreCase);
}

// --- Playtime data model ---
public class PlaytimeEntry
{
    public DateTime? LastPlayed { get; set; }
    public TimeSpan TimePlayed { get; set; }
}