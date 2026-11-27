using System.Text.Json;
using XeniaManager.Xemu;

namespace XeniaManager.Tests.Xemu;

[TestFixture]
public class XemuLibraryOperationsTests
{
    [TestCase("game.iso")]
    [TestCase("game.XISO")]
    public void IsSupportedGameImage_AcceptsIsoFormats(string path) => Assert.That(XemuLibraryState.IsSupportedGameImage(path), Is.True);

    [Test]
    public void IsSupportedGameImage_RejectsOtherFileTypes() => Assert.That(XemuLibraryState.IsSupportedGameImage("game.zip"), Is.False);

    [Test]
    public void ReadExcludedGamePaths_NormalizesAndDeduplicatesPaths()
    {
        string path = Path.Combine(Path.GetTempPath(), "XemuLibrary", "Game.xiso");
        string json = JsonSerializer.Serialize(new
        {
            ExcludedGamePaths = new[]
            {
                path, Path.Combine(Path.GetTempPath(), ".", "XemuLibrary", "Game.xiso")
            }
        });
        using JsonDocument document = JsonDocument.Parse(json);

        HashSet<string> excludedPaths = XemuLibraryState.ReadExcludedGamePaths(document.RootElement);

        Assert.That(excludedPaths, Has.Count.EqualTo(1));
        Assert.That(excludedPaths, Does.Contain(XemuLibraryState.NormalizeGamePath(path)));
    }

    [Test]
    public void Rename_MovesFileAndUpdatesGameEntry()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"xemu-rename-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string sourcePath = Path.Combine(directory, "Old Name.xiso");
            File.WriteAllText(sourcePath, "game");
            GameEntry game = new GameEntry
            {
                Name = "Old Name",
                FilePath = sourcePath,
                CompatibilityStatus = "Starts",
                TitleId = "old-id"
            };

            XemuGameRenameResult result = XemuGameRenameService.Rename(
                game,
                "New Name",
                "Playable",
                "12345678",
                new XemuMetadata());

            Assert.That(result.FileWasRenamed, Is.True);
            Assert.That(File.Exists(sourcePath), Is.False);
            Assert.That(File.Exists(result.FilePath), Is.True);
            Assert.That(game.Name, Is.EqualTo("New Name"));
            Assert.That(game.FilePath, Is.EqualTo(result.FilePath));
            Assert.That(game.CompatibilityStatus, Is.EqualTo("Playable"));
            Assert.That(game.TitleId, Is.EqualTo("12345678"));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public void Rename_DoesNotOverwriteAnExistingGameFile()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"xemu-rename-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string sourcePath = Path.Combine(directory, "Old Name.xiso");
            string destinationPath = Path.Combine(directory, "New Name.xiso");
            File.WriteAllText(sourcePath, "source");
            File.WriteAllText(destinationPath, "destination");
            GameEntry game = new GameEntry
            {
                Name = "Old Name",
                FilePath = sourcePath
            };

            Assert.Throws<IOException>(() => XemuGameRenameService.Rename(
                game,
                "New Name",
                null,
                null,
                new XemuMetadata()));

            Assert.That(File.ReadAllText(sourcePath), Is.EqualTo("source"));
            Assert.That(File.ReadAllText(destinationPath), Is.EqualTo("destination"));
            Assert.That(game.Name, Is.EqualTo("Old Name"));
            Assert.That(game.FilePath, Is.EqualTo(sourcePath));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}