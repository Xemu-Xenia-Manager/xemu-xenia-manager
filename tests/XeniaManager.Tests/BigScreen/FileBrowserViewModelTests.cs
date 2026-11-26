using System.ComponentModel;
using XeniaManager.BigScreen.Models;
using XeniaManager.BigScreen.ViewModels.Modals;

namespace XeniaManager.Tests.BigScreen;

[TestFixture]
public class FileBrowserViewModelTests
{
    [Test]
    public async Task Constructor_StartsInFileParentAndSelectsCurrentFile()
    {
        string root = CreateTempDirectory();
        string file = Path.Combine(root, "hdd.img");
        await File.WriteAllTextAsync(file, string.Empty);
        FileBrowserViewModel viewModel = new FileBrowserViewModel("HDD Image", file);

        try
        {
            await WaitForLoadAsync(viewModel);

            Assert.That(viewModel.CurrentPath, Is.EqualTo(root));
            Assert.That(viewModel.SelectedEntry?.FullPath, Is.EqualTo(file));
        }
        finally
        {
            viewModel.Dispose();
            Directory.Delete(root, true);
        }
    }

    [Test]
    public async Task ActivateFolderNavigatesAndBackReturnsToParent()
    {
        string root = CreateTempDirectory();
        string child = Directory.CreateDirectory(Path.Combine(root, "BIOS")).FullName;
        FileBrowserViewModel viewModel = new FileBrowserViewModel("BIOS", root);

        try
        {
            await WaitForLoadAsync(viewModel);
            viewModel.SelectedEntry = viewModel.Entries.Single(entry => entry.FullPath == child);

            viewModel.HandleInput(NavigationCommand.Activate);
            await WaitForLoadAsync(viewModel);
            Assert.That(viewModel.CurrentPath, Is.EqualTo(child));

            viewModel.HandleInput(NavigationCommand.Back);
            await WaitForLoadAsync(viewModel);
            Assert.That(viewModel.CurrentPath, Is.EqualTo(root));
            Assert.That(viewModel.SelectedEntry?.FullPath, Is.EqualTo(child));
        }
        finally
        {
            viewModel.Dispose();
            Directory.Delete(root, true);
        }
    }

    [Test]
    public async Task ActivateFileReturnsSelectedPath()
    {
        string root = CreateTempDirectory();
        string file = Path.Combine(root, "bios.bin");
        await File.WriteAllTextAsync(file, string.Empty);
        FileBrowserViewModel viewModel = new FileBrowserViewModel("BIOS", root);

        try
        {
            await WaitForLoadAsync(viewModel);
            viewModel.SelectedEntry = viewModel.Entries.Single(entry => entry.FullPath == file);

            viewModel.HandleInput(NavigationCommand.Activate);
            await viewModel.WaitForClose().WaitAsync(TimeSpan.FromSeconds(2));

            Assert.That(viewModel.Result, Is.EqualTo(file));
        }
        finally
        {
            viewModel.Dispose();
            Directory.Delete(root, true);
        }
    }

    [Test]
    public async Task BackAtDriveRootCancelsSelection()
    {
        string driveRoot = Path.GetPathRoot(Path.GetTempPath())
                           ?? throw new InvalidOperationException("The temporary path has no drive root.");
        FileBrowserViewModel viewModel = new FileBrowserViewModel("BIOS", driveRoot);

        try
        {
            await WaitForLoadAsync(viewModel);
            viewModel.HandleInput(NavigationCommand.Back);
            await viewModel.WaitForClose().WaitAsync(TimeSpan.FromSeconds(2));

            Assert.That(viewModel.Result, Is.Null);
        }
        finally
        {
            viewModel.Dispose();
        }
    }

    private static string CreateTempDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), $"xenia-file-browser-{Guid.NewGuid():N}");
        return Directory.CreateDirectory(path).FullName;
    }

    private static async Task WaitForLoadAsync(FileBrowserViewModel viewModel)
    {
        if (!viewModel.IsLoading)
        {
            return;
        }

        TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        PropertyChangedEventHandler handler = (_, args) =>
        {
            if (args.PropertyName == nameof(viewModel.IsLoading) && !viewModel.IsLoading)
            {
                completion.TrySetResult(true);
            }
        };
        viewModel.PropertyChanged += handler;

        try
        {
            if (!viewModel.IsLoading)
            {
                completion.TrySetResult(true);
            }

            await completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            viewModel.PropertyChanged -= handler;
        }
    }
}