using System;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using XeniaManager.BigScreen.Constants;
using XeniaManager.BigScreen.ViewModels.Items;
using XeniaManager.BigScreen.ViewModels.Screens;

namespace XeniaManager.BigScreen.Views.Screens;

public partial class XemuLibraryView : UserControl
{
    private XemuLibraryViewModel? _viewModel;

    public XemuLibraryView()
    {
        InitializeComponent();
        SvGrid.LayoutUpdated += OnGridLayoutUpdated;
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel != null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.ListDetailsScrollRequested -= OnListDetailsScrollRequested;
        }

        _viewModel = DataContext as XemuLibraryViewModel;
        if (_viewModel != null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.ListDetailsScrollRequested += OnListDetailsScrollRequested;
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

    private void OnGridLayoutUpdated(object? sender, EventArgs e)
    {
        if (DataContext is not XemuLibraryViewModel vm || !vm.IsGridView)
        {
            return;
        }

        double width = SvGrid.Bounds.Width;
        if (width <= 0)
        {
            return;
        }

        int cols = Math.Max(1, (int)(width / LayoutConstants.XemuCardWidth));
        if (cols != vm.GridColumns)
        {
            vm.GridColumns = cols;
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
        else if (vm.IsGridView)
        {
            GamesGrid.ScrollIntoView(card);
        }
        else
        {
            GamesRow.ScrollIntoView(card);
        }
    }

    private void OnListDetailsScrollRequested(int delta) => GameInfoPanel.ScrollLine(delta);

    private void OnListDetailsPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed &&
            DataContext is XemuLibraryViewModel vm &&
            !vm.IsListDetailsFocused)
        {
            vm.FocusListDetails();
        }
    }
}