namespace XeniaManager.Xemu;

public interface IEmulatorBackend
{
    string Name { get; }
    string DisplayName { get; }
    bool RequiresSetup { get; }

    Task<bool> IsInstalledAsync();
    Task InstallAsync();
    Task UpdateAsync();
    string GetExecutablePath();

    Task<List<GameEntry>> ScanLibraryAsync(string folder);

    ConfigSchema GetConfigSchema();
    Dictionary<string, object> GetDefaultConfig();
    Task<Dictionary<string, object>?> ReadGlobalConfigAsync();
    Task WriteGlobalConfigAsync(Dictionary<string, object> settings);
    Task WritePerGameConfigAsync(GameEntry game, Dictionary<string, object> settings);
    Task<Dictionary<string, object>> ReadPerGameConfigAsync(GameEntry game);
    Task ResetPerGameConfigAsync(GameEntry game);
    Task MigrateGameIdentityAsync(string previousPath, string previousId, string previousName, GameEntry game);

    Task LaunchGameAsync(GameEntry game, Dictionary<string, object>? perGameSettings = null);

    Task<SetupCheckResult> GetSetupStatusAsync();
}