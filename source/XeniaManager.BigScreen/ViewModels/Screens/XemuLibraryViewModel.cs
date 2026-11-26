using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using XeniaManager.BigScreen.Models;
using XeniaManager.BigScreen.Models.Settings;
using XeniaManager.BigScreen.Services;
using XeniaManager.BigScreen.Utilities;
using XeniaManager.BigScreen.ViewModels.Items;
using XeniaManager.Core.Utilities;
using XeniaManager.Xemu;

namespace XeniaManager.BigScreen.ViewModels.Screens;

/// <summary>
/// Xemu (Original Xbox) library screen for BigScreen.
/// </summary>
public partial class XemuLibraryViewModel : ScreenViewModel
{
    private readonly SettingsViewModel _settings;
    private readonly XemuLibraryService _libraryService;

    public ObservableCollection<XemuCardViewModel> Games { get; } = [];

    public ObservableCollection<XemuCompatibilityCountViewModel> CompatibilitySummary { get; } = [];

    public XemuGameDetailsViewModel GameDetails { get; }

    [ObservableProperty] private int _totalGameCount;

    [ObservableProperty] private LibrarySort _sort = LibrarySort.Alphabetical;

    [ObservableProperty] private bool _isListDetailsFocused;

    public string SortText
    {
        get
        {
            return Sort switch
            {
                LibrarySort.TimePlayed => LocalizationHelper.GetText("Library.Sort.TimePlayed"),
                LibrarySort.LastPlayed => LocalizationHelper.GetText("Library.Sort.LastPlayed"),
                _ => LocalizationHelper.GetText("Library.Sort.Alphabetical")
            };
        }
    }

    public string ActivateHintText
    {
        get
        {
            return IsListView && !IsListDetailsFocused ? "Select" : "Play";
        }
    }

    public string XHintText
    {
        get
        {
            return IsListView && IsListDetailsFocused
                ? GameDetails.IsMoreInfoExpanded ? "Less Info" : "More Info"
                : "Sort";
        }
    }

    [ObservableProperty] private bool _isListView;

    [ObservableProperty] private bool _isGridView;

    [ObservableProperty] private XemuCardViewModel? _selectedCard;

    [ObservableProperty] private int _gridColumns = 5;

    public bool IsCarouselView
    {
        get
        {
            return !IsListView && !IsGridView;
        }
    }

    public bool ShowEmptyStub
    {
        get
        {
            return Games.Count == 0;
        }
    }

    public XemuLibraryViewModel(
        SettingsViewModel settings,
        IModalService modalService,
        XemuLibraryService libraryService,
        XemuGameDetailsViewModel gameDetails)
        : base(settings, modalService)
    {
        _settings = settings;
        _libraryService = libraryService;
        GameDetails = gameDetails;
        Games.CollectionChanged += OnGamesCollectionChanged;
        GameDetails.PropertyChanged += OnGameDetailsPropertyChanged;
    }

    /// <summary>
    /// Populates the Games collection from the service. Call after boot/refresh.
    /// </summary>
    public void Populate()
    {
        string? selectedId = Games.FirstOrDefault(g => g.IsSelected)?.Game.FilePath;
        IsListDetailsFocused = false;

        foreach (XemuCardViewModel card in Games)
        {
            card.PropertyChanged -= OnCardPropertyChanged;
        }

        SelectedCard = null;
        Games.Clear();
        foreach (GameEntry game in _libraryService.Games)
        {
            Games.Add(new XemuCardViewModel(game));
        }

        XemuCardViewModel? target = Games.FirstOrDefault(g => g.Game.FilePath == selectedId)
                                    ?? Games.FirstOrDefault();
        if (target != null)
        {
            target.IsSelected = true;
        }

        foreach (XemuCardViewModel card in Games)
        {
            card.EnsureBackgroundLoaded();
        }

        UpdateCompatibilitySummary();
        OnPropertyChanged(nameof(ShowEmptyStub));
    }

    public void ApplySort()
    {
        if (Games.Count == 0)
        {
            return;
        }

        List<XemuCardViewModel> sorted = Sort switch
        {
            LibrarySort.TimePlayed => Games.OrderByDescending(g => g.Game.TimePlayed).ToList(),
            LibrarySort.LastPlayed => Games.OrderByDescending(g => g.Game.LastPlayed ?? DateTime.MinValue).ToList(),
            _ => Games.OrderBy(g => g.Game.Name, StringComparer.OrdinalIgnoreCase).ToList()
        };

        SelectionHelper.ResortPreservingSelection(Games, sorted);
    }

    public void CycleSort() => Sort = EnumCycleHelper.Next(Sort, 1);

    /// <summary>
    /// Cycles view mode: Carousel → Grid → List → Carousel.
    /// </summary>
    public void ToggleView()
    {
        IsListDetailsFocused = false;

        if (IsGridView)
        {
            IsGridView = false;
            IsListView = true;
        }
        else if (IsListView)
        {
            IsListView = false;
        }
        else
        {
            IsGridView = true;
        }
    }

    partial void OnSortChanged(LibrarySort value)
    {
        ApplySort();
        OnPropertyChanged(nameof(SortText));
    }

    partial void OnIsListViewChanged(bool value)
    {
        OnPropertyChanged(nameof(IsCarouselView));
        NotifyListHints();
    }

    partial void OnIsGridViewChanged(bool value) => OnPropertyChanged(nameof(IsCarouselView));

    partial void OnIsListDetailsFocusedChanged(bool value) => NotifyListHints();

    partial void OnSelectedCardChanged(XemuCardViewModel? value) => value?.EnsureBackCoverLoaded();

    public void FocusListDetails()
    {
        if (SelectedCard == null)
        {
            return;
        }

        GameDetails.SetCard(SelectedCard);
        IsListDetailsFocused = true;
    }

    public bool ReturnToListSelection()
    {
        if (!IsListDetailsFocused)
        {
            return false;
        }

        IsListDetailsFocused = false;
        return true;
    }

    public event Action<int>? ListDetailsScrollRequested;

    public void ScrollListDetails(int delta) => ListDetailsScrollRequested?.Invoke(delta);

    private void OnGamesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
        {
            foreach (XemuCardViewModel card in e.NewItems.Cast<XemuCardViewModel>())
            {
                card.PropertyChanged += OnCardPropertyChanged;
                if (card.IsSelected)
                {
                    SelectedCard = card;
                }
            }
        }

        if (e.OldItems != null)
        {
            foreach (XemuCardViewModel card in e.OldItems.Cast<XemuCardViewModel>())
            {
                card.PropertyChanged -= OnCardPropertyChanged;
                if (ReferenceEquals(SelectedCard, card))
                {
                    SelectedCard = null;
                }
            }
        }

        OnPropertyChanged(nameof(ShowEmptyStub));
    }

    private void OnCardPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(XemuCardViewModel.IsSelected) &&
            sender is XemuCardViewModel { IsSelected: true } card)
        {
            SelectedCard = card;
        }
    }

    private void OnGameDetailsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(XemuGameDetailsViewModel.IsMoreInfoExpanded))
        {
            OnPropertyChanged(nameof(XHintText));
        }
    }

    private void NotifyListHints()
    {
        OnPropertyChanged(nameof(ActivateHintText));
        OnPropertyChanged(nameof(XHintText));
    }

    private void UpdateCompatibilitySummary()
    {
        CompatibilitySummary.Clear();
        TotalGameCount = Games.Count;

        Dictionary<string, int> counts = Games
            .GroupBy(
                card => card.Game.CompatibilityStatus?.Trim() ?? string.Empty,
                StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);

        string[] knownStatuses = ["Broken", "Intro", "Starts", "Playable", "Perfect"];
        foreach (string status in knownStatuses)
        {
            if (counts.TryGetValue(status, out int count) && count > 0)
            {
                CompatibilitySummary.Add(new XemuCompatibilityCountViewModel(status, count));
            }
        }

        HashSet<string> knownStatusSet = new HashSet<string>(knownStatuses, StringComparer.OrdinalIgnoreCase);
        int unknownCount = Games.Count(card =>
            !knownStatusSet.Contains(card.Game.CompatibilityStatus?.Trim() ?? string.Empty));
        if (unknownCount > 0)
        {
            CompatibilitySummary.Add(new XemuCompatibilityCountViewModel("Unknown", unknownCount));
        }
    }
}