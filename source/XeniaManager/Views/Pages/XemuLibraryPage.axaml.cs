using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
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
    private int _lastSelectedIndex = -1;

    public XemuLibraryPage()
    {
        InitializeComponent();
        _viewModel = App.Services.GetRequiredService<XemuLibraryPageViewModel>();
        DataContext = _viewModel;

        int index = GetSortIndex(_viewModel.SortKey, _viewModel.SortAscending);
        if (index >= 0)
        {
            SortCombo.SelectedIndex = index;
        }

        GridView.IsVisible = _viewModel.IsGridView;
        ListView.IsVisible = !_viewModel.IsGridView;
    }

    private static int GetSortIndex(string key, bool ascending)
    {
        return (key, ascending) switch
        {
            ("name", true) => 0,
            ("name", false) => 1,
            ("compat", false) => 2,
            ("compat", true) => 3,
            ("titleId", true) => 4,
            ("titleId", false) => 5,
            ("lastPlayed", false) => 6,
            ("lastPlayed", true) => 7,
            ("timePlayed", false) => 8,
            ("timePlayed", true) => 9,
            _ => 0
        };
    }

    private void OnViewToggleClick(object? sender, RoutedEventArgs e)
    {
        _viewModel.IsGridView = !_viewModel.IsGridView;
        GridView.IsVisible = _viewModel.IsGridView;
        ListView.IsVisible = !_viewModel.IsGridView;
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

    // ─── Arrow key scrolling ────────────────────────────────────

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

    private void OnBackgroundPressed(object? sender, PointerPressedEventArgs e)
    {
        // Only deselect if the click wasn't on a game card
        if (e.Source is Border border && border.Tag is GameEntry)
        {
            return;
        }

        if (_viewModel.HasSelectedGames)
        {
            _viewModel.ClearSelectionCommand.Execute(null);
        }
    }

    // ─── Drag & Drop ────────────────────────────────────────────

    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.Contains(DataFormat.File))
        {
            e.DragEffects = DragDropEffects.Copy;
        }
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.Contains(DataFormat.File))
        {
            e.DragEffects = DragDropEffects.Copy;
            if (this.FindControl<Border>("DragOverlay") is { } overlay)
            {
                overlay.IsVisible = true;
            }
        }
        else
        {
            e.DragEffects = DragDropEffects.None;
        }
    }

    private void OnDragLeave(object? sender, DragEventArgs e)
    {
        if (this.FindControl<Border>("DragOverlay") is { } overlay)
        {
            overlay.IsVisible = false;
        }
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        if (this.FindControl<Border>("DragOverlay") is { } overlay)
        {
            overlay.IsVisible = false;
        }

        if (e.DataTransfer.TryGetFiles() is { } files)
        {
            List<string> paths = files
                .Select(f => f.Path.LocalPath)
                .ToList();

            if (paths.Count > 0)
            {
                _ = _viewModel.AddFilesFromDropCommand.ExecuteAsync(paths);
            }
        }
    }

    // ─── Selection (Ctrl/Shift+Click) ───────────────────────────

    private void OnGameTapped(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Border border || border.Tag is not GameEntry game)
        {
            return;
        }

        e.Handled = true;

        int index = _viewModel.Games.IndexOf(game);
        if (index < 0)
        {
            return;
        }

        KeyModifiers modifiers = e.KeyModifiers;

        if (modifiers.HasFlag(KeyModifiers.Shift) && _lastSelectedIndex >= 0)
        {
            int start = Math.Min(_lastSelectedIndex, index);
            int end = Math.Max(_lastSelectedIndex, index);
            for (int i = start; i <= end; i++)
            {
                _viewModel.Games[i].IsSelected = true;
            }
        }
        else if (modifiers.HasFlag(KeyModifiers.Control))
        {
            game.IsSelected = !game.IsSelected;
        }
        else
        {
            foreach (GameEntry g in _viewModel.Games)
            {
                g.IsSelected = false;
            }

            game.IsSelected = true;
        }

        _lastSelectedIndex = index;
        _viewModel.NotifySelectionChanged();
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

    private void OnSettingsClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && item.Tag is GameEntry game)
        {
            NavigationService navService = App.Services.GetRequiredService<NavigationService>();
            navService.NavigateToPerGameSettings(game);
        }
    }

    private void OnGameInfoClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && item.Tag is GameEntry game)
        {
            _viewModel.OpenGameInfo(game);
        }
    }

    private async void OnChangeNameClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && item.Tag is GameEntry game)
        {
            await _viewModel.RenameGameAsync(game);
        }
    }

    private async void OnRemoveFromLibraryClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && item.Tag is GameEntry game)
        {
            await _viewModel.RemoveFromLibraryAsync(game);
        }
    }

    private async void OnDeleteGameFileClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && item.Tag is GameEntry game)
        {
            await _viewModel.DeleteGameFileAsync(game);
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
            _viewModel.IsInstalled = true;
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