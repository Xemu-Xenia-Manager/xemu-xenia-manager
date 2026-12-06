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
    private const int EepromSize = 256;

    public static string InstallDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Xemu-Xenia-manager", "xemu");

    private static string VersionFilePath => Path.Combine(InstallDir, VersionFileName);
    private static string ConfigPath => Path.Combine(InstallDir, "xemu.toml");
    private static string PerGameDir => Path.Combine(InstallDir, "per-game");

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
    public Task<List<GameEntry>> ScanLibraryAsync(string folder)
    {
        var games = new List<GameEntry>();
        var extensions = new[] { ".iso", ".xiso", ".xbox" };

        if (!Directory.Exists(folder)) return Task.FromResult(games);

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

        return Task.FromResult(games);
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
                    new() { Key = "eeprom_path", DisplayName = "EEPROM", Type = "string",
                            Default = Path.Combine(InstallDir, "eeprom.bin") },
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

        Dictionary<string, object> values = new Dictionary<string, object>(settings);
        const string eepromKey = "sys.files.eeprom_path";
        if (!values.TryGetValue(eepromKey, out object? eepromValue)
            || string.IsNullOrWhiteSpace(eepromValue?.ToString()))
        {
            Dictionary<string, object>? existing = await ReadGlobalConfigAsync();
            values[eepromKey] = existing != null
                                && existing.TryGetValue(eepromKey, out object? existingEeprom)
                                && !string.IsNullOrWhiteSpace(existingEeprom?.ToString())
                ? existingEeprom
                : Path.Combine(InstallDir, "eeprom.bin");
        }

        var sections = new Dictionary<string, List<(string key, object value)>>();
        foreach (var (fullKey, value) in values)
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

        // Pull in global sys.files paths so per-game config is self-contained
        EnsureEepromPathInConfig(ConfigPath, Path.Combine(InstallDir, "eeprom.bin"));
        Dictionary<string, object>? globalConfig = await ReadGlobalConfigAsync();
        Dictionary<string, object> existingPerGame = await ReadPerGameConfigAsync(game);
        if (File.Exists(ConfigPath))
        {
            if (globalConfig != null)
            {
                var fileKeys = new[]
                {
                    "sys.files.bootrom_path",
                    "sys.files.flashrom_path",
                    "sys.files.eeprom_path",
                    "sys.files.hdd_path"
                };
                foreach (var key in fileKeys)
                {
                    bool missingValue = !settings.TryGetValue(key, out object? settingValue)
                                        || string.IsNullOrWhiteSpace(settingValue?.ToString());
                    if (missingValue
                        && key == "sys.files.eeprom_path"
                        && existingPerGame.TryGetValue(key, out object? existingValue)
                        && !string.IsNullOrWhiteSpace(existingValue?.ToString()))
                    {
                        settings[key] = existingValue;
                    }
                    else if (missingValue
                             && globalConfig.TryGetValue(key, out object? val)
                             && val != null
                             && !string.IsNullOrEmpty(val.ToString()))
                    {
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
        EnsureEepromPathInConfig(PerGamePath(game.Id), Path.Combine(InstallDir, "eeprom.bin"));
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

    // --- Launch ---
    public async Task LaunchGameAsync(GameEntry game, Dictionary<string, object>? perGameSettings = null)
    {
        EnsureEepromFile(InstallDir, GetRoamingEepromPath());
        EnsureEepromPathInConfig(ConfigPath, Path.Combine(InstallDir, "eeprom.bin"));
        Dictionary<string, object>? globalSettings = await ReadGlobalConfigAsync();
        string globalEepromPath = globalSettings != null
                                  && globalSettings.TryGetValue("sys.files.eeprom_path", out object? configuredEeprom)
                                  && !string.IsNullOrWhiteSpace(configuredEeprom?.ToString())
            ? configuredEeprom.ToString()!
            : Path.Combine(InstallDir, "eeprom.bin");

        var psi = new ProcessStartInfo(GetExecutablePath())
        {
            UseShellExecute = true
        };

        var perGamePath = PerGamePath(game.Id);

        if (File.Exists(perGamePath))
        {
            var content = File.ReadAllText(perGamePath);
            if (content.Trim().Length > 0)
            {
                EnsureEepromPathInConfig(perGamePath, globalEepromPath);
                psi.ArgumentList.Add("-config_path");
                psi.ArgumentList.Add(perGamePath);
            }
        }

        psi.ArgumentList.Add("-dvd_path");
        psi.ArgumentList.Add(game.FilePath);

        Process.Start(psi);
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

        ExtractArchivePreservingEeprom(zipPath, InstallDir, GetRoamingEepromPath());
        EnsureEepromPathInConfig(ConfigPath, Path.Combine(InstallDir, "eeprom.bin"));
        File.WriteAllText(VersionFilePath, version);
        File.Delete(zipPath);
    }

    internal static void ExtractArchivePreservingEeprom(
        string archivePath,
        string installDir,
        string roamingEepromPath)
    {
        Directory.CreateDirectory(installDir);
        string destinationPath = Path.Combine(installDir, "eeprom.bin");
        byte[]? existingEeprom = IsValidEepromFile(destinationPath)
            ? File.ReadAllBytes(destinationPath)
            : null;

        try
        {
            ZipFile.ExtractToDirectory(archivePath, installDir, overwriteFiles: true);
        }
        finally
        {
            if (existingEeprom != null)
            {
                WriteEepromAtomically(destinationPath, existingEeprom);
            }
            else if (File.Exists(destinationPath))
            {
                File.Delete(destinationPath);
            }
        }

        EnsureEepromFile(installDir, roamingEepromPath);
    }

    internal static void EnsureEepromFile(string installDir, string roamingEepromPath)
    {
        Directory.CreateDirectory(installDir);
        string destinationPath = Path.Combine(installDir, "eeprom.bin");
        if (IsValidEepromFile(destinationPath))
        {
            return;
        }

        string? sourcePath = !PathsEqual(roamingEepromPath, destinationPath)
                             && IsValidEepromFile(roamingEepromPath)
            ? roamingEepromPath
            : null;
        if (sourcePath == null)
        {
            if (File.Exists(destinationPath))
            {
                File.Delete(destinationPath);
            }

            return;
        }

        WriteEepromAtomically(destinationPath, File.ReadAllBytes(sourcePath));
    }

    internal static void EnsureEepromPathInConfig(string configPath, string defaultPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
        string content = File.Exists(configPath) ? File.ReadAllText(configPath) : string.Empty;
        string newline = content.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : Environment.NewLine;
        string[] lines = content.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        int systemFilesSection = -1;
        int sectionEnd = lines.Length;
        bool inSystemFilesSection = false;

        for (int index = 0; index < lines.Length; index++)
        {
            string trimmed = lines[index].Trim();
            if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
            {
                if (inSystemFilesSection)
                {
                    sectionEnd = index;
                    break;
                }

                inSystemFilesSection = string.Equals(trimmed, "[sys.files]", StringComparison.Ordinal);
                if (inSystemFilesSection)
                {
                    systemFilesSection = index;
                }

                continue;
            }

            if (!inSystemFilesSection)
            {
                continue;
            }

            int equalsIndex = trimmed.IndexOf('=');
            if (equalsIndex <= 0
                || !string.Equals(trimmed[..equalsIndex].Trim(), "eeprom_path", StringComparison.Ordinal))
            {
                continue;
            }

            string value = TrimTomlComment(trimmed[(equalsIndex + 1)..]).Trim();
            if (value.Length > 0
                && !value.StartsWith("\"\"", StringComparison.Ordinal)
                && !value.StartsWith("''", StringComparison.Ordinal))
            {
                return;
            }

            lines[index] = $"eeprom_path = {System.Text.Json.JsonSerializer.Serialize(defaultPath)}";
            File.WriteAllText(configPath, string.Join(newline, lines));
            return;
        }

        List<string> updated = lines.ToList();
        string eepromSetting = $"eeprom_path = {System.Text.Json.JsonSerializer.Serialize(defaultPath)}";
        if (systemFilesSection >= 0)
        {
            updated.Insert(sectionEnd, eepromSetting);
        }
        else
        {
            if (updated.Count > 0 && !string.IsNullOrWhiteSpace(updated[^1]))
            {
                updated.Add(string.Empty);
            }

            updated.Add("[sys.files]");
            updated.Add(eepromSetting);
        }

        File.WriteAllText(configPath, string.Join(newline, updated));
    }

    private static bool IsValidEepromFile(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        if (new FileInfo(path).Length != EepromSize)
        {
            return false;
        }

        byte[] contents = File.ReadAllBytes(path);
        return contents.Any(value => value != 0);
    }

    private static string TrimTomlComment(string value)
    {
        char quote = '\0';
        bool escaped = false;
        for (int index = 0; index < value.Length; index++)
        {
            char current = value[index];
            if (quote == '"' && escaped)
            {
                escaped = false;
                continue;
            }

            if (quote == '"' && current == '\\')
            {
                escaped = true;
                continue;
            }

            if (quote != '\0')
            {
                if (current == quote)
                {
                    quote = '\0';
                }

                continue;
            }

            if (current == '"' || current == '\'')
            {
                quote = current;
            }
            else if (current == '#')
            {
                return value[..index];
            }
        }

        return value;
    }

    private static bool PathsEqual(string first, string second)
        => string.Equals(
            Path.GetFullPath(first),
            Path.GetFullPath(second),
            StringComparison.OrdinalIgnoreCase);

    private static void WriteEepromAtomically(string destinationPath, byte[] contents)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        string temporaryPath = Path.Combine(
            Path.GetDirectoryName(destinationPath)!,
            $".eeprom.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(temporaryPath, contents);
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

    private static string GetRoamingEepromPath()
        => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "xemu", "xemu", "eeprom.bin");

    private static string SanitizeId(string id)
        => string.Join("_", id.Split(Path.GetInvalidFileNameChars()));
}