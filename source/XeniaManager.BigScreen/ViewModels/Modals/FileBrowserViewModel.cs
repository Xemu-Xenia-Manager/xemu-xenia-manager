using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Security;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using XeniaManager.BigScreen.Models;
using XeniaManager.BigScreen.Utilities;
using XeniaManager.Core.Utilities;
using XeniaManager.Logging;

namespace XeniaManager.BigScreen.ViewModels.Modals;

public partial class FileBrowserViewModel : ModalViewModelBase<string?>
{
    private bool _disposed;
    private int _loadGeneration;

    public ObservableCollection<FileBrowserEntryViewModel> Entries { get; } = [];

    public string Title { get; }

    public string LocationDisplay
    {
        get
        {
            return string.IsNullOrEmpty(CurrentPath)
                ? LocalizationHelper.GetText("FileBrowser.ThisPC")
                : CurrentPath;
        }
    }

    public bool HasError
    {
        get
        {
            return !string.IsNullOrWhiteSpace(ErrorMessage);
        }
    }

    public bool IsEmpty
    {
        get
        {
            return !IsLoading && Entries.Count == 0 && !HasError;
        }
    }

    [ObservableProperty] private string _currentPath = string.Empty;
    [ObservableProperty] private string _errorMessage = string.Empty;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private FileBrowserEntryViewModel? _selectedEntry;

    public FileBrowserViewModel(string settingLabel, string? currentPath)
    {
        Title = string.Format(LocalizationHelper.GetText("FileBrowser.Title"), settingLabel);
        _ = InitializeAsync(currentPath);
    }

    partial void OnCurrentPathChanged(string value) => OnPropertyChanged(nameof(LocationDisplay));

    partial void OnErrorMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(IsEmpty));
    }

    partial void OnIsLoadingChanged(bool value) => OnPropertyChanged(nameof(IsEmpty));

    partial void OnSelectedEntryChanged(
        FileBrowserEntryViewModel? oldValue,
        FileBrowserEntryViewModel? newValue)
    {
        if (oldValue != null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue != null)
        {
            newValue.IsSelected = true;
        }
    }

    private async Task InitializeAsync(string? currentPath)
    {
        if (!string.IsNullOrWhiteSpace(currentPath)
            && !string.Equals(currentPath, "(not set)", StringComparison.Ordinal))
        {
            try
            {
                string fullPath = Path.GetFullPath(currentPath);
                if (Directory.Exists(fullPath))
                {
                    await LoadDirectoryAsync(fullPath);
                    return;
                }

                string? parentPath = Path.GetDirectoryName(fullPath);
                if (parentPath != null && Directory.Exists(parentPath))
                {
                    await LoadDirectoryAsync(parentPath, fullPath);
                    return;
                }

                ErrorMessage = string.Format(
                    LocalizationHelper.GetText("FileBrowser.StartLocationMissing"),
                    fullPath);
            }
            catch (Exception ex) when (IsFileSystemError(ex))
            {
                ErrorMessage = string.Format(
                    LocalizationHelper.GetText("FileBrowser.StartLocationMissing"),
                    currentPath);
                Logger.Warning<FileBrowserViewModel>($"Could not open the configured path '{currentPath}'");
                Logger.LogExceptionDetails<FileBrowserViewModel>(ex);
            }
        }

        await LoadDrivesAsync(false);
    }

    private async Task LoadDirectoryAsync(string path, string? selectedPath = null)
    {
        if (_disposed)
        {
            return;
        }

        int generation = ++_loadGeneration;
        CurrentPath = path;
        ErrorMessage = string.Empty;
        IsLoading = true;
        SelectedEntry = null;
        Entries.Clear();
        OnPropertyChanged(nameof(IsEmpty));

        try
        {
            FileBrowserEntryViewModel[] entries = await Task.Run(() => EnumerateDirectory(path));
            if (_disposed || generation != _loadGeneration)
            {
                return;
            }

            foreach (FileBrowserEntryViewModel entry in entries)
            {
                Entries.Add(entry);
            }

            SelectedEntry = entries.FirstOrDefault(entry =>
                                selectedPath != null
                                && string.Equals(entry.FullPath, selectedPath, StringComparison.OrdinalIgnoreCase))
                            ?? entries.FirstOrDefault();
        }
        catch (Exception ex) when (IsFileSystemError(ex))
        {
            if (_disposed || generation != _loadGeneration)
            {
                return;
            }

            ErrorMessage = string.Format(LocalizationHelper.GetText("FileBrowser.LoadFailed"), ex.Message);
            Logger.Warning<FileBrowserViewModel>($"Could not list files in '{path}'");
            Logger.LogExceptionDetails<FileBrowserViewModel>(ex);
        }
        finally
        {
            if (!_disposed && generation == _loadGeneration)
            {
                IsLoading = false;
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    private async Task LoadDrivesAsync(bool clearError = true)
    {
        if (_disposed)
        {
            return;
        }

        int generation = ++_loadGeneration;
        CurrentPath = string.Empty;
        if (clearError)
        {
            ErrorMessage = string.Empty;
        }

        IsLoading = true;
        SelectedEntry = null;
        Entries.Clear();
        OnPropertyChanged(nameof(IsEmpty));

        try
        {
            FileBrowserEntryViewModel[] drives = await Task.Run(() =>
                DriveInfo.GetDrives()
                    .Select(drive => new FileBrowserEntryViewModel(drive.Name, drive.Name, true))
                    .OrderBy(drive => drive.Name, StringComparer.OrdinalIgnoreCase)
                    .ToArray());
            if (_disposed || generation != _loadGeneration)
            {
                return;
            }

            foreach (FileBrowserEntryViewModel drive in drives)
            {
                Entries.Add(drive);
            }

            SelectedEntry = drives.FirstOrDefault();
        }
        catch (Exception ex) when (IsFileSystemError(ex))
        {
            if (_disposed || generation != _loadGeneration)
            {
                return;
            }

            ErrorMessage = string.Format(LocalizationHelper.GetText("FileBrowser.LoadFailed"), ex.Message);
            Logger.Warning<FileBrowserViewModel>("Could not list available drives");
            Logger.LogExceptionDetails<FileBrowserViewModel>(ex);
        }
        finally
        {
            if (!_disposed && generation == _loadGeneration)
            {
                IsLoading = false;
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    private static FileBrowserEntryViewModel[] EnumerateDirectory(string path)
    {
        FileBrowserEntryViewModel[] directories = Directory.EnumerateDirectories(path)
            .Select(directory => new FileBrowserEntryViewModel(
                Path.GetFileName(Path.TrimEndingDirectorySeparator(directory)),
                directory,
                true))
            .ToArray();
        FileBrowserEntryViewModel[] files = Directory.EnumerateFiles(path)
            .Select(file => new FileBrowserEntryViewModel(Path.GetFileName(file), file, false))
            .ToArray();

        return directories
            .Concat(files)
            .OrderByDescending(entry => entry.IsDirectory)
            .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static bool IsFileSystemError(Exception exception)
        => exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException
            or SecurityException;

    private void MoveSelection(int delta)
    {
        if (Entries.Count == 0)
        {
            return;
        }

        int index = Entries.IndexOf(SelectedEntry!);
        int target = index < 0
            ? 0
            : Math.Clamp(index + delta, 0, Entries.Count - 1);
        SelectedEntry = Entries[target];
    }

    private void ActivateSelectedEntry()
    {
        if (SelectedEntry is not { } entry)
        {
            return;
        }

        if (entry.IsDirectory)
        {
            _ = LoadDirectoryAsync(entry.FullPath);
            return;
        }

        Close(entry.FullPath);
    }

    private void NavigateBack()
    {
        if (string.IsNullOrEmpty(CurrentPath))
        {
            Close(null);
            return;
        }

        string currentPath = CurrentPath;
        DirectoryInfo? parent = Directory.GetParent(currentPath);
        if (parent == null)
        {
            Close(null);
            return;
        }

        _ = LoadDirectoryAsync(parent.FullName, currentPath);
    }

    public override bool HandleInput(NavigationCommand command)
    {
        if (command == NavigationCommand.Back)
        {
            NavigateBack();
            return true;
        }

        if (IsLoading)
        {
            return true;
        }

        switch (command)
        {
            case NavigationCommand.MoveUp:
                MoveSelection(-1);
                return true;
            case NavigationCommand.MoveDown:
                MoveSelection(1);
                return true;
            case NavigationCommand.Activate:
                ActivateSelectedEntry();
                return true;
            default:
                return false;
        }
    }

    public override void Dispose() => _disposed = true;
}

public partial class FileBrowserEntryViewModel : ObservableObject, ISelectable
{
    public string Name { get; }
    public string FullPath { get; }
    public bool IsDirectory { get; }

    [ObservableProperty] private bool _isSelected;

    public FileBrowserEntryViewModel(string name, string fullPath, bool isDirectory)
    {
        Name = name;
        FullPath = fullPath;
        IsDirectory = isDirectory;
    }
}