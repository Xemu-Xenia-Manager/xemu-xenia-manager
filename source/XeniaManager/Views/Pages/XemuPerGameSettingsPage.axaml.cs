using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using FluentAvalonia.UI.Controls;
using FluentAvalonia.UI.Navigation;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.Logging;
using XeniaManager.ViewModels.Pages;
using XeniaManager.Xemu;

namespace XeniaManager.Views.Pages;

public partial class XemuPerGameSettingsPage : UserControl
{
    private XemuPerGameSettingsPageViewModel? _viewModel;

    public XemuPerGameSettingsPage()
    {
        InitializeComponent();
        AddHandler(FAFrame.NavigatedToEvent, OnNavigatedTo);
    }

    private void OnNavigatedTo(object? sender, FANavigationEventArgs e)
    {
        if (e.Parameter is GameEntry game)
        {
            _viewModel = new XemuPerGameSettingsPageViewModel(game, new XemuMetadata());
            DataContext = _viewModel;
        }
    }

    private void OnScrollKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not ScrollViewer sv)
        {
            return;
        }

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

    private void OnLookupClick(object? sender, RoutedEventArgs e) => _viewModel?.DoLookup();

    private async void OnBrowseBootRom(object? sender, RoutedEventArgs e)
    {
        string? path = await PickFile("Boot ROM");
        if (path != null && _viewModel != null)
        {
            _viewModel.BootRomPath = path;
        }
    }

    private async void OnBrowseBios(object? sender, RoutedEventArgs e)
    {
        string? path = await PickFile("BIOS (Flash ROM)");
        if (path != null && _viewModel != null)
        {
            _viewModel.BiosPath = path;
        }
    }

    private async void OnBrowseEeprom(object? sender, RoutedEventArgs e)
    {
        string? path = await PickFile("EEPROM");
        if (path != null && _viewModel != null)
        {
            _viewModel.EepromPath = path;
        }
    }

    private async void OnBrowseHdd(object? sender, RoutedEventArgs e)
    {
        string? path = await PickFile("HDD Image");
        if (path != null && _viewModel != null)
        {
            _viewModel.HddPath = path;
        }
    }

    private async Task<string?> PickFile(string title)
    {
        try
        {
            TopLevel? topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null)
            {
                return null;
            }

            IReadOnlyList<IStorageFile>? files = await topLevel.StorageProvider.OpenFilePickerAsync(
                new FilePickerOpenOptions
                {
                    Title = title,
                    AllowMultiple = false
                });

            return files != null && files.Count > 0 ? files[0].Path.LocalPath : null;
        }
        catch (Exception ex)
        {
            Logger.Error<XemuPerGameSettingsPage>($"File picker failed for '{title}'");
            Logger.LogExceptionDetails<XemuPerGameSettingsPage>(ex);
            return null;
        }
    }
}