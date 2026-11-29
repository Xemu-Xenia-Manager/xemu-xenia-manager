using XeniaManager.ViewModels.Pages;
using XeniaManager.Xemu;

namespace XeniaManager.Tests.Xemu;

[TestFixture]
public class XemuGameInfoPageViewModelTests
{
    [Test]
    public async Task LoadMoreInfoCommand_TogglesLoadedDetailsAndActionLabel()
    {
        XemuGameInfoPageViewModel viewModel = new XemuGameInfoPageViewModel(
            new GameEntry
            {
                Name = "Test Game"
            });
        viewModel.MoreInfoRows.Add(new XemuGameInfoRow("Genre", "Action"));
        viewModel.IsMoreInfoExpanded = true;

        Assert.That(viewModel.MoreInfoActionText, Is.EqualTo("Less Info"));

        await viewModel.LoadMoreInfoCommand.ExecuteAsync(null);

        Assert.That(viewModel.IsMoreInfoExpanded, Is.False);
        Assert.That(viewModel.MoreInfoActionText, Is.EqualTo("More Info"));

        await viewModel.LoadMoreInfoCommand.ExecuteAsync(null);

        Assert.That(viewModel.IsMoreInfoExpanded, Is.True);
        Assert.That(viewModel.MoreInfoActionText, Is.EqualTo("Less Info"));
    }

    [Test]
    public void MoreInfoActionText_RequestsSearchWhenNoDetailsAreLoaded()
    {
        XemuGameInfoPageViewModel viewModel = new XemuGameInfoPageViewModel(
            new GameEntry
            {
                Name = "Test Game"
            });

        Assert.That(viewModel.MoreInfoActionText, Is.EqualTo("Find Info"));
    }
}