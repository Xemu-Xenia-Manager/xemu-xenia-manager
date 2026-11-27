using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.Logging;
using XeniaManager.ViewModels.Pages;

namespace XeniaManager.Views.Pages;

public partial class XemuSettingsPage : UserControl
{
    private XemuSettingsPageViewModel _viewModel { get; set; } = null!;

    public XemuSettingsPage()
    {
        InitializeComponent();
        _viewModel = App.Services.GetRequiredService<XemuSettingsPageViewModel>();
        DataContext = _viewModel;
    }

    private void OnScrollKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not ScrollViewer sv)
        {
            return;
        }

        // Only scroll if the ScrollViewer itself has focus
        // (not a ComboBox, TextBox, or any other input control)
        if (!sv.IsFocused)
        {
            return;
        }

        double scrollAmount = 60;

        if (e.Key == Key.Down)
        {
            sv.Offset = new Point(sv.Offset.X, sv.Offset.Y + scrollAmount);
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            sv.Offset = new Point(sv.Offset.X, Math.Max(0, sv.Offset.Y - scrollAmount));
            e.Handled = true;
        }
    }

    private async void OnBrowseBootRom(object? sender, RoutedEventArgs e)
    {
        string? path = await PickFile("MCPX Boot ROM");
        if (path != null)
        {
            _viewModel.BootRomPath = path;
        }
    }

    private async void OnBrowseBios(object? sender, RoutedEventArgs e)
    {
        string? path = await PickFile("BIOS (Flash ROM)");
        if (path != null)
        {
            _viewModel.BiosPath = path;
        }
    }

    private async void OnBrowseEeprom(object? sender, RoutedEventArgs e)
    {
        string? path = await PickFile("EEPROM");
        if (path != null)
        {
            _viewModel.EepromPath = path;
        }
    }

    private async void OnBrowseHdd(object? sender, RoutedEventArgs e)
    {
        string? path = await PickFile("HDD Image");
        if (path != null)
        {
            _viewModel.HddPath = path;
        }
    }

    private async void OnBrowseCoversDir(object? sender, RoutedEventArgs e)
    {
        try
        {
            TopLevel? topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null)
            {
                return;
            }

            IReadOnlyList<IStorageFolder>? folders = await topLevel.StorageProvider.OpenFolderPickerAsync(
                new FolderPickerOpenOptions
                {
                    Title = "Select Covers Folder",
                    AllowMultiple = false
                });

            if (folders != null && folders.Count > 0)
            {
                _viewModel.CoversDir = folders[0].Path.LocalPath;
            }
        }
        catch (Exception ex)
        {
            Logger.Error<XemuSettingsPage>("Folder picker failed for covers dir");
            Logger.LogExceptionDetails<XemuSettingsPage>(ex);
        }
    }

    private async void OnBrowseScreenshotDir(object? sender, RoutedEventArgs e)
    {
        try
        {
            TopLevel? topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null)
            {
                return;
            }

            IReadOnlyList<IStorageFolder>? folders = await topLevel.StorageProvider.OpenFolderPickerAsync(
                new FolderPickerOpenOptions
                {
                    Title = "Select Screenshot Folder",
                    AllowMultiple = false
                });

            if (folders != null && folders.Count > 0)
            {
                _viewModel.ScreenshotDir = folders[0].Path.LocalPath;
            }
        }
        catch (Exception ex)
        {
            Logger.Error<XemuSettingsPage>($"Folder picker failed");
            Logger.LogExceptionDetails<XemuSettingsPage>(ex);
        }
    }

    private async Task<string?> PickFile(string title)
    {
        try
        {
            TopLevel? topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null)
            {
                Logger.Error<XemuSettingsPage>("TopLevel is null, cannot open file picker");
                return null;
            }

            IReadOnlyList<IStorageFile>? files = await topLevel.StorageProvider.OpenFilePickerAsync(
                new FilePickerOpenOptions
                {
                    Title = title,
                    AllowMultiple = false
                });

            if (files != null && files.Count > 0)
            {
                string path = files[0].Path.LocalPath;
                Logger.Info<XemuSettingsPage>($"Selected {title}: {path}");
                return path;
            }

            return null;
        }
        catch (Exception ex)
        {
            Logger.Error<XemuSettingsPage>($"File picker failed for '{title}'");
            Logger.LogExceptionDetails<XemuSettingsPage>(ex);
            return null;
        }
    }
}