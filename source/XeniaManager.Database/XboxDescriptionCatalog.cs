using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using XeniaManager.Database.Models.Xbox;

namespace XeniaManager.Database;

public sealed class XboxDescriptionCatalog
{
    private const string ResourceName = "XeniaManager.Database.xbox_descriptions.json";

    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly List<(XboxDescription Description, string NormalizedName)> _entries;

    private XboxDescriptionCatalog(List<XboxDescription> descriptions)
    {
        _entries = descriptions
            .Select(description => (description, NormalizeName(description.Name)))
            .ToList();
    }

    public int Count
    {
        get
        {
            return _entries.Count;
        }
    }

    public static async Task<XboxDescriptionCatalog> LoadEmbeddedAsync(
        CancellationToken cancellationToken = default)
    {
        Assembly assembly = typeof(XboxDescriptionCatalog).Assembly;
        await using Stream stream = assembly.GetManifestResourceStream(ResourceName)
                                    ?? throw new FileNotFoundException($"Embedded Xbox descriptions resource '{ResourceName}' was not found.");

        return await LoadAsync(stream, cancellationToken);
    }

    public static async Task<XboxDescriptionCatalog> LoadAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        List<XboxDescription>? descriptions = await JsonSerializer.DeserializeAsync<List<XboxDescription>>(
            stream,
            JsonOptions,
            cancellationToken);

        if (descriptions == null || descriptions.Count == 0)
        {
            throw new InvalidDataException("The Xbox descriptions catalog is empty or invalid.");
        }

        return new XboxDescriptionCatalog(descriptions);
    }

    public IReadOnlyList<XboxDescription> FindExactNameMatches(string? name)
    {
        string normalizedName = NormalizeName(name);
        if (normalizedName.Length == 0)
        {
            return [];
        }

        return _entries
            .Where(entry => entry.NormalizedName == normalizedName)
            .Select(entry => entry.Description)
            .ToList();
    }

    public XboxDescription? FindById(int id)
        => _entries
            .Where(entry => entry.Description.Id == id)
            .Select(entry => entry.Description)
            .FirstOrDefault();

    public IReadOnlyList<XboxDescription> FindByTitleId(string? titleId)
    {
        string normalizedTitleId = NormalizeTitleId(titleId);
        if (normalizedTitleId.Length == 0)
        {
            return [];
        }

        return _entries
            .Where(entry => NormalizeTitleId(entry.Description.TitleId) == normalizedTitleId)
            .Select(entry => entry.Description)
            .ToList();
    }

    public IReadOnlyList<XboxDescription> Search(string? query, int maxResults = 40)
    {
        if (maxResults < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxResults), "At least one search result must be allowed.");
        }

        string normalizedQuery = NormalizeName(query);
        if (normalizedQuery.Length == 0)
        {
            return [];
        }

        string[] queryWords = normalizedQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return _entries
            .Where(entry =>
                entry.NormalizedName.Contains(normalizedQuery, StringComparison.Ordinal)
                || queryWords.All(word => entry.NormalizedName.Split(' ').Contains(word, StringComparer.Ordinal)))
            .OrderBy(entry => entry.NormalizedName == normalizedQuery ? 0 : 1)
            .ThenBy(entry => entry.NormalizedName.StartsWith(normalizedQuery, StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(entry => entry.NormalizedName, StringComparer.Ordinal)
            .Take(maxResults)
            .Select(entry => entry.Description)
            .ToList();
    }

    public static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        string decomposed = name.Normalize(NormalizationForm.FormD);
        StringBuilder normalized = new StringBuilder(decomposed.Length);
        bool pendingSpace = false;

        foreach (char character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(character))
            {
                if (pendingSpace && normalized.Length > 0)
                {
                    normalized.Append(' ');
                }

                normalized.Append(char.ToLowerInvariant(character));
                pendingSpace = false;
            }
            else
            {
                pendingSpace = normalized.Length > 0;
            }
        }

        return normalized.ToString();
    }

    private static string NormalizeTitleId(string? titleId)
    {
        if (string.IsNullOrWhiteSpace(titleId))
        {
            return string.Empty;
        }

        string normalized = titleId.Trim();
        if (normalized.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized[2..];
        }

        return normalized.ToUpperInvariant();
    }
}

public static class XboxDescriptionDatabase
{
    private static readonly Lazy<Task<XboxDescriptionCatalog>> Catalog = new Lazy<Task<XboxDescriptionCatalog>>(
        () => XboxDescriptionCatalog.LoadEmbeddedAsync(), LazyThreadSafetyMode.ExecutionAndPublication);

    public static Task<XboxDescriptionCatalog> LoadAsync() => Catalog.Value;
}