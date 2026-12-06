using XeniaManager.ViewModels.Pages;
using XeniaManager.Xemu;

namespace XeniaManager.Tests.Xemu;

[TestFixture]
public class XemuLibraryCardTests
{
    [Test]
    public void SelectedGameDisplaysBackCoverAndDeselectingRestoresFrontCover()
    {
        GameEntry game = new GameEntry
        {
            BoxArtPath = "front.jpg",
            BackCoverPath = "back.jpg"
        };

        Assert.That(game.DisplayCoverPath, Is.EqualTo("front.jpg"));

        game.IsSelected = true;
        Assert.That(game.DisplayCoverPath, Is.EqualTo("back.jpg"));

        game.IsSelected = false;
        Assert.That(game.DisplayCoverPath, Is.EqualTo("front.jpg"));
    }

    [TestCase(XemuLibraryViewMode.Grid, XemuLibraryViewMode.Carousel)]
    [TestCase(XemuLibraryViewMode.Carousel, XemuLibraryViewMode.List)]
    [TestCase(XemuLibraryViewMode.List, XemuLibraryViewMode.Grid)]
    public void ViewModesCycleInOrder(XemuLibraryViewMode current, XemuLibraryViewMode expected) =>
        Assert.That(XemuLibraryPageViewModel.GetNextViewMode(current), Is.EqualTo(expected));

    [TestCase(0, -1, 4, 3)]
    [TestCase(3, 1, 4, 0)]
    [TestCase(1, -2, 4, 3)]
    public void KeyboardSelectionWraps(int index, int offset, int itemCount, int expected) =>
        Assert.That(XemuLibraryPageViewModel.WrapIndex(index, offset, itemCount), Is.EqualTo(expected));

    [Test]
    public async Task BackCoverDownloadUsesExistingCachedFile()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"xemu-covers-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string path = Path.Combine(directory, "MS_081_back.jpg");
            await File.WriteAllBytesAsync(path, new byte[]
            {
                1, 2, 3
            });
            XemuMetadata metadata = new XemuMetadata();
            metadata.Initialize(directory);

            Assert.That(await metadata.DownloadBackCoverAsync("MS/081"), Is.EqualTo(path));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}