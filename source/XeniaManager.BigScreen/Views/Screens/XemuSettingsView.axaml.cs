using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using XeniaManager.BigScreen.Services;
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

    private async void OnBrowseRequested(XemuConfigRowViewModel row)
    {
        try
        {
            TopLevel? topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null)
            {
                return;
            }

            XemuSettingsViewModel vm = (XemuSettingsViewModel?)DataContext ?? throw new InvalidOperationException("DataContext not set");
            VirtualMouseService mouse = vm.VirtualMouse;
            mouse.Start();

            IReadOnlyList<IStorageFile> files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = $"Select {row.Label}",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("All Files")
                    {
                        Patterns = new[]
                        {
                            "*.*"
                        }
                    }
                }
            });

            mouse.Stop();

            if (files.Count > 0)
            {
                string path = files[0].Path.LocalPath;
                row.SetPath(path);
                Logger.Info<XemuSettingsView>($"{row.Label} set to '{path}'");
            }
        }
        catch (Exception ex)
        {
            Logger.Error<XemuSettingsView>($"File picker failed for '{row.Label}'");
            Logger.LogExceptionDetails<XemuSettingsView>(ex);
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is XemuSettingsViewModel vm)
        {
            vm.RowSelectionChanged += OnRowSelectionChanged;
            vm.EditorOpened += OnEditorOpened;
            vm.EditorClosed += OnEditorClosed;
            vm.BrowseRequested += OnBrowseRequested;
            Logger.Debug<XemuSettingsView>($"Xemu settings attached: {vm.Rows.Count} rows");
        }
    }

    public XemuSettingsView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }
}