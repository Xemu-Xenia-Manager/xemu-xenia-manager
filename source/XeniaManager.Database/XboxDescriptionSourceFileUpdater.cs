using System.Text.Json;
using System.Text.Json.Nodes;

namespace XeniaManager.Database;

public sealed class XboxDescriptionSourceFileUpdater
{
    private readonly string? _filePath;
    private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

    public XboxDescriptionSourceFileUpdater()
        : this(FindDevelopmentSourceFile())
    {
    }

    public string? SourceFilePath
    {
        get
        {
            return _filePath;
        }
    }

    internal XboxDescriptionSourceFileUpdater(string? filePath)
    {
        _filePath = filePath;
    }

    public async Task<bool> AddTitleIdAsync(
        int descriptionId,
        string titleId,
        CancellationToken cancellationToken = default)
    {
        if (descriptionId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(descriptionId), "Description IDs must be positive.");
        }

        string normalizedTitleId = NormalizeTitleId(titleId);
        if (_filePath == null)
        {
            return false;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            JsonNode root;
            await using (FileStream stream = File.OpenRead(_filePath))
            {
                root = await JsonNode.ParseAsync(stream, cancellationToken: cancellationToken)
                       ?? throw new InvalidDataException("The Xbox descriptions source file is empty or invalid.");
            }

            if (root is not JsonArray descriptions)
            {
                throw new InvalidDataException("The Xbox descriptions source file must contain a JSON array.");
            }

            JsonObject? description = descriptions
                .OfType<JsonObject>()
                .FirstOrDefault(entry => HasId(entry, descriptionId));
            if (description == null)
            {
                throw new InvalidDataException($"Xbox description ID {descriptionId} was not found in the source file.");
            }

            if (description["titleId"] is JsonValue existingValue
                && existingValue.TryGetValue<string>(out string? existingTitleId))
            {
                if (string.Equals(
                        NormalizeTitleId(existingTitleId),
                        normalizedTitleId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                throw new InvalidDataException(
                    $"Xbox description ID {descriptionId} is already associated with title ID '{existingTitleId}'.");
            }

            description["titleId"] = normalizedTitleId;

            string temporaryPath = _filePath + ".tmp";
            try
            {
                string json = root.ToJsonString(new JsonSerializerOptions
                {
                    WriteIndented = true
                });
                await File.WriteAllTextAsync(temporaryPath, json, cancellationToken);
                File.Move(temporaryPath, _filePath, true);
                return true;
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

    private static bool HasId(JsonObject description, int id)
        => description["id"] is JsonValue idValue
           && idValue.TryGetValue<int>(out int value)
           && value == id;

    private static string NormalizeTitleId(string titleId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(titleId);

        string normalized = titleId.Trim();
        if (normalized.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized[2..];
        }

        if (normalized.Length != 8 || normalized.Any(character => !Uri.IsHexDigit(character)))
        {
            throw new ArgumentException("Xbox title IDs must contain exactly eight hexadecimal characters.", nameof(titleId));
        }

        return normalized.ToLowerInvariant();
    }

    private static string? FindDevelopmentSourceFile()
    {
        string[] startDirectories = [AppContext.BaseDirectory, Environment.CurrentDirectory];
        foreach (string startDirectory in startDirectories)
        {
            DirectoryInfo? directory = new DirectoryInfo(startDirectory);
            while (directory != null)
            {
                string candidate = Path.Combine(
                    directory.FullName,
                    "source",
                    "XeniaManager.Database",
                    "xbox_descriptions.json");
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                directory = directory.Parent;
            }
        }

        return null;
    }
}