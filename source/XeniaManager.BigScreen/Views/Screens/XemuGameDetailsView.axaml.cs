using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using XeniaManager.BigScreen.Services;
using XeniaManager.BigScreen.ViewModels.Items;
using XeniaManager.BigScreen.ViewModels.Screens;
using XeniaManager.Logging;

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
            vm.BrowseRequested += OnBrowseRequested;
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

    private async void OnBrowseRequested(XemuConfigRowViewModel row)
    {
        try
        {
            TopLevel? topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null)
            {
                return;
            }

            XemuGameDetailsViewModel vm = (XemuGameDetailsViewModel?)DataContext ?? throw new InvalidOperationException("DataContext not set");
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
                Logger.Info<XemuGameDetailsView>($"{row.Label} set to '{path}'");
            }
        }
        catch (Exception ex)
        {
            Logger.Error<XemuGameDetailsView>($"File picker failed for '{row.Label}'");
            Logger.LogExceptionDetails<XemuGameDetailsView>(ex);
        }
    }
}