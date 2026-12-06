using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.Logging;
using XeniaManager.Services;
using XeniaManager.ViewModels.Pages;
using XeniaManager.Xemu;

namespace XeniaManager.Views.Pages;

public partial class XemuLibraryPage : UserControl
{
    private XemuLibraryPageViewModel _viewModel { get; set; } = null!;
    private readonly FuncTemplate<Panel?> _gridItemsPanel;
    private readonly FuncTemplate<Panel?> _carouselItemsPanel;
    private int _lastSelectedIndex = -1;

    public XemuLibraryPage()
    {
        InitializeComponent();
        _viewModel = App.Services.GetRequiredService<XemuLibraryPageViewModel>();
        _gridItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            ItemSpacing = 12,
            LineSpacing = 12,
            ItemWidth = _viewModel.CardWidth,
            ItemHeight = _viewModel.CardHeight
        });
        _carouselItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12
        });
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        DataContext = _viewModel;

        int index = GetSortIndex(_viewModel.SortKey, _viewModel.SortAscending);
        if (index >= 0)
        {
            SortCombo.SelectedIndex = index;
        }

        UpdateViewMode();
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
        _viewModel.CycleViewMode();
        GameScrollViewer.Focus();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(XemuLibraryPageViewModel.ViewMode))
        {
            UpdateViewMode();
        }
        else if (e.PropertyName is nameof(XemuLibraryPageViewModel.ZoomLevel)
                 or nameof(XemuLibraryPageViewModel.CardWidth)
                 or nameof(XemuLibraryPageViewModel.CardHeight))
        {
            UpdateCardSizing();
        }
    }

    private void UpdateViewMode()
    {
        GridView.IsVisible = !_viewModel.IsListView;
        ListView.IsVisible = _viewModel.IsListView;
        GridView.ItemsPanel = _viewModel.IsCarouselView ? _carouselItemsPanel : _gridItemsPanel;
        GameScrollViewer.HorizontalScrollBarVisibility = _viewModel.IsCarouselView
            ? ScrollBarVisibility.Auto
            : ScrollBarVisibility.Disabled;
        GameScrollViewer.VerticalScrollBarVisibility = _viewModel.IsCarouselView
            ? ScrollBarVisibility.Disabled
            : ScrollBarVisibility.Auto;
        UpdateCardSizing();
    }

    private void UpdateCardSizing()
    {
        foreach (WrapPanel panel in GridView.GetVisualDescendants().OfType<WrapPanel>())
        {
            panel.ItemWidth = _viewModel.CardWidth;
            panel.ItemHeight = _viewModel.CardHeight;
        }

        foreach (Border card in GridView.GetVisualDescendants().OfType<Border>()
                     .Where(border => border.Tag is GameEntry))
        {
            card.Width = _viewModel.CardWidth;
            card.Height = _viewModel.CardHeight;
        }
    }

    private void OnGameCardAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is Border card)
        {
            card.Width = _viewModel.CardWidth;
            card.Height = _viewModel.CardHeight;
        }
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

    private async void OnScrollKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not ScrollViewer sv)
        {
            return;
        }

        if (!sv.IsFocused)
        {
            return;
        }

        int offset;
        if (_viewModel.IsGridView)
        {
            int columns = Math.Max(1, (int)(sv.Viewport.Width / (_viewModel.CardWidth + 12)));
            offset = e.Key switch
            {
                Key.Left => -1,
                Key.Right => 1,
                Key.Up => -columns,
                Key.Down => columns,
                _ => 0
            };
        }
        else if (_viewModel.IsCarouselView)
        {
            offset = e.Key switch
            {
                Key.Left => -1,
                Key.Right => 1,
                _ => 0
            };
        }
        else
        {
            offset = e.Key switch
            {
                Key.Up => -1,
                Key.Down => 1,
                _ => 0
            };
        }

        if (offset == 0 || _viewModel.Games.Count == 0)
        {
            return;
        }

        int currentIndex = -1;
        for (int index = 0; index < _viewModel.Games.Count; index++)
        {
            if (_viewModel.Games[index].IsSelected)
            {
                currentIndex = index;
            }
        }

        int selectedIndex = currentIndex < 0
            ? 0
            : XemuLibraryPageViewModel.WrapIndex(currentIndex, offset, _viewModel.Games.Count);
        GameEntry game = _viewModel.Games[selectedIndex];
        _viewModel.ClearSelectionCommand.Execute(null);
        game.IsSelected = true;
        _lastSelectedIndex = selectedIndex;
        _viewModel.NotifySelectionChanged();
        e.Handled = true;

        ScrollToGame(sv, game, selectedIndex);
        await _viewModel.EnsureBackCoverLoadedAsync(game);
    }

    private void ScrollToGame(ScrollViewer scrollViewer, GameEntry game, int index)
    {
        Control? item = (_viewModel.IsListView ? (Control)ListView : GridView)
            .GetVisualDescendants()
            .OfType<Control>()
            .FirstOrDefault(control => control is Border { Tag: GameEntry entry }
                                       && ReferenceEquals(entry, game));
        if (item != null)
        {
            item.BringIntoView();
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            double x = 0;
            double y = 0;
            if (_viewModel.IsCarouselView)
            {
                x = index * (_viewModel.CardWidth + 12);
            }
            else if (_viewModel.IsListView)
            {
                y = index * 64;
            }
            else
            {
                int columns = Math.Max(
                    1,
                    (int)(scrollViewer.Viewport.Width / (_viewModel.CardWidth + 12)));
                y = index / columns * (_viewModel.CardHeight + 12);
            }

            scrollViewer.Offset = new Vector(x, y);
        }, DispatcherPriority.Loaded);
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
        GameScrollViewer.Focus();
        if (game.IsSelected)
        {
            _ = _viewModel.EnsureBackCoverLoadedAsync(game);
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
            await backend.InstallAsync();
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