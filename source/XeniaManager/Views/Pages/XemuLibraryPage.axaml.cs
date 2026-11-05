using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.Logging;
using XeniaManager.Services;
using XeniaManager.ViewModels.Pages;
using XeniaManager.Xemu;

namespace XeniaManager.Views.Pages;

public partial class XemuLibraryPage : UserControl
{
    private XemuLibraryPageViewModel _viewModel { get; set; } = null!;
    private bool _isGridView = true;

    public XemuLibraryPage()
    {
        InitializeComponent();
        _viewModel = App.Services.GetRequiredService<XemuLibraryPageViewModel>();
        DataContext = _viewModel;
    }

    private void OnViewToggleClick(object? sender, RoutedEventArgs e)
    {
        _isGridView = !_isGridView;
        GridView.IsVisible = _isGridView;
        ListView.IsVisible = !_isGridView;
    }

    // ─── Sort handler ───────────────────────────────────────────

    private void OnSortComboChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox combo && combo.SelectedItem is ComboBoxItem item)
        {
            string? tag = item.Tag?.ToString();
            if (tag == null)
            {
                return;
            }

            string[] parts = tag.Split('_');
            _viewModel.SortKey = parts[0];
            _viewModel.SortAscending = parts[1] == "asc";
            _viewModel.ApplySort();
        }
    }

    // ─── Game handlers ───────────────────────────────────────────

    private void OnGameDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border border && border.Tag is GameEntry game)
        {
            _ = _viewModel.LaunchGameCommand.ExecuteAsync(game);
        }
    }

    private void OnLaunchClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && item.Tag is GameEntry game)
        {
            _ = _viewModel.LaunchGameCommand.ExecuteAsync(game);
        }
    }

    private async void OnSettingsClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && item.Tag is GameEntry game)
        {
            XemuGameSettingsWindow dialog = new XemuGameSettingsWindow(game);
            dialog.ShowDialog(App.MainWindow!);
            await _viewModel.RefreshGameArtAsync(game);
        }
    }

    private void OnOpenFolderClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && item.Tag is GameEntry game)
        {
            string? folder = Path.GetDirectoryName(game.FilePath);
            if (folder != null && Directory.Exists(folder))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = folder,
                    UseShellExecute = true
                });
            }
        }
    }

    private async void OnInstallClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            XemuBackend backend = App.Services.GetRequiredService<XemuBackend>();
            IMessageBoxService msgService = App.Services.GetRequiredService<IMessageBoxService>();
            await backend.InstallAsync("");
            await msgService.ShowWarningAsync("Xemu Installed", "Xemu installed to:\n" + XemuBackend.InstallDir);
        }
        catch (Exception ex)
        {
            IMessageBoxService msgService = App.Services.GetRequiredService<IMessageBoxService>();
            await msgService.ShowErrorAsync("Install Failed", ex.Message);
        }
    }

    private async void OnUpdateClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            XemuBackend backend = App.Services.GetRequiredService<XemuBackend>();
            IMessageBoxService msgService = App.Services.GetRequiredService<IMessageBoxService>();
            if (await backend.IsUpdateAvailableAsync())
            {
                await backend.UpdateAsync();
                await msgService.ShowWarningAsync("Update Complete", "Xemu updated to v" + backend.GetInstalledVersion());
            }
            else
            {
                await msgService.ShowWarningAsync("No Update", "Xemu is already up to date (v" + backend.GetInstalledVersion() + ")");
            }
        }
        catch (Exception ex)
        {
            IMessageBoxService msgService = App.Services.GetRequiredService<IMessageBoxService>();
            await msgService.ShowErrorAsync("Update Check Failed", ex.Message);
        }
    }
}