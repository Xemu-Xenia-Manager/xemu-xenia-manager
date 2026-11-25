using System.Text.Json;

namespace XeniaManager.Database;

public sealed class XboxDescriptionMatchStore
{
    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
    private Dictionary<string, int>? _matches;

    public XboxDescriptionMatchStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = filePath;
    }

    public async Task<int?> FindAsync(
        string? titleId,
        string? gameName,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureLoadedAsync(cancellationToken);

            string? titleKey = BuildTitleIdKey(titleId);
            if (titleKey != null)
            {
                return _matches!.TryGetValue(titleKey, out int titleMatch) ? titleMatch : null;
            }

            string? nameKey = BuildNameKey(gameName);
            if (nameKey != null && _matches!.TryGetValue(nameKey, out int nameMatch))
            {
                return nameMatch;
            }

            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(
        string? titleId,
        string? gameName,
        int descriptionId,
        CancellationToken cancellationToken = default)
    {
        if (descriptionId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(descriptionId), "Description IDs must be positive.");
        }

        string? titleKey = BuildTitleIdKey(titleId);
        string? nameKey = BuildNameKey(gameName);
        if (titleKey == null && nameKey == null)
        {
            throw new ArgumentException("A title ID or game name is required to save a description match.");
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureLoadedAsync(cancellationToken);

            Dictionary<string, int> updatedMatches = new Dictionary<string, int>(_matches!);
            if (titleKey != null)
            {
                updatedMatches[titleKey] = descriptionId;
            }
            else if (nameKey != null)
            {
                updatedMatches[nameKey] = descriptionId;
            }

            string directory = Path.GetDirectoryName(_filePath)
                               ?? throw new InvalidOperationException("The description match path has no parent directory.");
            Directory.CreateDirectory(directory);

            string temporaryPath = _filePath + ".tmp";
            try
            {
                string json = JsonSerializer.Serialize(updatedMatches, new JsonSerializerOptions
                {
                    WriteIndented = true
                });
                await File.WriteAllTextAsync(temporaryPath, json, cancellationToken);
                File.Move(temporaryPath, _filePath, true);
                _matches = updatedMatches;
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (_matches != null)
        {
            return;
        }

        if (!File.Exists(_filePath))
        {
            _matches = new Dictionary<string, int>(StringComparer.Ordinal);
            return;
        }

        await using FileStream stream = File.OpenRead(_filePath);
        _matches = await JsonSerializer.DeserializeAsync<Dictionary<string, int>>(
                       stream,
                       cancellationToken: cancellationToken)
                   ?? throw new InvalidDataException("The saved Xbox description matches file is empty or invalid.");
    }

    private static string? BuildTitleIdKey(string? titleId)
    {
        if (string.IsNullOrWhiteSpace(titleId))
        {
            return null;
        }

        string normalized = string.Concat(titleId.Where(char.IsLetterOrDigit)).ToUpperInvariant();
        return normalized.Length == 0 ? null : $"titleId:{normalized}";
    }

    private static string? BuildNameKey(string? gameName)
    {
        string normalized = XboxDescriptionCatalog.NormalizeName(gameName);
        return normalized.Length == 0 ? null : $"name:{normalized}";
    }
}