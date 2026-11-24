using System.Diagnostics;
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

    public static string InstallDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Xemu-Xenia-manager", "xemu");

    private readonly string _installDir;

    private static string VersionFilePath => Path.Combine(InstallDir, VersionFileName);
    private string ConfigPath => Path.Combine(_installDir, "xemu.toml");
    private string PerGameDir => Path.Combine(_installDir, "per-game");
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
                Key = "display.window",
                DisplayName = "Display",
                Fields = new List<ConfigField>
                {
                    new() { Key = "startup_size", DisplayName = "Resolution", Type = "enum",
                            EnumValues = new() { "640x480", "1280x960", "1920x1080", "2560x1440" },
                            Default = "1280x960" },
                    new() { Key = "fullscreen_on_startup", DisplayName = "Fullscreen", Type = "bool", Default = false },
                    new() { Key = "vsync", DisplayName = "VSync", Type = "bool", Default = true }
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
                    new() { Key = "hdd_path", DisplayName = "HDD Image", Type = "string" }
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
        await File.WriteAllTextAsync(ConfigPath, Toml.FromModel(config));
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
        await File.WriteAllTextAsync(path, Toml.FromModel(config));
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
        var psi = await BuildLaunchStartInfoAsync(game);
        var startTime = DateTime.Now;
        var process = Process.Start(psi);
        if (process == null) return;

        await process.WaitForExitAsync();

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
        var perGamePath = PerGamePath(game.Id);
        Directory.CreateDirectory(_installDir);
        TomlTable globalConfig = await LoadGlobalConfigAsync();
        await File.WriteAllTextAsync(ConfigPath, Toml.FromModel(globalConfig));

        var configPath = File.Exists(perGamePath) && new FileInfo(perGamePath).Length > 0
            ? await EnsurePerGameConfigAsync(perGamePath, globalConfig)
            : ConfigPath;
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
        File.WriteAllText(VersionFilePath, version);
        File.Delete(zipPath);

        var eepromDest = Path.Combine(InstallDir, "eeprom.bin");
		if (!File.Exists(eepromDest))
		{
			File.WriteAllBytes(eepromDest, new byte[256]);
		}
    }

    private static string SanitizeId(string id)
        => string.Join("_", id.Split(Path.GetInvalidFileNameChars()));

    private async Task<TomlTable> LoadGlobalConfigAsync()
    {
        var config = new TomlTable();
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

    private async Task<string> EnsurePerGameConfigAsync(string path, TomlTable globalConfig)
    {
        var config = Toml.ToModel<TomlTable>(Toml.FromModel(globalConfig));
        var perGameConfig = Toml.ToModel<TomlTable>(await File.ReadAllTextAsync(path));
        MergeToml(config, perGameConfig);
        await File.WriteAllTextAsync(path, Toml.FromModel(config));
        return path;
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
                destination[entry.Key] = entry.Value;
            }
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