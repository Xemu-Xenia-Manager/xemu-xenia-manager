using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using XeniaManager.BigScreen.Controls.Cards;
using XeniaManager.BigScreen.Constants;
using XeniaManager.BigScreen.Controls.Panels;
using XeniaManager.BigScreen.Utilities;
using XeniaManager.BigScreen.ViewModels.Dashboard;
using XeniaManager.BigScreen.ViewModels.Items;
using TweenAvalonia;

namespace XeniaManager.BigScreen.Views.Dashboard;

/// <summary>
/// Dashboard content: recent game cards and option cards.
/// </summary>
public partial class DashboardView : UserControl
{
    /// <summary>
    /// The in-flight game-row reveal fade; always completes to full opacity.
    /// </summary>
    private Tween _gamesRowFade;

    /// <summary>
    /// The in-flight option-row reveal fade; always completes to full opacity.
    /// </summary>
    private Tween _optionsRowFade;

    private DashboardViewModel? _viewModel;

    public DashboardView()
    {
        InitializeComponent();
        SvGamesRow.SizeChanged += OnGamesRowSizeChanged;
        GamesRow.LayoutUpdated += OnGamesRowLayoutUpdated;
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        if (_viewModel != null)
        {
            _viewModel.RecentGameSelectionChanged -= OnRecentGameSelectionChanged;
            foreach (OptionsCardViewModel card in _viewModel.Options)
            {
                card.PropertyChanged -= OnOptionPropertyChanged;
            }
        }

        base.OnDataContextChanged(e);
        _viewModel = DataContext as DashboardViewModel;
        if (_viewModel != null)
        {
            _viewModel.RecentGameSelectionChanged += OnRecentGameSelectionChanged;
            foreach (OptionsCardViewModel card in _viewModel.Options)
            {
                card.PropertyChanged += OnOptionPropertyChanged;
            }
        }

        Dispatcher.UIThread.Post(CenterSelectedGame);
    }

    private void OnOptionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OptionsCardViewModel.IsSelected) &&
            sender is OptionsCardViewModel { IsSelected: true } card)
        {
            OptionsRow.ScrollIntoView(card);
        }
    }

    private void OnGamesRowSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        UpdateGamesRowEdgePadding();
        CenterSelectedGame();
    }

    private void OnGamesRowLayoutUpdated(object? sender, EventArgs e)
    {
        UpdateGamesRowEdgePadding();
        CenterSelectedGame();
    }

    private void OnRecentGameSelectionChanged() => Dispatcher.UIThread.Post(CenterSelectedGame);

    private void UpdateGamesRowEdgePadding()
    {
        if (GamesRow.ItemsPanelRoot is not XboxGamesRowPanel panel)
        {
            return;
        }

        double viewportWidth = SvGamesRow.Viewport.Width;
        if (viewportWidth <= 0)
        {
            viewportWidth = SvGamesRow.Bounds.Width;
        }

        double edgePadding = Math.Max(
            0,
            (viewportWidth - LayoutConstants.DashboardCardSelectedWidth) / 2);
        if (Math.Abs(panel.EdgePadding - edgePadding) > 0.5)
        {
            panel.EdgePadding = edgePadding;
        }
    }

    private void CenterSelectedGame()
    {
        if (_viewModel == null ||
            SvGamesRow.Viewport.Width <= 0 ||
            GamesRow.ItemsPanelRoot is not XboxGamesRowPanel panel)
        {
            return;
        }

        int selectedIndex = SelectionHelper.IndexOfSelected(_viewModel.RecentGames);
        if (selectedIndex < 0 || selectedIndex >= panel.Children.Count)
        {
            return;
        }

        Control selectedItem = panel.Children[selectedIndex];
        Point? itemCenter = selectedItem.TranslatePoint(
            new Point(selectedItem.Bounds.Width / 2, selectedItem.Bounds.Height / 2),
            SvGamesRow);
        if (itemCenter == null)
        {
            return;
        }

        double viewportWidth = SvGamesRow.Viewport.Width;
        double targetOffset = SvGamesRow.Offset.X + itemCenter.Value.X - viewportWidth / 2;
        double maxOffset = Math.Max(0, SvGamesRow.Extent.Width - viewportWidth);
        targetOffset = Math.Clamp(targetOffset, 0, maxOffset);

        if (Math.Abs(SvGamesRow.Offset.X - targetOffset) > 0.5)
        {
            SvGamesRow.Offset = new Vector(targetOffset, SvGamesRow.Offset.Y);
        }
    }

    /// <summary>
    /// Fades the dashboard elements (game cards + option cards) in from 0 to
    /// full opacity. Called by the shell when the splash is about to close.
    /// </summary>
    public void BeginReveal()
    {
        _gamesRowFade.Stop();
        _optionsRowFade.Stop();
        GamesRow.Opacity = 0;
        OptionsRow.Opacity = 0;
        _gamesRowFade = Tween.Opacity(GamesRow, 1, TimingConstants.LaunchFadeDuration);
        _optionsRowFade = Tween.Opacity(OptionsRow, 1, TimingConstants.LaunchFadeDuration);
    }
}