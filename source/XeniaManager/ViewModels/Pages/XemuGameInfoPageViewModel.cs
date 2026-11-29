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
    private readonly XboxDescriptionMatchStore _descriptionMatchStore;

    [ObservableProperty] private Bitmap? _backCoverArt;
    [ObservableProperty] private bool _isLoadingMoreInfo;
    [ObservableProperty] private bool _isMoreInfoExpanded;
    [ObservableProperty] private string _moreInfoMessage = string.Empty;

    public GameEntry Game { get; }
    public ObservableCollection<XemuGameInfoRow> MoreInfoRows { get; } = new ObservableCollection<XemuGameInfoRow>();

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

    public XemuGameInfoPageViewModel(GameEntry game)
    {
        Game = game;
        _metadata = game.Metadata ?? new XemuMetadata();
        if (string.IsNullOrWhiteSpace(_metadata.CoversDir))
        {
            _metadata.Initialize();
        }

        _descriptionMatchStore = new XboxDescriptionMatchStore(
            Path.Combine(AppPaths.ConfigDirectory, "xbox-description-matches.json"));
    }

    partial void OnMoreInfoMessageChanged(string value)
        => OnPropertyChanged(nameof(HasMoreInfoMessage));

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
            XboxDescriptionCatalog catalog = await XboxDescriptionDatabase.LoadAsync();
            XboxDescription? description = await FindDescriptionAsync(catalog);
            if (description != null)
            {
                AddDescriptionRows(description);
            }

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
        MoreInfoRows.Clear();
        MoreInfoMessage = string.Empty;
        IsMoreInfoExpanded = false;
        OnPropertyChanged(nameof(HasMoreInfoRows));
        OnPropertyChanged(nameof(MoreInfoActionText));
        BackCoverArt = null;
        _ = LoadBackCoverAsync();
    }

    private async Task<XboxDescription?> FindDescriptionAsync(XboxDescriptionCatalog catalog)
    {
        int? savedId = await _descriptionMatchStore.FindAsync(TitleId, Game.Name);
        if (savedId.HasValue)
        {
            XboxDescription? saved = catalog.FindById(savedId.Value);
            if (saved != null)
            {
                return saved;
            }
        }

        IReadOnlyList<XboxDescription> titleMatches = catalog.FindByTitleId(TitleId);
        if (titleMatches.Count == 1)
        {
            return titleMatches[0];
        }

        IReadOnlyList<XboxDescription> nameMatches = catalog.FindExactNameMatches(Game.Name);
        return nameMatches.Count == 1 ? nameMatches[0] : null;
    }

    private void AddDescriptionRows(XboxDescription description)
    {
        AddRow("IGDB ID", description.Id.ToString(CultureInfo.InvariantCulture));
        AddRow("Title", description.Name);
        AddRow("Summary", description.Summary);
        AddRow("Game Modes", FormatReferences(description.GameModes));
        AddRow("Genres", FormatReferences(description.Genres));
        AddRow("Themes", FormatReferences(description.Themes));
        AddRow("Player Perspectives", FormatReferences(description.PlayerPerspectives));
        AddRow("Franchises", FormatReferences(description.Franchises));
        AddRow("Collections", FormatReferences(description.Collections));
        AddRow("IGDB Rating", description.Rating?.ToString("0.##", CultureInfo.InvariantCulture));
        AddRow("Aggregated Rating", description.AggregatedRating?.ToString("0.##", CultureInfo.InvariantCulture));
        AddRow("IGDB URL", description.Url);

        if (description.ReleaseDates is { Count: > 0 })
        {
            List<string> releaseDates = new List<string>();
            foreach (XboxDescriptionReleaseDate release in description.ReleaseDates)
            {
                List<string> parts = new List<string>();
                if (release.Date is long epoch && epoch >= -62135596800 && epoch <= 253402300799)
                {
                    parts.Add(DateTimeOffset.FromUnixTimeSeconds(epoch)
                        .ToString("d MMM yyyy", CultureInfo.InvariantCulture));
                }
                else if (release.Year.HasValue)
                {
                    parts.Add(release.Year.Value.ToString(CultureInfo.InvariantCulture));
                }

                if (!string.IsNullOrWhiteSpace(release.ReleaseRegion?.Region))
                {
                    parts.Add(release.ReleaseRegion.Region);
                }

                if (parts.Count > 0)
                {
                    releaseDates.Add(string.Join(" · ", parts));
                }
            }

            AddRow("Release Dates", string.Join(Environment.NewLine, releaseDates));
        }

        if (description.InvolvedCompanies is { Count: > 0 })
        {
            List<string> companies = new List<string>();
            foreach (XboxDescriptionInvolvedCompany company in description.InvolvedCompanies)
            {
                string role = company.Developer == true && company.Publisher == true
                    ? "Developer / Publisher"
                    : company.Developer == true
                        ? "Developer"
                        : company.Publisher == true
                            ? "Publisher"
                            : "Company";
                string name = company.Company?.Name ?? company.Company?.Id?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(name))
                {
                    companies.Add($"{role}: {name}");
                }
            }

            AddRow("Companies", string.Join(Environment.NewLine, companies));
        }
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

    private static string FormatReferences(IEnumerable<XboxDescriptionReference>? references)
    {
        return references == null
            ? string.Empty
            : string.Join(", ", references.Select(reference =>
                string.IsNullOrWhiteSpace(reference.Name)
                    ? reference.Id?.ToString(CultureInfo.InvariantCulture)
                    : reference.Name));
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