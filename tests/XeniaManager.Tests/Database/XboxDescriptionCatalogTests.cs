using System.Text;
using System.Text.Json;
using XeniaManager.Database;
using XeniaManager.Database.Models.Xbox;

namespace XeniaManager.Tests.Database;

[TestFixture]
public class XboxDescriptionCatalogTests
{
    [Test]
    public async Task LoadEmbeddedAsync_ContainsKnownGameDescription()
    {
        XboxDescriptionCatalog catalog = await XboxDescriptionDatabase.LoadAsync();

        Assert.That(catalog.Count, Is.EqualTo(1170));
        XboxDescription? robocop = catalog.FindById(12844);
        Assert.That(robocop, Is.Not.Null);
        Assert.That(robocop!.Name, Is.EqualTo("RoboCop"));
        Assert.That(robocop.Summary, Does.Contain("MIND"));
    }

    [Test]
    public async Task FindExactNameMatches_PreservesAmbiguousTitlesForUserChoice()
    {
        XboxDescriptionCatalog catalog = await XboxDescriptionDatabase.LoadAsync();

        IReadOnlyList<XboxDescription> matches = catalog.FindExactNameMatches("Doom 3: Resurrection of Evil");

        Assert.That(matches, Has.Count.EqualTo(2));
        Assert.That(matches.Select(game => game.Id).Distinct().Count(), Is.EqualTo(2));
    }

    [Test]
    public async Task FindExactNameMatches_NormalizesPunctuationAndWhitespace()
    {
        using MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes("""[{"id":1,"name":"007 - Agent Under Fire"}]"""));

        XboxDescriptionCatalog catalog = await XboxDescriptionCatalog.LoadAsync(stream);

        IReadOnlyList<XboxDescription> matches = catalog.FindExactNameMatches(" 007:   Agent Under Fire ");
        Assert.That(matches, Has.Count.EqualTo(1));
        Assert.That(matches[0].Id, Is.EqualTo(1));
    }

    [Test]
    public async Task Search_ReturnsCandidatesWithoutAutomaticallyChoosingOne()
    {
        using MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(
            """[{"id":1,"name":"RoboCop"},{"id":2,"name":"RoboCop versus Terminator"},{"id":3,"name":"Halo"}]"""));
        XboxDescriptionCatalog catalog = await XboxDescriptionCatalog.LoadAsync(stream);

        IReadOnlyList<XboxDescription> matches = catalog.Search("RoboCop");

        Assert.That(matches.Select(game => game.Id), Is.EqualTo(new[]
        {
            1, 2
        }));
    }

    [Test]
    public async Task FindByTitleId_MatchesNormalizedXboxTitleId()
    {
        using MemoryStream stream =
            new MemoryStream(Encoding.UTF8.GetBytes("""[{"id":1,"name":"America's Army - Rise of the Soldier","titleId":"55530043"}]"""));
        XboxDescriptionCatalog catalog = await XboxDescriptionCatalog.LoadAsync(stream);

        IReadOnlyList<XboxDescription> matches = catalog.FindByTitleId("0x55530043");

        Assert.That(matches, Has.Count.EqualTo(1));
        Assert.That(matches[0].Id, Is.EqualTo(1));
    }

    [Test]
    public async Task MatchStore_PersistsByTitleIdAndGameName()
    {
        string filePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            XboxDescriptionMatchStore store = new XboxDescriptionMatchStore(filePath);
            await store.SaveAsync("54530005", "RoboCop", 12844);

            XboxDescriptionMatchStore reloaded = new XboxDescriptionMatchStore(filePath);
            Assert.That(await reloaded.FindAsync("54530005", "Renamed File"), Is.EqualTo(12844));
            Assert.That(await reloaded.FindAsync(null, "RoboCop"), Is.Null);

            await reloaded.SaveAsync(null, "RoboCop", 12844);
            XboxDescriptionMatchStore nameOnly = new XboxDescriptionMatchStore(filePath);
            Assert.That(await nameOnly.FindAsync(null, "RoboCop"), Is.EqualTo(12844));
        }
        finally
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
    }

    [Test]
    public async Task SourceFileUpdater_AddsTitleIdAndPreservesExistingDescriptionData()
    {
        string filePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(
                filePath,
                """[{"id":12844,"name":"RoboCop","summary":"Existing summary"}]""");

            XboxDescriptionSourceFileUpdater updater = new XboxDescriptionSourceFileUpdater(filePath);
            bool updated = await updater.AddTitleIdAsync(12844, "0x54530005");

            using JsonDocument document = JsonDocument.Parse(await File.ReadAllTextAsync(filePath));
            JsonElement description = document.RootElement[0];
            Assert.That(updated, Is.True);
            Assert.That(description.GetProperty("titleId").GetString(), Is.EqualTo("54530005"));
            Assert.That(description.GetProperty("summary").GetString(), Is.EqualTo("Existing summary"));
        }
        finally
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
    }

    [Test]
    public void SourceFileUpdater_FindsDevelopmentCatalogFromBuildOutput()
    {
        XboxDescriptionSourceFileUpdater updater = new XboxDescriptionSourceFileUpdater();

        Assert.That(updater.SourceFilePath, Is.Not.Null);
        Assert.That(Path.GetFileName(updater.SourceFilePath), Is.EqualTo("xbox_descriptions.json"));
        Assert.That(File.Exists(updater.SourceFilePath), Is.True);
    }
}