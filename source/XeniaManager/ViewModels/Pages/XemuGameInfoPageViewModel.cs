using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using XeniaManager.Core.Constants;
using XeniaManager.Database;
using XeniaManager.Database.Models.Xbox;
using XeniaManager.Logging;
using XeniaManager.Xemu;

namespace XeniaManager.ViewModels.Pages;

public partial class XemuGameInfoPageViewModel : ObservableObject
{
    private static readonly HttpClient HttpClient = new HttpClient
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    private readonly XemuMetadata _metadata;

    [ObservableProperty] private Bitmap? _backCoverArt;
    [ObservableProperty] private bool _isLoadingMoreInfo;
    [ObservableProperty] private bool _isMoreInfoExpanded;
    [ObservableProperty] private string _moreInfoMessage = string.Empty;
    [ObservableProperty] private string _catalogSummary = string.Empty;
    [ObservableProperty] private string _catalogMetadata = string.Empty;
    [ObservableProperty] private bool _hasCatalogDetails;
    [ObservableProperty] private string _catalogErrorMessage = string.Empty;
    [ObservableProperty] private string _catalogSearchMessage = "Search the bundled local catalog for a game description.";
    [ObservableProperty] private bool _hasCatalogSearchResults;
    [ObservableProperty] private XboxGameCatalogEntry? _selectedCatalogSearchEntry;
    [ObservableProperty] private bool _isSavingCatalogInfo;
    [ObservableProperty] private string _catalogSaveButtonText = "Keep This Info";

    public GameEntry Game { get; }

    public XemuMetadata Metadata
    {
        get
        {
            return _metadata;
        }
    }

    public ObservableCollection<XemuGameInfoRow> MoreInfoRows { get; } = new ObservableCollection<XemuGameInfoRow>();

    public ObservableCollection<XboxGameCatalogEntry> CatalogSearchResults { get; }
        = new ObservableCollection<XboxGameCatalogEntry>();

    public string GameName
    {
        get
        {
            return Game.Name;
        }
    }

    public string FilePath
    {
        get
        {
            return Game.FilePath;
        }
    }

    public string BoxArtPath
    {
        get
        {
            return Game.BoxArtPath ?? _metadata.GetBoxArtPath(TitleId ?? Game.Name) ?? string.Empty;
        }
    }

    public string CompatibilityStatus
    {
        get
        {
            return Game.CompatibilityStatus ?? "Unknown";
        }
    }

    public string TitleId
    {
        get
        {
            return Game.TitleId ?? _metadata.GetCompatibility(Game.Name).titleId ?? string.Empty;
        }
    }

    public string Tag
    {
        get
        {
            return Game.Tag ?? (string.IsNullOrEmpty(TitleId) ? null : _metadata.GetTagFromTitleId(TitleId)) ?? string.Empty;
        }
    }

    public string InfoLine
    {
        get
        {
            return string.Join("  |  ", new[]
            {
                string.IsNullOrWhiteSpace(TitleId) ? null : $"Title ID: {TitleId}", string.IsNullOrWhiteSpace(Tag) ? null : $"Tag: {Tag}",
                string.IsNullOrWhiteSpace(Game.CompatibilityStatus) ? null : $"Compatibility: {Game.CompatibilityStatus}"
            }.Where(value => !string.IsNullOrWhiteSpace(value)));
        }
    }

    public string Playtime
    {
        get
        {
            return Game.PlaytimeDisplay.Length > 0
                ? $"Playtime: {Game.PlaytimeDisplay}"
                : "Playtime: None recorded";
        }
    }

    public string LastPlayed
    {
        get
        {
            return $"Last played: {Game.LastPlayed?.ToString("g", CultureInfo.CurrentCulture) ?? "Never"}";
        }
    }

    public bool HasMoreInfoRows
    {
        get
        {
            return MoreInfoRows.Count > 0;
        }
    }

    public string MoreInfoActionText
    {
        get
        {
            if (IsLoadingMoreInfo)
            {
                return "Searching...";
            }

            if (!HasMoreInfoRows)
            {
                return "Find Info";
            }

            return IsMoreInfoExpanded ? "Less Info" : "More Info";
        }
    }

    public bool HasMoreInfoMessage
    {
        get
        {
            return !string.IsNullOrWhiteSpace(MoreInfoMessage);
        }
    }

    public bool HasCatalogErrorMessage
    {
        get
        {
            return !string.IsNullOrWhiteSpace(CatalogErrorMessage);
        }
    }

    public bool HasSelectedCatalogSearchEntry
    {
        get
        {
            return SelectedCatalogSearchEntry != null;
        }
    }

    public XemuGameInfoPageViewModel(GameEntry game)
    {
        Game = game;
        _metadata = game.Metadata ?? new XemuMetadata();
        if (string.IsNullOrWhiteSpace(_metadata.CoversDir))
        {
            _metadata.Initialize();
        }

        UpdateCatalogDetails();
    }

    partial void OnMoreInfoMessageChanged(string value)
        => OnPropertyChanged(nameof(HasMoreInfoMessage));

    partial void OnCatalogErrorMessageChanged(string value)
        => OnPropertyChanged(nameof(HasCatalogErrorMessage));

    partial void OnSelectedCatalogSearchEntryChanged(XboxGameCatalogEntry? value)
    {
        OnPropertyChanged(nameof(HasSelectedCatalogSearchEntry));
        CatalogSaveButtonText = "Keep This Info";
        DisplayCatalogDetails(value);
    }

    partial void OnIsLoadingMoreInfoChanged(bool value)
        => OnPropertyChanged(nameof(MoreInfoActionText));

    partial void OnIsMoreInfoExpandedChanged(bool value)
        => OnPropertyChanged(nameof(MoreInfoActionText));

    public async Task LoadAsync() => await LoadBackCoverAsync();

    [RelayCommand]
    private async Task LoadMoreInfoAsync()
    {
        if (IsLoadingMoreInfo)
        {
            return;
        }

        if (HasMoreInfoRows)
        {
            IsMoreInfoExpanded = !IsMoreInfoExpanded;
            return;
        }

        IsLoadingMoreInfo = true;
        MoreInfoMessage = string.Empty;
        try
        {
            if (!string.IsNullOrWhiteSpace(TitleId))
            {
                GameDetailedInfo? details = await XboxDatabase.GetFullGameInfo(
                    TitleId,
                    cacheDirectory: AppPaths.X360DataBaseCacheDirectory);
                if (details != null)
                {
                    AddDatabaseRows(details);
                }
            }

            if (!HasMoreInfoRows)
            {
                MoreInfoMessage = "No detailed information was found for this game.";
            }
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuGameInfoPageViewModel>($"Could not load additional information for '{Game.Name}'.");
            Logger.LogExceptionDetails<XemuGameInfoPageViewModel>(ex);
            MoreInfoMessage = "Could not load additional game information.";
        }
        finally
        {
            IsMoreInfoExpanded = HasMoreInfoRows;
            IsLoadingMoreInfo = false;
        }
    }

    public void SearchCatalog(string query)
    {
        CatalogSearchResults.Clear();
        HasCatalogSearchResults = false;
        SelectedCatalogSearchEntry = null;
        CatalogErrorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(query))
        {
            CatalogSearchMessage = "Enter a game title or description to search.";
            return;
        }

        try
        {
            foreach (XboxGameCatalogEntry entry in _metadata.SearchCatalog(query))
            {
                CatalogSearchResults.Add(entry);
            }

            HasCatalogSearchResults = CatalogSearchResults.Count > 0;
            CatalogSearchMessage = CatalogSearchResults.Count switch
            {
                0 => "No local catalog matches. Try a shorter title or another keyword.",
                50 => "Showing the first 50 matches. Refine your search to narrow the results.",
                _ => $"Found {CatalogSearchResults.Count} match(es). Select one to view its description."
            };
            SelectedCatalogSearchEntry = CatalogSearchResults.FirstOrDefault();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            CatalogErrorMessage = "Could not search the local game catalog.";
            CatalogSearchMessage = CatalogErrorMessage;
            Logger.Error<XemuGameInfoPageViewModel>("Could not search the local game metadata catalog.");
            Logger.LogExceptionDetails<XemuGameInfoPageViewModel>(ex);
        }
    }

    public void RefreshGameInfo()
    {
        OnPropertyChanged(nameof(GameName));
        OnPropertyChanged(nameof(FilePath));
        OnPropertyChanged(nameof(BoxArtPath));
        OnPropertyChanged(nameof(CompatibilityStatus));
        OnPropertyChanged(nameof(TitleId));
        OnPropertyChanged(nameof(Tag));
        OnPropertyChanged(nameof(Playtime));
        OnPropertyChanged(nameof(LastPlayed));
        UpdateCatalogDetails();
        MoreInfoRows.Clear();
        MoreInfoMessage = string.Empty;
        IsMoreInfoExpanded = false;
        OnPropertyChanged(nameof(HasMoreInfoRows));
        OnPropertyChanged(nameof(MoreInfoActionText));
        BackCoverArt = null;
        _ = LoadBackCoverAsync();
    }

    private void UpdateCatalogDetails()
    {
        try
        {
            XboxGameCatalogEntry? entry = SelectedCatalogSearchEntry
                                          ?? _metadata.FindCatalogEntry(TitleId, Tag, Game.Name);
            DisplayCatalogDetails(entry);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            CatalogErrorMessage = "Could not load local game metadata.";
            Logger.Error<XemuGameInfoPageViewModel>("Could not load the local game metadata catalog.");
            Logger.LogExceptionDetails<XemuGameInfoPageViewModel>(ex);
        }
    }

    private void DisplayCatalogDetails(XboxGameCatalogEntry? entry)
    {
        CatalogErrorMessage = string.Empty;
        CatalogSummary = entry?.Summary ?? string.Empty;
        CatalogMetadata = string.Join(Environment.NewLine, new string?[]
        {
            FormatCatalogField("Game modes", entry?.GameModes), FormatCatalogField("Title ID", entry?.TitleId), FormatCatalogField("XDB Tag", entry?.Tag),
            FormatCatalogField("Genres", entry?.Genres), FormatCatalogField("Themes", entry?.Themes),
            FormatCatalogField("Player perspectives", entry?.PlayerPerspectives), FormatCatalogField("Multiplayer", entry?.MultiplayerModes),
            FormatCatalogField("Companies", entry?.InvolvedCompanies), FormatCatalogField("Franchises", entry?.Franchises),
            FormatCatalogField("Age ratings", entry?.AgeRatings), FormatCatalogField("Collections", entry?.Collections),
            FormatCatalogField("Catalog slug", entry?.Slug)
        }.Where(field => !string.IsNullOrWhiteSpace(field)));
        HasCatalogDetails = !string.IsNullOrWhiteSpace(CatalogSummary)
                            || !string.IsNullOrWhiteSpace(CatalogMetadata);
    }

    private void AddDatabaseRows(GameDetailedInfo details)
    {
        AddRow("Database ID", details.Id);
        AddRow("Full Title", details.Title?.Full);
        AddRow("Genres", details.Genres is { Count: > 0 } ? string.Join(", ", details.Genres) : null);
        AddRow("Developer", details.Developer);
        AddRow("Publisher", details.Publisher);
        AddRow("Release Date", details.ReleaseDate);
        AddRow("User Rating", details.UserRating);
        AddRow("Short Description", details.Description?.Short);
        AddRow("Full Description", details.Description?.Full);
    }

    private void AddRow(string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)
            && !MoreInfoRows.Any(row => string.Equals(row.Label, label, StringComparison.OrdinalIgnoreCase)))
        {
            MoreInfoRows.Add(new XemuGameInfoRow(label, value.Trim()));
            OnPropertyChanged(nameof(HasMoreInfoRows));
            OnPropertyChanged(nameof(MoreInfoActionText));
        }
    }

    private static string? FormatCatalogValue(string? value)
        => string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim().Trim('"').Replace("\"\"", ", ", StringComparison.Ordinal);

    private static string? FormatCatalogField(string label, string? value)
    {
        string? formatted = FormatCatalogValue(value);
        return formatted == null ? null : $"{label}: {formatted}";
    }

    private async Task LoadBackCoverAsync()
    {
        string? tag = Tag;
        if (string.IsNullOrWhiteSpace(tag))
        {
            return;
        }

        string localPath = Path.Combine(_metadata.CoversDir, $"{tag.Replace('/', '_')}_back.jpg");
        try
        {
            if (File.Exists(localPath))
            {
                BackCoverArt = await Task.Run(() => new Bitmap(localPath));
                return;
            }

            string url = $"https://raw.githubusercontent.com/xemu-project/xdb/master/titles/{tag}/cover_back.jpg";
            byte[] imageBytes = await HttpClient.GetByteArrayAsync(url);
            Directory.CreateDirectory(_metadata.CoversDir);
            await File.WriteAllBytesAsync(localPath, imageBytes);
            using MemoryStream stream = new MemoryStream(imageBytes);
            BackCoverArt = new Bitmap(stream);
        }
        catch (Exception ex)
        {
            Logger.Warning<XemuGameInfoPageViewModel>($"Could not load the back cover for '{Game.Name}'.");
            Logger.LogExceptionDetails<XemuGameInfoPageViewModel>(ex);
        }
    }
}

public sealed record XemuGameInfoRow(string Label, string Value);