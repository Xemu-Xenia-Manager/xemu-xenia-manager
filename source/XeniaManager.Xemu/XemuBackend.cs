using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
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
        show_welcome = true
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
        "bootrom_path",
        "flashrom_path",
        "eeprom_path",
        "hdd_path",
        "dvd_path"
    };

    public static string InstallDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Xemu-Xenia-manager", "xemu");

    private readonly string _installDir;

    private static string VersionFilePath => Path.Combine(InstallDir, VersionFileName);
    private string ConfigPath => Path.Combine(_installDir, "xemu.toml");
    private string PerGameDir => Path.Combine(_installDir, "per-game");
    private string RuntimeConfigDir => Path.Combine(_installDir, "runtime-configs");
    private static string PlaytimePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Xemu-Xenia-manager", "playtime.json");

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

    public string Name => "xemu";
    public string DisplayName => "Xemu (Original Xbox)";
    public bool RequiresSetup => true;

    public string GetExecutablePath()
        => Path.Combine(_installDir, "xemu.exe");

    public Task<bool> IsInstalledAsync()
        => Task.FromResult(File.Exists(GetExecutablePath()));

    public async Task InstallAsync(string targetPath)
    {
        var (downloadUrl, version) = await GetLatestReleaseAsync();
        await DownloadAndExtractAsync(downloadUrl, version);
    }

    public async Task UpdateAsync()
    {
        var (downloadUrl, latestVersion) = await GetLatestReleaseAsync();
        var installedVersion = GetInstalledVersion();

        if (installedVersion == latestVersion)
            return;

        await DownloadAndExtractAsync(downloadUrl, latestVersion);
    }

    public async Task<bool> IsUpdateAvailableAsync()
    {
        try
        {
            var (_, latestVersion) = await GetLatestReleaseAsync();
            var installedVersion = GetInstalledVersion();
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
                return File.ReadAllText(VersionFilePath).Trim();
        }
        catch { }
        return null;
    }

    // --- Library scanning ---
    public async Task<List<GameEntry>> ScanLibraryAsync(string folder)
    {
        var games = new List<GameEntry>();
        var extensions = new[] { ".iso", ".xiso" };

        if (!Directory.Exists(folder)) return games;

        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            if (!extensions.Contains(Path.GetExtension(file).ToLower())) continue;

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
        var data = await LoadPlaytimeAsync();
        foreach (var game in games)
        {
            if (data.TryGetValue(game.Name, out var entry))
            {
                game.LastPlayed = entry.LastPlayed;
                game.TimePlayed = entry.TimePlayed;
            }
        }
    }

    private async Task<Dictionary<string, PlaytimeEntry>> LoadPlaytimeAsync()
    {
        try
        {
            if (File.Exists(PlaytimePath))
            {
                var json = await File.ReadAllTextAsync(PlaytimePath);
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
            var dir = Path.GetDirectoryName(PlaytimePath);
            if (dir != null) Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(PlaytimePath, json);
        }
        catch { }
    }

    // --- Config schema ---
    public ConfigSchema GetConfigSchema() => new()
    {
        Sections = new List<ConfigSection>
        {
            new()
            {
                Key = "display",
                DisplayName = "Display",
                Fields = new List<ConfigField>
                {
                    new()
                    {
                        Key = "renderer",
                        DisplayName = "Renderer",
                        Type = "enum",
                        EnumValues = new() { "OPENGL", "VULKAN", "NULL" },
                        Default = "OPENGL"
                    }
                }
            },
            new()
            {
                Key = "display.window",
                DisplayName = "Display",
                Fields = new List<ConfigField>
                {
                    new() { Key = "startup_size", DisplayName = "Resolution", Type = "enum",
                            EnumValues = new() { "last_used", "640x480", "720x480", "1280x720", "1280x800",
                                "1280x960", "1920x1080", "2560x1440", "2560x1600", "2560x1920", "3840x2160" },
                            Default = "1280x960" },
                    new() { Key = "fullscreen_on_startup", DisplayName = "Fullscreen", Type = "bool", Default = false },
                    new() { Key = "vsync", DisplayName = "VSync", Type = "bool", Default = true },
                    new() { Key = "fullscreen_exclusive", DisplayName = "Exclusive Fullscreen", Type = "bool", Default = false }
                }
            },
            new()
            {
                Key = "sys.files",
                DisplayName = "System Files",
                Fields = new List<ConfigField>
                {
                    new() { Key = "bootrom_path", DisplayName = "MCPX Boot ROM", Type = "string" },
                    new() { Key = "flashrom_path", DisplayName = "BIOS", Type = "string" },
                    new() { Key = "hdd_path", DisplayName = "HDD Image", Type = "string" },
                    new()
                    {
                        Key = "eeprom_path",
                        DisplayName = "EEPROM",
                        Type = "string",
                        Default = Path.Combine(_installDir, "eeprom.bin")
                    }
                }
            },
            new()
            {
                Key = "perf",
                DisplayName = "Performance",
                Fields = new List<ConfigField>
                {
                    new() { Key = "hard_fpu", DisplayName = "Hard FPU", Type = "bool", Default = true },
                    new() { Key = "cache_shaders", DisplayName = "Cache Shaders", Type = "bool", Default = true }
                }
            }
        }
    };

    // --- Global config ---
    public async Task<Dictionary<string, object>?> ReadGlobalConfigAsync()
    {
        TomlTable config = await LoadGlobalConfigAsync();
        var settings = FlattenToml(config);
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
    private string PerGamePath(string gameId)
        => Path.Combine(PerGameDir, $"{SanitizeId(gameId)}.toml");

    public async Task WritePerGameConfigAsync(GameEntry game, Dictionary<string, object> settings)
    {
        Directory.CreateDirectory(PerGameDir);

        TomlTable config = await LoadGlobalConfigAsync();
        string path = PerGamePath(game.Id);
        if (File.Exists(path))
        {
            MergeToml(config, Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(path)));
        }

        ApplySettings(config, settings);
        EnsureSystemFileEntries(config);
        NormalizeKnownTypes(config);
        await WriteTomlAtomicallyAsync(path, config);
    }

    public async Task<Dictionary<string, object>> ReadPerGameConfigAsync(GameEntry game)
    {
        var path = PerGamePath(game.Id);
        if (!File.Exists(path))
            return new Dictionary<string, object>();

        return FlattenToml(Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(path)));
    }

    // --- Launch (with playtime tracking) ---
    public async Task LaunchGameAsync(GameEntry game, Dictionary<string, object>? perGameSettings = null)
    {
        var launchConfig = await PrepareLaunchConfigAsync(game);
        var psi = CreateLaunchStartInfo(game, launchConfig.RuntimeConfigPath);
        var startTime = DateTime.Now;
        bool processStarted = false;
        bool runtimeConfigMerged = false;
        try
        {
            using var process = Process.Start(psi);
            if (process == null) return;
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
                File.Delete(launchConfig.RuntimeConfigPath);
        }

        var elapsed = DateTime.Now - startTime;

        // Save playtime
        var data = await LoadPlaytimeAsync();
        if (data.TryGetValue(game.Name, out var entry))
        {
            entry.TimePlayed += elapsed;
            entry.LastPlayed = startTime;
        }
        else
        {
            data[game.Name] = new PlaytimeEntry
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
        var launchConfig = await PrepareLaunchConfigAsync(game);
        return CreateLaunchStartInfo(game, launchConfig.RuntimeConfigPath);
    }

    private async Task<(string RuntimeConfigPath, string PersistentConfigPath)> PrepareLaunchConfigAsync(GameEntry game)
    {
        Directory.CreateDirectory(_installDir);
        TomlTable config = await LoadGlobalConfigAsync();
        string persistentConfigPath = ConfigPath;
        string perGamePath = PerGamePath(game.Id);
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
        var psi = new ProcessStartInfo(GetExecutablePath())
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
        => Task.FromResult(new SetupCheckResult { Complete = File.Exists(GetExecutablePath()) });

    // --- Private helpers ---
    private static async Task<(string url, string version)> GetLatestReleaseAsync()
    {
        using var client = new HttpClient();
        client.DefaultRequestHeaders.Add("User-Agent", "XemuXeniaManager");

        var json = await client.GetStringAsync(GitHubApiUrl);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        string version = root.GetProperty("tag_name").GetString()?.TrimStart('v') ?? "unknown";

        var assets = root.GetProperty("assets");
        foreach (var asset in assets.EnumerateArray())
        {
            var name = asset.GetProperty("name").GetString();
            if (name == AssetName)
            {
                string url = asset.GetProperty("browser_download_url").GetString()!;
                return (url, version);
            }
        }

        throw new Exception($"Asset '{AssetName}' not found in latest release");
    }

    private static async Task DownloadAndExtractAsync(string downloadUrl, string version)
    {
        using var client = new HttpClient();
        client.DefaultRequestHeaders.Add("User-Agent", "XemuXeniaManager");

        var zipPath = Path.Combine(Path.GetTempPath(), $"xemu-{version}.zip");
        var bytes = await client.GetByteArrayAsync(downloadUrl);
        await File.WriteAllBytesAsync(zipPath, bytes);

        Directory.CreateDirectory(InstallDir);
        ZipFile.ExtractToDirectory(zipPath, InstallDir, overwriteFiles: true);
        EnsureEepromFile(InstallDir, GetRoamingEepromPath(), GetBundledEepromPath());
        File.WriteAllText(VersionFilePath, version);
        File.Delete(zipPath);
    }

    internal static void EnsureEepromFile(string installDir, string roamingEepromPath, string bundledEepromPath)
    {
        Directory.CreateDirectory(installDir);
        string destinationPath = Path.Combine(installDir, "eeprom.bin");
        if (IsValidEepromFile(destinationPath))
            return;

        string? sourcePath = new[] { roamingEepromPath, bundledEepromPath }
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
            File.Move(temporaryPath, destinationPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private static bool IsValidEepromFile(string path)
    {
        if (!File.Exists(path))
            return false;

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

    private async Task<TomlTable> LoadGlobalConfigAsync()
    {
        var config = Toml.ToModel<TomlTable>(DefaultConfigToml);
        string? profileEepromPath = null;

        foreach (string profilePath in _profilePaths)
        {
            if (!File.Exists(profilePath))
                continue;

            var profile = Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(profilePath));
            MergeToml(config, profile);
            profileEepromPath = GetTomlValue(config, "sys.files.eeprom_path")?.ToString();
        }

        if (File.Exists(ConfigPath))
        {
            var managerConfig = Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(ConfigPath));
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

        return new[] { backupPath, roamingPath }
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    internal async Task PersistExitedConfigAsync(string runtimeConfigPath, string persistentConfigPath)
    {
        TomlTable config = await LoadGlobalConfigAsync();
        if (!PathsEqual(persistentConfigPath, ConfigPath) && File.Exists(persistentConfigPath))
        {
            MergeToml(config, Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(persistentConfigPath)));
        }

        object? configuredDvdPath = GetTomlValue(config, "sys.files.dvd_path");
        TomlTable runtimeConfig = Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(runtimeConfigPath));
        MergeToml(config, runtimeConfig);
        if (configuredDvdPath != null)
            SetTomlValue(config, "sys.files.dvd_path", configuredDvdPath);

        EnsureSystemFileEntries(config);
        NormalizeKnownTypes(config);
        await WriteTomlAtomicallyAsync(persistentConfigPath, config);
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
            File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    private static string SerializeConfigToml(TomlTable config)
    {
        RemoveUnrequestedDisplaySettings(config);
        string[] lines = Toml.FromModel(config).Split('\n');
        if (GetTomlValue(config, "sys.files") is not TomlTable files)
            return string.Join("\n", lines);

        bool inSystemFiles = false;
        for (int index = 0; index < lines.Length; index++)
        {
            string line = lines[index];
            string trimmedLine = line.Trim();
            if (trimmedLine.StartsWith("[", StringComparison.Ordinal))
                inSystemFiles = string.Equals(trimmedLine, "[sys.files]", StringComparison.Ordinal);

            if (!inSystemFiles)
                continue;

            foreach (string key in SystemFileKeys)
            {
                if (!files.TryGetValue(key, out var value)
                    || value is not string pathValue
                    || !CanWriteTomlLiteralString(pathValue))
                {
                    continue;
                }

                string assignment = $"{key} = ";
                if (!trimmedLine.StartsWith(assignment, StringComparison.Ordinal))
                    continue;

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
        if (config.TryGetValue("display", out var displayValue) && displayValue is TomlTable display)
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
        if (!config.TryGetValue("sys", out var sysValue))
        {
            sysValue = new TomlTable();
            config["sys"] = sysValue;
        }

        if (sysValue is not TomlTable sys)
        {
            throw new InvalidDataException("The Xemu TOML 'sys' value must be a table.");
        }

        if (!sys.TryGetValue("files", out var filesValue))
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
                if (!files.TryGetValue(key, out var eepromValue)
                    || eepromValue == null
                    || eepromValue is string eepromPath && string.IsNullOrWhiteSpace(eepromPath))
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
        foreach (var entry in source)
        {
            if (entry.Value is TomlTable sourceTable)
            {
                if (!destination.TryGetValue(entry.Key, out var existing)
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
                    && destination.TryGetValue(entry.Key, out var existingArray)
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
            SetTomlValue(config, "sys.mem_limit", Convert.ToString(memoryLimit, CultureInfo.InvariantCulture)!);

        object? volumeLimit = GetTomlValue(config, "audio.volume_limit");
        if (volumeLimit is string volumeText
            && double.TryParse(volumeText, NumberStyles.Float, CultureInfo.InvariantCulture, out double volume))
        {
            SetTomlValue(config, "audio.volume_limit", volume);
        }
    }

    private static Dictionary<string, object> FlattenToml(TomlTable table, string prefix = "")
    {
        var result = new Dictionary<string, object>();
        foreach (var entry in table)
        {
            string key = prefix.Length == 0 ? entry.Key : $"{prefix}.{entry.Key}";
            if (entry.Value is TomlTable nestedTable)
            {
                foreach (var nestedEntry in FlattenToml(nestedTable, key))
                    result[nestedEntry.Key] = nestedEntry.Value;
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
        foreach (var (fullKey, value) in settings)
        {
            if (value is null)
                throw new ArgumentException($"Config value for '{fullKey}' cannot be null.", nameof(settings));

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

    private static object? GetTomlValue(TomlTable config, string fullKey)
    {
        string[] segments = fullKey.Split('.');
        TomlTable current = config;
        for (int index = 0; index < segments.Length - 1; index++)
        {
            if (!current.TryGetValue(segments[index], out var child) || child is not TomlTable childTable)
                return null;

            current = childTable;
        }

        return current.TryGetValue(segments[^1], out var value) ? value : null;
    }

    private static void SetTomlValue(TomlTable config, string fullKey, object value)
    {
        string[] segments = fullKey.Split('.');
        if (segments.Length < 2 || segments.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException($"Config key '{fullKey}' must be a dotted TOML key.", nameof(fullKey));

        TomlTable current = config;
        for (int index = 0; index < segments.Length - 1; index++)
        {
            if (!current.TryGetValue(segments[index], out var child) || child is not TomlTable childTable)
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