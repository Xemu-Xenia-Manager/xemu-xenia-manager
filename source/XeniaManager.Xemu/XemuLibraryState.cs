using System.Text.Json;

namespace XeniaManager.Xemu;

public static class XemuLibraryState
{
    public const string ExcludedGamePathsPropertyName = "ExcludedGamePaths";

    public static HashSet<string> ReadExcludedGamePaths(JsonElement state)
    {
        HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!state.TryGetProperty(ExcludedGamePathsPropertyName, out JsonElement excludedPaths)
            || excludedPaths.ValueKind != JsonValueKind.Array)
        {
            return paths;
        }

        foreach (JsonElement element in excludedPaths.EnumerateArray())
        {
            if (element.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(element.GetString()))
            {
                paths.Add(NormalizeGamePath(element.GetString()!));
            }
        }

        return paths;
    }

    public static string NormalizeGamePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Path.GetFullPath(path);
    }

    public static bool IsSupportedGameImage(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string extension = Path.GetExtension(path);
        return string.Equals(extension, ".iso", StringComparison.OrdinalIgnoreCase)
               || string.Equals(extension, ".xiso", StringComparison.OrdinalIgnoreCase);
    }
}
