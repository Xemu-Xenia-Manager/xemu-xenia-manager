using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.Logging;
using XeniaManager.Services;
using XeniaManager.ViewModels.Pages;

namespace XeniaManager.Views.Pages;

public partial class XemuGameInfoPage : UserControl
{
    private XemuGameInfoPageViewModel? _viewModel;

    public XemuGameInfoPage()
    {
        InitializeComponent();
        if (XemuGameInfoContext.CurrentGame is { } game)
        {
            _viewModel = new XemuGameInfoPageViewModel(game);
            DataContext = _viewModel;
            _ = _viewModel.LoadAsync();
        }
    }

    private async void OnBackClick(object? sender, RoutedEventArgs e) => await NavigateToLibraryAsync();

    private async void OnChangeNameClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel == null)
        {
            return;
        }

        XemuLibraryPageViewModel libraryViewModel =
            App.Services.GetRequiredService<XemuLibraryPageViewModel>();
        if (await libraryViewModel.RenameGameAsync(_viewModel.Game))
        {
            _viewModel.RefreshGameInfo();
        }
    }

    private async Task NavigateToLibraryAsync()
    {
        try
        {
            await App.Services.GetRequiredService<NavigationService>().NavigateToTag("XemuLibrary");
        }
        catch (Exception ex)
        {
            Logger.Error<XemuGameInfoPage>("Could not return to the Xemu library.");
            Logger.LogExceptionDetails<XemuGameInfoPage>(ex);
        }
    }
}