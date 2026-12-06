using XeniaManager.Xemu;
using System.Text.Json;

namespace XeniaManager.Tests.Xemu;

[TestFixture]
public class XemuMetadataTests
{
    [Test]
    public void Lookup_UsesBundledCatalogAndDisambiguatesDuplicateIdentifiers()
    {
        XemuMetadata metadata = new XemuMetadata();

        (string? name, string? rating, string? titleId)? catalogLookup = metadata.Lookup("4d530051");
        (string? name, string? rating, string? titleId)? tagLookup = metadata.Lookup("tag:MS/081");
        XboxGameCatalogEntry? ambiguousEntry = metadata.FindCatalogEntry("54430006");
        XboxGameCatalogEntry? namedEntry = metadata.FindCatalogEntry(
            "54430006",
            gameName: "Dead or Alive 1 Ultimate");

        Assert.That(catalogLookup?.name, Is.EqualTo("Conker: Live & Reloaded"));
        Assert.That(catalogLookup?.rating, Is.Null);
        Assert.That(catalogLookup?.titleId, Is.EqualTo("4d530051"));
        Assert.That(tagLookup?.name, Is.EqualTo("Conker: Live & Reloaded"));
        Assert.That(tagLookup?.rating, Is.Null);
        Assert.That(tagLookup?.titleId, Is.EqualTo("4d530051"));
        Assert.That(metadata.GetTagFromTitleId("4d530051"), Is.EqualTo("MS/081"));
        Assert.That(ambiguousEntry, Is.Null);
        Assert.That(namedEntry?.Name, Is.EqualTo("Dead or Alive 1 Ultimate"));
    }

    [Test]
    public void SearchCatalog_MatchesPartialTitleAndDescription()
    {
        XemuMetadata metadata = new XemuMetadata();

        IReadOnlyList<XboxGameCatalogEntry> results = metadata.SearchCatalog("007 - Everything or Nothing");

        Assert.That(results.Select(entry => entry.Name),
            Does.Contain("James Bond 007: Everything or Nothing"));
    }

    [Test]
    public void SearchCatalog_EmptyQueryReturnsNoResults()
    {
        XemuMetadata metadata = new XemuMetadata();

        Assert.That(metadata.SearchCatalog("  "), Is.Empty);
    }

    [Test]
    public async Task SaveCatalogEntryAsync_DevelopmentUpdatesSourceAndAddsGameAlias()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"xemu-catalog-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string sourceCatalogPath = Path.Combine(directory, "xboxd_final.json");
            string userCatalogPath = Path.Combine(directory, "xboxd_user_entries.json");
            XboxGameCatalogEntry selectedEntry = new XboxGameCatalogEntry
            {
                Name = "Catalog Name",
                Summary = "Preserved catalog summary"
            };
            XboxGameCatalogEntry otherEntry = new XboxGameCatalogEntry
            {
                Name = "Unchanged Game"
            };
            List<XboxGameCatalogEntry> entries = new List<XboxGameCatalogEntry>
            {
                selectedEntry,
                otherEntry
            };

            await XemuMetadata.SaveCatalogEntryAsync(
                entries,
                selectedEntry,
                "12345678",
                "US/001",
                "Installed Game Name",
                sourceCatalogPath,
                userCatalogPath);

            List<XboxGameCatalogEntry> savedEntries = JsonSerializer.Deserialize<List<XboxGameCatalogEntry>>(
                await File.ReadAllTextAsync(sourceCatalogPath))!;
            Assert.That(savedEntries, Has.Count.EqualTo(2));
            Assert.That(savedEntries[0].TitleId, Is.EqualTo("12345678"));
            Assert.That(savedEntries[0].Tag, Is.EqualTo("US/001"));
            Assert.That(savedEntries[0].Summary, Is.EqualTo("Preserved catalog summary"));
            Assert.That(savedEntries[0].Aliases, Does.Contain("Installed Game Name"));
            Assert.That(savedEntries[1].Name, Is.EqualTo("Unchanged Game"));
            Assert.That(File.Exists(userCatalogPath), Is.False);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public async Task SaveCatalogEntryAsync_InstalledWritesOnlySelectedEntryToUserCatalog()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"xemu-catalog-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string userCatalogPath = Path.Combine(directory, "xboxd_user_entries.json");
            XboxGameCatalogEntry selectedEntry = new XboxGameCatalogEntry
            {
                Name = "Catalog Name",
                Summary = "Preserved catalog summary"
            };
            List<XboxGameCatalogEntry> entries = new List<XboxGameCatalogEntry>
            {
                selectedEntry,
                new XboxGameCatalogEntry
                {
                    Name = "Unchanged Game"
                }
            };

            await XemuMetadata.SaveCatalogEntryAsync(
                entries,
                selectedEntry,
                "12345678",
                "US/001",
                "Installed Game Name",
                null,
                userCatalogPath);

            List<XboxGameCatalogEntry> savedEntries = JsonSerializer.Deserialize<List<XboxGameCatalogEntry>>(
                await File.ReadAllTextAsync(userCatalogPath))!;
            Assert.That(savedEntries, Has.Count.EqualTo(1));
            Assert.That(savedEntries[0].TitleId, Is.EqualTo("12345678"));
            Assert.That(savedEntries[0].Tag, Is.EqualTo("US/001"));
            Assert.That(savedEntries[0].Summary, Is.EqualTo("Preserved catalog summary"));
            Assert.That(savedEntries[0].Aliases, Does.Contain("Installed Game Name"));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [TestCase("titleid:55530043")]
    [TestCase("tag:US/067")]
    public async Task Lookup_IdentifierInput_ReturnsCanonicalGameName(string input)
    {
        string tempDirectory = Path.Combine(Path.GetTempPath(), $"xemu-metadata-{Guid.NewGuid():N}");
        string coversDirectory = Path.Combine(tempDirectory, "covers");
        Directory.CreateDirectory(tempDirectory);
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(tempDirectory, "compat_list.json"),
                """[{"name":"America's Army - Rise of the Soldier","title_id":"55530043","status":"Playable"}]""");

            XemuMetadata metadata = new XemuMetadata();
            metadata.Initialize(coversDirectory);
            await metadata.LoadAsync();

            (string? name, _, _) = metadata.Lookup(input)!.Value;
            (string? rating, string? resolvedTitleId) = metadata.GetCompatibilityByTitleId("55530043");

            Assert.That(name, Is.EqualTo("America's Army - Rise of the Soldier"));
            Assert.That(rating, Is.EqualTo("Playable"));
            Assert.That(resolvedTitleId, Is.EqualTo("55530043"));
        }
        finally
        {
            Directory.Delete(tempDirectory, true);
        }
    }
}