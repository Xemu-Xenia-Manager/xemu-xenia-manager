using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Microsoft.Extensions.DependencyInjection;
using XeniaManager.Logging;
using XeniaManager.Services;
using XeniaManager.ViewModels.Pages;
using XeniaManager.Xemu;

namespace XeniaManager.Views.Pages;

public partial class XemuGameInfoPage : UserControl
{
    private XemuGameInfoPageViewModel? _viewModel;

    public XemuGameInfoPage()
    {
        InitializeComponent();
        if (XemuGameInfoContext.CurrentGame is { } game)
        {
            _viewModel = new XemuGameInfoPageViewModel(game);
            DataContext = _viewModel;
            GameIdTextBox.Text = _viewModel.Tag.Length > 0
                ? _viewModel.Tag
                : _viewModel.TitleId;
            CatalogSearchTextBox.Text = game.Name;
            _ = _viewModel.LoadAsync();
        }
    }

    private async void OnBackClick(object? sender, RoutedEventArgs e) => await NavigateToLibraryAsync();

    private async void OnChangeNameClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel == null)
        {
            return;
        }

        XemuLibraryPageViewModel libraryViewModel =
            App.Services.GetRequiredService<XemuLibraryPageViewModel>();
        if (await libraryViewModel.RenameGameAsync(_viewModel.Game))
        {
            _viewModel.RefreshGameInfo();
        }
    }

    private async void OnLaunchClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel == null)
        {
            return;
        }

        try
        {
            XemuBackend backend = App.Services.GetRequiredService<XemuBackend>();
            if (!await backend.IsInstalledAsync())
            {
                PageStatusText.Text = "Install Xemu before launching a game.";
                return;
            }

            PageStatusText.Text = $"Launching {_viewModel.Game.Name}...";
            await backend.LaunchGameAsync(_viewModel.Game);
            PageStatusText.Text = $"Xemu launched for {_viewModel.Game.Name}.";
        }
        catch (Exception ex)
        {
            Logger.Error<XemuGameInfoPage>($"Could not launch '{_viewModel.Game.Name}'.");
            Logger.LogExceptionDetails<XemuGameInfoPage>(ex);
            PageStatusText.Text = $"Could not launch {_viewModel.Game.Name}: {ex.Message}";
        }
    }

    private void OnSettingsClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel != null)
        {
            App.Services.GetRequiredService<NavigationService>()
                .NavigateToPerGameSettings(_viewModel.Game);
        }
    }

    private void OnOpenFolderClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel == null)
        {
            return;
        }

        string? folder = Path.GetDirectoryName(_viewModel.Game.FilePath);
        if (folder == null || !Directory.Exists(folder))
        {
            PageStatusText.Text = "The game folder could not be found.";
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = folder,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Logger.Error<XemuGameInfoPage>("Could not open the game folder.");
            Logger.LogExceptionDetails<XemuGameInfoPage>(ex);
            PageStatusText.Text = $"Could not open the game folder: {ex.Message}";
        }
    }

    private void OnCatalogSearchClick(object? sender, RoutedEventArgs e)
        => _viewModel?.SearchCatalog(CatalogSearchTextBox.Text ?? string.Empty);

    private async void OnKeepCatalogInfoClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel?.SelectedCatalogSearchEntry is not { } selectedEntry
            || _viewModel.IsSavingCatalogInfo)
        {
            return;
        }

        _viewModel.IsSavingCatalogInfo = true;
        try
        {
            XboxGameCatalogEntry savedEntry = await _viewModel.Metadata.SaveCatalogEntryAsync(
                selectedEntry,
                _viewModel.Game.TitleId,
                _viewModel.Game.Tag,
                _viewModel.Game.Name);

            if (string.IsNullOrWhiteSpace(_viewModel.Game.TitleId)
                && !string.IsNullOrWhiteSpace(savedEntry.TitleId))
            {
                _viewModel.Game.TitleId = savedEntry.TitleId;
            }

            if (string.IsNullOrWhiteSpace(_viewModel.Game.Tag)
                && !string.IsNullOrWhiteSpace(savedEntry.Tag))
            {
                _viewModel.Game.Tag = savedEntry.Tag;
            }

            GameIdTextBox.Text = _viewModel.Tag.Length > 0
                ? _viewModel.Tag
                : _viewModel.TitleId;
            _viewModel.RefreshGameInfo();

            bool hasGameIdentifiers =
                !string.IsNullOrWhiteSpace(_viewModel.Game.TitleId)
                || !string.IsNullOrWhiteSpace(_viewModel.Game.Tag);
            bool gameInfoSaved = !hasGameIdentifiers
                                 || App.Services.GetRequiredService<XemuLibraryPageViewModel>().SaveGameInfo();

            _viewModel.CatalogSaveButtonText = gameInfoSaved ? "Saved" : "Retry Save";
            if (!gameInfoSaved)
            {
                _viewModel.CatalogSearchMessage =
                    "Catalog match saved, but the updated Game Details could not be saved to the library.";
            }
            else if (!hasGameIdentifiers)
            {
                _viewModel.CatalogSearchMessage =
                    "Catalog match saved, but it contains no Title ID or XDB tag to add to Game Details.";
            }
            else
            {
                _viewModel.CatalogSearchMessage =
                    "Catalog match saved. Game Details updated and saved.";
            }
        }
        catch (Exception ex) when (ex is IOException
                                       or UnauthorizedAccessException
                                       or System.Text.Json.JsonException
                                       or InvalidDataException
                                       or InvalidOperationException
                                       or ArgumentException)
        {
            Logger.Error<XemuGameInfoPage>(
                $"Could not save the selected catalog record for '{_viewModel.Game.Name}'.");
            Logger.LogExceptionDetails<XemuGameInfoPage>(ex);
            _viewModel.CatalogSearchMessage = $"Could not save this catalog record: {ex.Message}";
            _viewModel.CatalogSaveButtonText = "Retry Save";
        }
        finally
        {
            _viewModel.IsSavingCatalogInfo = false;
        }
    }

    private async void OnGameIdLookupClick(object? sender, RoutedEventArgs e)
    {
        if (_viewModel == null)
        {
            return;
        }

        string input = GameIdTextBox.Text?.Trim() ?? string.Empty;
        if (input.Length == 0)
        {
            PageStatusText.Text = "Enter a Title ID, XDB tag, or game name.";
            return;
        }

        GameIdLookupButton.IsEnabled = false;
        try
        {
            PageStatusText.Text = "Looking up game information...";
            await _viewModel.Metadata.LoadAsync();
            (string? name, string? rating, string? titleId)? result = _viewModel.Metadata.Lookup(input);
            if (result == null)
            {
                PageStatusText.Text = "No match found. Try a Title ID, XDB tag, or game name.";
                return;
            }

            (string? name, string? rating, string? titleId) = result.Value;
            string? tag = titleId == null ? null : _viewModel.Metadata.GetTagFromTitleId(titleId);
            string details = $"Use this match for {_viewModel.Game.Name}?{Environment.NewLine}{Environment.NewLine}"
                             + $"Name: {name ?? "Unknown"}{Environment.NewLine}"
                             + $"Title ID: {titleId ?? "Unknown"}{Environment.NewLine}"
                             + $"XDB tag: {tag ?? "Unknown"}{Environment.NewLine}"
                             + $"Compatibility: {rating ?? "Unknown"}";
            bool keepMatch = await App.Services.GetRequiredService<IMessageBoxService>()
                .ShowConfirmationAsync(
                    "Confirm Game Information",
                    details,
                    owner: TopLevel.GetTopLevel(this));
            if (!keepMatch)
            {
                PageStatusText.Text = "Match not kept; game information was not changed.";
                return;
            }

            if (titleId != null)
            {
                _viewModel.Game.TitleId = titleId;
            }

            if (tag != null)
            {
                _viewModel.Game.Tag = tag;
            }

            if (rating != null)
            {
                _viewModel.Game.CompatibilityStatus = rating;
            }

            GameIdTextBox.Text = _viewModel.Game.Tag ?? _viewModel.Game.TitleId ?? input;
            _viewModel.RefreshGameInfo();
            App.Services.GetRequiredService<XemuLibraryPageViewModel>().SaveGameInfo();
            PageStatusText.Text = $"Kept {name ?? _viewModel.Game.Name} [{titleId ?? "no Game ID"}].";

            if (titleId != null)
            {
                try
                {
                    await _viewModel.Metadata.DownloadBoxArtAsync(titleId);
                    string? artworkPath = _viewModel.Metadata.GetBoxArtPath(titleId);
                    if (artworkPath != null)
                    {
                        _viewModel.Game.BoxArtPath = artworkPath;
                    }
                    else
                    {
                        PageStatusText.Text = $"Saved the match, but no front cover was found for '{titleId}'.";
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error<XemuGameInfoPage>($"Could not refresh the front cover for '{_viewModel.Game.Name}'.");
                    Logger.LogExceptionDetails<XemuGameInfoPage>(ex);
                    PageStatusText.Text = $"Saved the match, but could not refresh the front cover: {ex.Message}";
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Error<XemuGameInfoPage>($"Could not look up game information for '{input}'.");
            Logger.LogExceptionDetails<XemuGameInfoPage>(ex);
            PageStatusText.Text = $"Could not look up game information: {ex.Message}";
        }
        finally
        {
            GameIdLookupButton.IsEnabled = true;
        }
    }

    private async Task NavigateToLibraryAsync()
    {
        try
        {
            await App.Services.GetRequiredService<NavigationService>().NavigateToTag("XemuLibrary");
        }
        catch (Exception ex)
        {
            Logger.Error<XemuGameInfoPage>("Could not return to the Xemu library.");
            Logger.LogExceptionDetails<XemuGameInfoPage>(ex);
        }
    }
}