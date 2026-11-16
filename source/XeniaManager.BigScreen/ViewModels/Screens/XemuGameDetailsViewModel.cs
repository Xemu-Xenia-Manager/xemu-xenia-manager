using System;
using CommunityToolkit.Mvvm.ComponentModel;
using XeniaManager.BigScreen.Models.Settings;
using XeniaManager.BigScreen.Services;
using XeniaManager.BigScreen.ViewModels.Items;
using XeniaManager.Xemu;

namespace XeniaManager.BigScreen.ViewModels.Screens;

/// <summary>
/// Xemu game details overlay (Y on a card). Two tabs: Game Info + Per-Game Settings.
/// </summary>
public partial class XemuGameDetailsViewModel : ScreenViewModel
{
    private readonly XemuLibraryService _libraryService;
    private readonly IEmulatorBackend _backend;

    [ObservableProperty] private XemuCardViewModel? _selectedCard;

    [ObservableProperty] private bool _isGameInfoTab = true;

    [ObservableProperty] private bool _isPerGameTab;

    public XemuGameDetailsViewModel(
        SettingsViewModel settings,
        IModalService modalService,
        XemuLibraryService libraryService,
        IEmulatorBackend backend)
        : base(settings, modalService)
    {
        _libraryService = libraryService;
        _backend = backend;
    }

    /// <summary>
    /// Sets the selected card and resets to the Game Info tab.
    /// </summary>
    public void SetCard(XemuCardViewModel card)
    {
        SelectedCard = card;
        IsGameInfoTab = true;
        IsPerGameTab = false;
    }

    partial void OnIsGameInfoTabChanged(bool value) => IsPerGameTab = !value;

    partial void OnIsPerGameTabChanged(bool value) => IsGameInfoTab = !value;
}