using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.VisualTree;
using XeniaManager.BigScreen.ViewModels.Items;
using XeniaManager.BigScreen.ViewModels.Screens;
using XeniaManager.Logging;

namespace XeniaManager.BigScreen.Views.Screens;

public partial class XemuSettingsView : UserControl
{
    private void OnRowSelectionChanged(XemuConfigRowViewModel row)
    {
        Border? card = SvSettings.GetVisualDescendants().OfType<Border>()
            .FirstOrDefault(b => ReferenceEquals(b.DataContext, row));
        card?.BringIntoView();
    }

    private void OnEditorOpened(XemuConfigRowViewModel row)
    {
        foreach (ComboBox combo in SvSettings.GetVisualDescendants().OfType<ComboBox>())
        {
            if (ReferenceEquals(combo.DataContext, row))
            {
                combo.IsDropDownOpen = true;
                combo.Focus();
                return;
            }
        }
    }

    private void OnEditorClosed()
    {
        foreach (ComboBox combo in SvSettings.GetVisualDescendants().OfType<ComboBox>())
        {
            combo.IsDropDownOpen = false;
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is XemuSettingsViewModel vm)
        {
            vm.RowSelectionChanged += OnRowSelectionChanged;
            vm.EditorOpened += OnEditorOpened;
            vm.EditorClosed += OnEditorClosed;
            Logger.Debug<XemuSettingsView>($"Xemu settings attached: {vm.Rows.Count} rows");
        }
    }

    public XemuSettingsView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }
}