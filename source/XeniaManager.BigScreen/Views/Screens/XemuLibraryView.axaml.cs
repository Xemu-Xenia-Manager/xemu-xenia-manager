using System;
using System.ComponentModel;
using Avalonia.Controls;
using XeniaManager.BigScreen.ViewModels.Items;
using XeniaManager.BigScreen.ViewModels.Screens;

namespace XeniaManager.BigScreen.Views.Screens;

public partial class XemuLibraryView : UserControl
{
    public XemuLibraryView()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is XemuLibraryViewModel vm)
        {
            vm.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(XemuLibraryViewModel.SelectedCard) &&
            DataContext is XemuLibraryViewModel vm)
        {
            ScrollToSelected(vm);
        }
    }

    private void ScrollToSelected(XemuLibraryViewModel vm)
    {
        XemuCardViewModel? card = vm.SelectedCard;
        if (card == null)
        {
            return;
        }

        if (vm.IsListView)
        {
            GamesList.ScrollIntoView(card);
        }
        else
        {
            GamesRow.ScrollIntoView(card);
        }
    }
}