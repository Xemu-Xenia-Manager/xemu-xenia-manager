using System;
using Avalonia.Controls;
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