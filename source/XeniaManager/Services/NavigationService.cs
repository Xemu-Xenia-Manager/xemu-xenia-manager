using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FluentAvalonia.UI.Controls;
using FluentAvalonia.UI.Media.Animation;
using FluentIcons.Common;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.Controls;
using XeniaManager.Core.Constants;
using XeniaManager.Logging;
using XeniaManager.Core.Manage;
using XeniaManager.Core.Models;
using XeniaManager.Core.Services;
using XeniaManager.Core.Settings;
using XeniaManager.Core.Utilities;
using XeniaManager.Views.Pages;
using XeniaManager.Xemu;

namespace XeniaManager.Services;

public class NavigationService
{
    private const string BigScreenExecutable = "XeniaManager.BigScreen.exe";

    private FAFrame? _contentFrame;
    private FANavigationView? _navigationView;
    private string? _currentPageTag;

    public string? CurrentPageTag
    {
        get { return _currentPageTag; }
    }

    public event EventHandler<string>? Navigated;

    private readonly IMessageBoxService _messageBoxService = App.Services.GetRequiredService<IMessageBoxService>();

    public void SetContentFrame(FAFrame frame)
    {
        Logger.Debug<NavigationService>($"Setting content frame");
        _contentFrame = frame;
        Logger.Debug<NavigationService>($"Content frame set");
    }

    public void SetNavigationView(FANavigationView navigationView)
    {
        Logger.Debug<NavigationService>($"Setting navigation view");
        _navigationView = navigationView;
        Logger.Debug<NavigationService>($"Navigation view set");
    }

    public async Task LaunchBigScreen()
    {
        string? bigScreenPath = ResolveBigScreenPath();
        if (bigScreenPath == null)
        {
            Logger.Warning<NavigationService>("BigScreen executable not found");
            await _messageBoxService.ShowWarningAsync(
                LocalizationHelper.GetText("NavigationService.BigScreenNotFound.Title"),
                LocalizationHelper.GetText("NavigationService.BigScreenNotFound.Message"));
            return;
        }

        Logger.Info<NavigationService>($"Launching BigScreen from '{bigScreenPath}'");
        try
        {
            Process? bigScreen = Process.Start(new ProcessStartInfo
            {
                FileName = bigScreenPath,
                UseShellExecute = true
            });
            if (bigScreen == null)
            {
                Logger.Error<NavigationService>("Failed to start BigScreen process");
                return;
            }

            EventManager.Instance.DisableWindow();
            App.MainWindow?.Hide();
            Logger.Info<NavigationService>($"Main window hidden until BigScreen exits (PID {bigScreen.Id})");

            await bigScreen.WaitForExitAsync();
            Logger.Info<NavigationService>($"BigScreen exited with code {bigScreen.ExitCode}");

            if (bigScreen.ExitCode == ProcessExitCodes.CloseEverything)
            {
                Logger.Info<NavigationService>("BigScreen closed everything - shutting down Xenia Manager");
                App.MainWindow?.Close();
                return;
            }

            App.MainWindow?.Show();
            EventManager.Instance.EnableWindow();
        }
        catch (Exception ex)
        {
            Logger.Error<NavigationService>("Failed to launch BigScreen");
            Logger.LogExceptionDetails<NavigationService>(ex);
            App.MainWindow?.Show();
            EventManager.Instance.EnableWindow();
        }
    }

    private static string? ResolveBigScreenPath()
    {
        string baseDirectory = AppPathResolver.BaseDirectory();
        string sideBySide = Path.Combine(baseDirectory, BigScreenExecutable);
        if (File.Exists(sideBySide))
        {
            return sideBySide;
        }

        DirectoryInfo current = new DirectoryInfo(baseDirectory);
        string tfm = current.Name;
        string? config = current.Parent?.Name;

        for (int i = 0; i < 6 && current != null; i++, current = current.Parent!)
        {
            string sibling = Path.Combine(current.FullName, "XeniaManager.BigScreen", "bin", config ?? string.Empty, tfm);
            string siblingPath = Path.Combine(sibling, BigScreenExecutable);
            if (File.Exists(siblingPath))
            {
                return siblingPath;
            }
        }

        return null;
    }

    public async Task Navigate(FANavigationViewItem navigationViewItem, FAFrame? contentFrame = null)
    {
        string tag = navigationViewItem.Tag?.ToString() ?? string.Empty;
        Logger.Debug<NavigationService>($"Navigate called to: {tag}");
        await NavigateToTag(tag, contentFrame);
    }

    public async Task NavigateToTag(string tag, FAFrame? contentFrame = null)
    {
        FAFrame? frame = contentFrame ?? _contentFrame;

        if (frame == null)
        {
            Logger.Error<NavigationService>("Cannot navigate because we're missing the ContentFrame");
            throw new Exception($"Cannot navigate to {tag} because we're missing the ContentFrame");
        }

        Logger.Info<NavigationService>($"Starting navigation to tag: {tag}");

        Settings settings = App.Services.GetRequiredService<Settings>();
        List<XeniaVersion> installedVersions = settings.GetInstalledVersions(settings);

        switch (tag)
        {
            case "Open":
                Logger.Info<NavigationService>("Processing 'Open' tag - attempting to launch Xenia");
                try
                {
                    Logger.Info<NavigationService>($"Found {installedVersions.Count} installed Xenia versions: [{string.Join(", ", installedVersions)}]");

                    switch (installedVersions.Count)
                    {
                        case 0:
                            Logger.Error<NavigationService>("No Xenia installations found");
                            await _messageBoxService.ShowWarningAsync(
                                LocalizationHelper.GetText("NavigationService.NoXeniaInstalled.Title"),
                                LocalizationHelper.GetText("NavigationService.NoXeniaInstalled.Message"));
                            return;
                        case 1:
                            Logger.Info<NavigationService>($"Only one Xenia version installed: {installedVersions[0]}, launching directly");
                            EventManager.Instance.DisableWindow();
                            await Launcher.LaunchEmulatorAsync(installedVersions[0]);
                            EventManager.Instance.EnableWindow();
                            break;
                        default:
                            Logger.Info<NavigationService>($"Multiple Xenia versions installed ({installedVersions.Count}), showing selection dialog");
                            XeniaVersion? chosen = await XeniaSelectionDialog.ShowAsync(installedVersions);
                            if (chosen is { } version)
                            {
                                Logger.Info<NavigationService>($"User selected Xenia version: {chosen}, proceeding with launch");
                                EventManager.Instance.DisableWindow();
                                await Launcher.LaunchEmulatorAsync(version);
                                EventManager.Instance.EnableWindow();
                            }
                            else
                            {
                                Logger.Info<NavigationService>("Xenia version selection was cancelled by user");
                            }

                            break;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error<NavigationService>($"Error occurred while processing 'Open' tag: {ex.Message}");
                    EventManager.Instance.EnableWindow();
                    throw;
                }

                return;
            case "BigScreen":
                Logger.Info<NavigationService>("Processing 'BigScreen' tag - attempting to launch BigScreen");
                await LaunchBigScreen();
                return;
            case "Library":
                Logger.Debug<NavigationService>("Navigating to Library page");
                frame.Navigate(typeof(LibraryPage), null, new FAEntranceNavigationTransitionInfo());
                break;
            case "XeniaSettings":
                Logger.Debug<NavigationService>("Navigating to Xenia Settings page");
                frame.Navigate(typeof(XeniaSettingsPage), null, new FAEntranceNavigationTransitionInfo());
                break;
            case "Manage":
                Logger.Debug<NavigationService>("Navigating to Manage page");
                frame.Navigate(typeof(ManagePage), null, new FAEntranceNavigationTransitionInfo());
                break;
            case "About":
                Logger.Debug<NavigationService>("Navigating to About page");
                frame.Navigate(typeof(AboutPage), null, new FAEntranceNavigationTransitionInfo());
                break;
            case "Settings":
                Logger.Debug<NavigationService>("Navigating to Settings page");
                frame.Navigate(typeof(SettingsPage), null, new FAEntranceNavigationTransitionInfo());
                break;
            case "XemuLibrary":
                Logger.Debug<NavigationService>("Navigating to Xemu Library page");
                frame.Navigate(typeof(XemuLibraryPage), null, new FAEntranceNavigationTransitionInfo());
                break;
            case "XemuSettings":
                Logger.Debug<NavigationService>("Navigating to Xemu Settings page");
                frame.Navigate(typeof(XemuSettingsPage), null, new FAEntranceNavigationTransitionInfo());
                break;
            default:
                Logger.Warning<NavigationService>($"Unknown navigation tag requested: {tag}");
                return;
        }

        _currentPageTag = tag;

        if (_navigationView != null)
        {
            FANavigationViewItem? item = FindNavigationItemByTag(tag);
            if (item != null)
            {
                Logger.Trace<NavigationService>($"Found navigation item for tag '{tag}', updating icon");
                SetSelectedIcon(item);
            }
            else
            {
                Logger.Warning<NavigationService>($"Could not find navigation item for tag: {tag}");
            }
        }

        UpdateSelection(tag);
        Navigated?.Invoke(this, tag);
        Logger.Info<NavigationService>($"Navigation to tag '{tag}' completed successfully");
    }

    public void NavigateToPerGameSettings(GameEntry game)
    {
        if (_contentFrame == null)
        {
            Logger.Error<NavigationService>("Cannot navigate to per-game settings: ContentFrame is null");
            return;
        }

        Logger.Info<NavigationService>($"Navigating to Xemu Per-Game Settings for: {game.Name}");
        _contentFrame.Navigate(typeof(XemuPerGameSettingsPage), game, new FAEntranceNavigationTransitionInfo());
    }

    private void UpdateSelection(string tag)
    {
        if (_navigationView == null)
        {
            return;
        }

        FANavigationViewItem? item = FindNavigationItemByTag(tag);
        if (item != null)
        {
            _navigationView.SelectedItem = item;
            SetSelectedIcon(item);
            Logger.Trace<NavigationService>($"Selection updated to: {tag}");
        }
        else
        {
            Logger.Warning<NavigationService>($"Cannot find navigation item for tag: {tag}");
        }
    }

    private void SetSelectedIcon(FANavigationViewItem? selectedItem)
    {
        if (_navigationView == null)
        {
            return;
        }

        Logger.Trace<NavigationService>("Updating icon variants for selected item");

        foreach (FANavigationViewItem item in _navigationView.MenuItems.OfType<FANavigationViewItem>())
        {
            if (item.Content is FluentIcons.Avalonia.Fluent.SymbolIcon icon)
            {
                icon.IconVariant = item == selectedItem ? IconVariant.Filled : IconVariant.Regular;
            }
        }

        foreach (FANavigationViewItem item in _navigationView.FooterMenuItems.OfType<FANavigationViewItem>())
        {
            if (item.Content is FluentIcons.Avalonia.Fluent.SymbolIcon icon)
            {
                icon.IconVariant = item == selectedItem ? IconVariant.Filled : IconVariant.Regular;
            }
        }
    }

    private FANavigationViewItem? FindNavigationItemByTag(string tag)
    {
        if (_navigationView == null)
        {
            return null;
        }

        FANavigationViewItem? menuItem = _navigationView.MenuItems.OfType<FANavigationViewItem>().FirstOrDefault(x => x.Tag?.ToString() == tag);
        if (menuItem != null)
        {
            Logger.Trace<NavigationService>($"Found item '{tag}' in menu items");
            return menuItem;
        }

        FANavigationViewItem? footerItem = _navigationView.FooterMenuItems.OfType<FANavigationViewItem>().FirstOrDefault(x => x.Tag?.ToString() == tag);
        Logger.Trace<NavigationService>(footerItem != null ? $"Found item '{tag}' in footer items" : $"Item '{tag}' not found in menu or footer");
        return footerItem;
    }
}