namespace XeniaManager.Xemu;

public interface IEmulatorBackend
{
    string Name { get; }
    string DisplayName { get; }
    bool RequiresSetup { get; }

    Task<bool> IsInstalledAsync();
    Task InstallAsync(string targetPath);
    Task UpdateAsync();
    string GetExecutablePath();

    Task<List<GameEntry>> ScanLibraryAsync(string folder);

    ConfigSchema GetConfigSchema();
	Task<Dictionary<string, object>?> ReadGlobalConfigAsync();
    Task WriteGlobalConfigAsync(Dictionary<string, object> settings);
    Task WritePerGameConfigAsync(GameEntry game, Dictionary<string, object> settings);
    Task<Dictionary<string, object>> ReadPerGameConfigAsync(GameEntry game);

    Task LaunchGameAsync(GameEntry game, Dictionary<string, object>? perGameSettings = null);

    Task<SetupCheckResult> GetSetupStatusAsync();
}