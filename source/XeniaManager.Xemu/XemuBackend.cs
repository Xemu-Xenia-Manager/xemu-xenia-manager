using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace XeniaManager.Xemu;

public class XemuBackend : IEmulatorBackend
{
    private const string GitHubApiUrl = "https://api.github.com/repos/xemu-project/xemu/releases/latest";
    private const string AssetName = "xemu-win-x86_64-release.zip";
    private const string VersionFileName = "installed_version.txt";

    public static string InstallDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Xemu-Xenia-manager", "xemu");

    private static string VersionFilePath => Path.Combine(InstallDir, VersionFileName);
    private static string ConfigPath => Path.Combine(InstallDir, "xemu.toml");
    private static string PerGameDir => Path.Combine(InstallDir, "per-game");
    private static string PlaytimePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Xemu-Xenia-manager", "playtime.json");

    public string Name => "xemu";
    public string DisplayName => "Xemu (Original Xbox)";
    public bool RequiresSetup => true;

    public string GetExecutablePath()
        => Path.Combine(InstallDir, "xemu.exe");

    public Task<bool> IsInstalledAsync()
        => Task.FromResult(File.Exists(GetExecutablePath()));

    public async Task InstallAsync(string targetPath)
    {
        var (downloadUrl, version) = await GetLatestReleaseAsync();
        await DownloadAndExtractAsync(downloadUrl, version);
        await CacheEepromAsync();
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
        var extensions = new[] { ".iso", ".xiso", ".xbox" };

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
    public Task<Dictionary<string, object>?> ReadGlobalConfigAsync()
    {
        if (!File.Exists(ConfigPath))
            return Task.FromResult<Dictionary<string, object>?>(null);

        var toml = File.ReadAllText(ConfigPath);
        var result = new Dictionary<string, object>();

        string? currentSection = null;
        foreach (var line in toml.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
            {
                currentSection = trimmed.Trim('[', ']').Trim();
                continue;
            }
            if (trimmed.Contains('=') && currentSection != null)
            {
                var parts = trimmed.Split('=', 2);
                var key = parts[0].Trim();
                var rawValue = parts[1].Trim();

                object value;
                if (rawValue == "true") value = true;
                else if (rawValue == "false") value = false;
                else if (int.TryParse(rawValue, out var i)) value = i;
                else if (float.TryParse(rawValue, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f)) value = f;
                else if (rawValue.StartsWith("'") && rawValue.EndsWith("'") && rawValue.Length >= 2)
                    value = rawValue[1..^1];
                else if (rawValue.StartsWith("\"") && rawValue.EndsWith("\"") && rawValue.Length >= 2)
                    value = rawValue[1..^1];
                else
                    value = rawValue;

                result[$"{currentSection}.{key}"] = value;
            }
        }

        return Task.FromResult<Dictionary<string, object>?>(result);
    }

    public async Task WriteGlobalConfigAsync(Dictionary<string, object> settings)
    {
        Directory.CreateDirectory(InstallDir);

        var sections = new Dictionary<string, List<(string key, object value)>>();
        foreach (var (fullKey, value) in settings)
        {
            int lastDot = fullKey.LastIndexOf('.');
            if (lastDot <= 0) continue;

            var section = fullKey[..lastDot];
            var key = fullKey[(lastDot + 1)..];

            if (!sections.ContainsKey(section))
                sections[section] = new List<(string, object)>();
            sections[section].Add((key, value));
        }

        var sb = new System.Text.StringBuilder();
        foreach (var (section, pairs) in sections)
        {
            sb.AppendLine($"[{section}]");
            foreach (var (key, value) in pairs)
            {
                var formatted = value is bool b ? (b ? "true" : "false")
                    : value is int i ? i.ToString()
                    : value is float f ? f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                    : value is double d ? d.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                    : $"'{value.ToString()?.Replace("'", "''")}'";
                sb.AppendLine($"{key} = {formatted}");
            }
            sb.AppendLine();
        }

        await File.WriteAllTextAsync(ConfigPath, sb.ToString());
    }

    // --- Per-game config ---
    private static string PerGamePath(string gameId)
        => Path.Combine(PerGameDir, $"{SanitizeId(gameId)}.toml");

    public async Task WritePerGameConfigAsync(GameEntry game, Dictionary<string, object> settings)
    {
        Directory.CreateDirectory(PerGameDir);

        if (File.Exists(ConfigPath))
        {
            var globalConfig = ReadGlobalConfigAsync().Result;
            if (globalConfig != null)
            {
                var fileKeys = new[] { "sys.files.bootrom_path", "sys.files.flashrom_path", "sys.files.hdd_path" };
                foreach (var key in fileKeys)
                {
                    if (globalConfig.TryGetValue(key, out var val) && val != null && !string.IsNullOrEmpty(val.ToString()))
                    {
                        if (!settings.ContainsKey(key))
                            settings[key] = val;
                    }
                }
            }
        }

        var sections = new Dictionary<string, List<(string key, object value)>>();
        foreach (var (fullKey, value) in settings)
        {
            int lastDot = fullKey.LastIndexOf('.');
            if (lastDot <= 0) continue;

            var section = fullKey[..lastDot];
            var key = fullKey[(lastDot + 1)..];

            if (!sections.ContainsKey(section))
                sections[section] = new List<(string, object)>();
            sections[section].Add((key, value));
        }

        var sb = new System.Text.StringBuilder();
        foreach (var (section, pairs) in sections)
        {
            sb.AppendLine($"[{section}]");
            foreach (var (key, value) in pairs)
            {
                var formatted = value is bool b ? (b ? "true" : "false")
                    : value is int i ? i.ToString()
                    : value is float f ? f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                    : value is double d ? d.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                    : $"'{value.ToString()?.Replace("'", "''")}'";
                sb.AppendLine($"{key} = {formatted}");
            }
            sb.AppendLine();
        }

        await File.WriteAllTextAsync(PerGamePath(game.Id), sb.ToString());
    }

    public Task<Dictionary<string, object>> ReadPerGameConfigAsync(GameEntry game)
    {
        var path = PerGamePath(game.Id);
        var result = new Dictionary<string, object>();

        if (!File.Exists(path))
            return Task.FromResult(result);

        var toml = File.ReadAllText(path);
        string? currentSection = null;

        foreach (var line in toml.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
            {
                currentSection = trimmed.Trim('[', ']').Trim();
                continue;
            }
            if (trimmed.Contains('=') && currentSection != null)
            {
                var parts = trimmed.Split('=', 2);
                var key = parts[0].Trim();
                var rawValue = parts[1].Trim();

                object value;
                if (rawValue == "true") value = true;
                else if (rawValue == "false") value = false;
                else if (int.TryParse(rawValue, out var i)) value = i;
                else if (float.TryParse(rawValue, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f)) value = f;
                else if (rawValue.StartsWith("'") && rawValue.EndsWith("'") && rawValue.Length >= 2)
                    value = rawValue[1..^1];
                else if (rawValue.StartsWith("\"") && rawValue.EndsWith("\"") && rawValue.Length >= 2)
                    value = rawValue[1..^1];
                else
                    value = rawValue;

                result[$"{currentSection}.{key}"] = value;
            }
        }

        return Task.FromResult(result);
    }

    // --- Launch (with playtime tracking) ---
    public async Task LaunchGameAsync(GameEntry game, Dictionary<string, object>? perGameSettings = null)
    {
        var psi = new ProcessStartInfo(GetExecutablePath())
        {
            UseShellExecute = false,
            CreateNoWindow = false
        };

        var perGamePath = PerGamePath(game.Id);

        if (File.Exists(perGamePath))
        {
            var content = File.ReadAllText(perGamePath);
            if (content.Trim().Length > 0)
            {
                psi.ArgumentList.Add("-config_path");
                psi.ArgumentList.Add(perGamePath);
            }
        }

        psi.ArgumentList.Add("-dvd_path");
        psi.ArgumentList.Add(game.FilePath);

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
            var eepromSource = Path.Combine(AppContext.BaseDirectory, "assets", "eeprom.bin");
            if (File.Exists(eepromSource))
                File.Copy(eepromSource, eepromDest);
            else
                File.WriteAllBytes(eepromDest, new byte[256]);
        }
    }

    private static async Task CacheEepromAsync()
    {
        var flagPath = Path.Combine(InstallDir, "eeprom_cached.flag");
        if (File.Exists(flagPath)) return;

        var xemuPath = Path.Combine(InstallDir, "xemu.exe");
        if (!File.Exists(xemuPath)) return;

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = xemuPath,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process == null) return;

            await Task.Delay(5000);

            if (!process.HasExited)
            {
                process.Kill();
                process.WaitForExit();
            }
        }
        catch { }

        File.WriteAllText(flagPath, DateTime.Now.ToString("o"));
    }

    private static string SanitizeId(string id)
        => string.Join("_", id.Split(Path.GetInvalidFileNameChars()));
}

// --- Playtime data model ---
public class PlaytimeEntry
{
    public DateTime? LastPlayed { get; set; }
    public TimeSpan TimePlayed { get; set; }
}