using System;
using Avalonia.Controls;
using Avalonia.Input;
using XeniaManager.BigScreen.Utilities;
using XeniaManager.BigScreen.ViewModels.Items;
using XeniaManager.BigScreen.ViewModels.Screens;

namespace XeniaManager.BigScreen.Views.Screens;

public partial class XemuGameDetailsView : UserControl
{
    public XemuGameDetailsView()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is XemuGameDetailsViewModel vm)
        {
            vm.RowSelectionChanged += OnRowSelectionChanged;
            vm.GameInfoScrollRequested += OnGameInfoScroll;
        }
    }

    private void OnGameInfoTabPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed &&
            DataContext is XemuGameDetailsViewModel vm)
        {
            vm.SelectTab(0);
        }
    }

    private void OnPerGameTabPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed &&
            DataContext is XemuGameDetailsViewModel vm)
        {
            vm.SelectTab(1);
        }
    }

    private void OnChangeNamePressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed &&
            DataContext is XemuGameDetailsViewModel vm)
        {
            TaskUtilities.RunSafely<XemuGameDetailsViewModel>(
                vm.RenameGameAsync, "Renaming Xemu game");
        }
    }

    private void OnPerGameRowPointerEntered(object? sender, PointerEventArgs e)
    {
        if (DataContext is XemuGameDetailsViewModel vm &&
            sender is Control { DataContext: XemuConfigRowViewModel row })
        {
            vm.SelectPerGameRow(row);
        }
    }

    private void OnPerGameRowPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ||
            DataContext is not XemuGameDetailsViewModel vm ||
            sender is not Control { DataContext: XemuConfigRowViewModel row })
        {
            return;
        }

        vm.SelectPerGameRow(row);
    }

    private void OnPerGamePathPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ||
            DataContext is not XemuGameDetailsViewModel vm ||
            sender is not Control { DataContext: XemuConfigRowViewModel row })
        {
            return;
        }

        e.Handled = true;
        vm.ActivatePerGameRow(row);
    }

    private void OnRowSelectionChanged(XemuConfigRowViewModel row) => PerGameList.ScrollIntoView(row);

    private void OnGameInfoScroll(int delta)
    {
        if (delta > 0)
        {
            SvGameInfo.LineDown();
        }
        else
        {
            SvGameInfo.LineUp();
        }
    }
}