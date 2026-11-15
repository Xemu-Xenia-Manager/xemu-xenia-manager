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

    [ObservableProperty] private LibrarySort _sort = LibrarySort.Alphabetical;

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

    [ObservableProperty] private bool _isListView;

    [ObservableProperty] private XemuCardViewModel? _selectedCard;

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
        XemuLibraryService libraryService)
        : base(settings, modalService)
    {
        _settings = settings;
        _libraryService = libraryService;
        Games.CollectionChanged += OnGamesCollectionChanged;
        _settings.LibraryViewModeChanged += () => IsListView = _settings.LibraryViewMode == LibraryViewMode.List;
        IsListView = _settings.LibraryViewMode == LibraryViewMode.List;
    }

    /// <summary>
    /// Populates the Games collection from the service. Call after boot/refresh.
    /// </summary>
    public void Populate()
    {
        string? selectedId = Games.FirstOrDefault(g => g.IsSelected)?.Game.FilePath;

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

        // Pre-load art for the first batch (covers visible carousel area)
        foreach (XemuCardViewModel card in Games)
        {
            card.EnsureBackgroundLoaded();
        }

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

    public void ToggleView() =>
        _settings.LibraryViewMode = _settings.LibraryViewMode == LibraryViewMode.List
            ? LibraryViewMode.Carousel
            : LibraryViewMode.List;

    partial void OnSortChanged(LibrarySort value)
    {
        ApplySort();
        OnPropertyChanged(nameof(SortText));
    }

    partial void OnSelectedCardChanged(XemuCardViewModel? value) { }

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
}