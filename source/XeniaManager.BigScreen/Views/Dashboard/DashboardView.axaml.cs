using System;
using System.ComponentModel;
using Avalonia.Controls;
using XeniaManager.BigScreen.Constants;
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

    public DashboardView()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is DashboardViewModel vm)
        {
            foreach (OptionsCardViewModel card in vm.Options)
            {
                card.PropertyChanged += OnOptionPropertyChanged;
            }
        }
    }

    private void OnOptionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OptionsCardViewModel.IsSelected) &&
            sender is OptionsCardViewModel { IsSelected: true } card)
        {
            OptionsRow.ScrollIntoView(card);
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