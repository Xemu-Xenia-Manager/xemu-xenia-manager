using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using XeniaManager.BigScreen.Constants;
using XeniaManager.BigScreen.Utilities;
using XeniaManager.Xemu;

namespace XeniaManager.BigScreen.ViewModels.Items;

/// <summary>
/// ViewModel for a single Xemu (Original Xbox) game tile on the BigScreen library.
/// </summary>
public partial class XemuCardViewModel : ObservableObject, ISelectable
{
    private readonly GameEntry _game;

    public GameEntry Game
    {
        get
        {
            return _game;
        }
    }

    [ObservableProperty] private string _title = "";

    [ObservableProperty] private bool _isSelected;

    [ObservableProperty] private Bitmap? _backgroundArt;

    [ObservableProperty] private Bitmap? _boxArt;

    [ObservableProperty] private Bitmap? _backCoverArt;

    private bool _backgroundLoadInFlight;
    private bool _backCoverLoadInFlight;

    public bool HasBoxArt
    {
        get
        {
            return BoxArt != null;
        }
    }

    public bool HasBackCover
    {
        get
        {
            return BackCoverArt != null;
        }
    }

    public string PlaytimeText
    {
        get
        {
            return _game.PlaytimeDisplay;
        }
    }

    public string? CompatStatus
    {
        get
        {
            return _game.CompatibilityStatus;
        }
    }

    public string? TitleId
    {
        get
        {
            return _game.TitleId;
        }
    }

    public string? Tag
    {
        get
        {
            return _game.Tag;
        }
    }

    public double CardWidth
    {
        get
        {
            return IsSelected
                ? LayoutConstants.XemuCardSelectedWidth
                : LayoutConstants.XemuCardWidth;
        }
    }

    public double CardHeight
    {
        get
        {
            return IsSelected
                ? LayoutConstants.XemuCardSelectedHeight
                : LayoutConstants.XemuCardHeight;
        }
    }

    public IBrush CompatBrush
    {
        get
        {
            return CompatibilityBrushFor(CompatStatus);
        }
    }

    public static IBrush CompatibilityBrushFor(string? status)
    {
        return status?.Trim().ToLowerInvariant() switch
        {
            "perfect" => new SolidColorBrush(Color.Parse("#2196F3")),
            "playable" => new SolidColorBrush(Color.Parse("#4CAF50")),
            "starts" => new SolidColorBrush(Color.Parse("#FFC107")),
            "intro" => new SolidColorBrush(Color.Parse("#FF9800")),
            "broken" => new SolidColorBrush(Color.Parse("#F44336")),
            _ => new SolidColorBrush(Color.Parse("#9E9E9E"))
        };
    }

    public IBrush SelectedBorderBrush
    {
        get
        {
            return IsSelected
                ? CompatBrush
                : new SolidColorBrush(Colors.Transparent);
        }
    }

    public Thickness SelectedBorderThickness
    {
        get
        {
            return IsSelected
                ? new Thickness(4)
                : new Thickness(3);
        }
    }

    public IBrush ListBackground
    {
        get
        {
            return IsSelected
                ? new SolidColorBrush(Color.Parse("#22FFFFFF"))
                : Brushes.Transparent;
        }
    }

    public IBrush ListBorderBrush
    {
        get
        {
            return IsSelected
                ? CompatBrush
                : new SolidColorBrush(Color.Parse("#22FFFFFF"));
        }
    }

    public Thickness ListBorderThickness
    {
        get
        {
            return IsSelected
                ? new Thickness(2)
                : new Thickness(0, 0, 0, 1);
        }
    }

    public XemuCardViewModel(GameEntry game)
    {
        _game = game;
        Title = game.Name;
        _game.PropertyChanged += OnGamePropertyChanged;
    }

    private void OnGamePropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName == nameof(GameEntry.BoxArtPath))
        {
            RefreshArt();
        }
    }

    private static Bitmap? _placeholderArt;

    public static Bitmap? PlaceholderArt
    {
        get
        {
            if (_placeholderArt == null)
            {
                try
                {
                    string path = Path.Combine(AppContext.BaseDirectory, "Xbox-Logo-2001-2005-300x300.png");
                    if (File.Exists(path))
                    {
                        _placeholderArt = new Bitmap(path);
                    }
                }
                catch { }
            }

            return _placeholderArt;
        }
    }

    public void EnsureBackgroundLoaded()
    {
        if (BackgroundArt == null && !_backgroundLoadInFlight)
        {
            _backgroundLoadInFlight = true;
            TaskUtilities.RunSafely<XemuCardViewModel>(() => LoadBackgroundAsync(), "Loading Xemu card background art");
        }
    }

    public void RefreshArt()
    {
        BoxArt = null;
        BackgroundArt = null;
        BackCoverArt = null;
        _backgroundLoadInFlight = false;
        _backCoverLoadInFlight = false;
        EnsureBackgroundLoaded();
        EnsureBackCoverLoaded();
    }

    public void EnsureBackCoverLoaded()
    {
        if (BackCoverArt == null && !_backCoverLoadInFlight && !string.IsNullOrEmpty(_game.BackCoverUrl))
        {
            _backCoverLoadInFlight = true;
            TaskUtilities.RunSafely<XemuCardViewModel>(() => LoadBackCoverAsync(), "Loading Xemu back cover");
        }
    }

    private async Task LoadBackgroundAsync()
    {
        try
        {
            string? path = _game.BoxArtPath;
            Bitmap? art = null;
            if (!string.IsNullOrEmpty(path))
            {
                art = await Task.Run(() =>
                {
                    try { return new Bitmap(path!); }
                    catch { return null; }
                });
            }

            if (BackgroundArt == null)
            {
                await Dispatcher.UIThread.InvokeAsync(() => BackgroundArt = art);
            }

            if (BoxArt == null && art != null)
            {
                await Dispatcher.UIThread.InvokeAsync(() => BoxArt = art);
            }
        }
        finally
        {
            _backgroundLoadInFlight = false;
        }
    }

    private async Task LoadBackCoverAsync()
    {
        try
        {
            string url = _game.BackCoverUrl!;
            string? localPath = GetLocalBackCoverPath();

            Bitmap? art = null;

            if (localPath != null && File.Exists(localPath))
            {
                art = await Task.Run(() =>
                {
                    try { return new Bitmap(localPath!); }
                    catch { return null; }
                });
            }

            if (art == null)
            {
                art = await Task.Run(async () =>
                {
                    try
                    {
                        using HttpClient client = new HttpClient();
                        byte[] bytes = await client.GetByteArrayAsync(url);
                        if (localPath != null)
                        {
                            string? dir = Path.GetDirectoryName(localPath);
                            if (dir != null)
                            {
                                Directory.CreateDirectory(dir);
                            }

                            await File.WriteAllBytesAsync(localPath, bytes);
                        }

                        using MemoryStream ms = new MemoryStream(bytes);
                        return new Bitmap(ms);
                    }
                    catch { return null; }
                });
            }

            if (art != null)
            {
                await Dispatcher.UIThread.InvokeAsync(() => BackCoverArt = art);
            }
        }
        finally
        {
            _backCoverLoadInFlight = false;
        }
    }

    private string? GetLocalBackCoverPath()
    {
        if (string.IsNullOrEmpty(_game.TitleId))
        {
            return null;
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Xemu-Xenia-manager", "covers", $"{_game.TitleId}_back.jpg");
    }

    partial void OnIsSelectedChanged(bool value)
    {
        if (value)
        {
            EnsureBackgroundLoaded();
            EnsureBackCoverLoaded();
        }

        OnPropertyChanged(nameof(CardWidth));
        OnPropertyChanged(nameof(CardHeight));
        OnPropertyChanged(nameof(SelectedBorderBrush));
        OnPropertyChanged(nameof(SelectedBorderThickness));
        OnPropertyChanged(nameof(SelectedBorderBrush));
        OnPropertyChanged(nameof(SelectedBorderThickness));
        OnPropertyChanged(nameof(ListBackground));
        OnPropertyChanged(nameof(ListBorderBrush));
        OnPropertyChanged(nameof(ListBorderThickness));
    }

    partial void OnBoxArtChanged(Bitmap? value) => OnPropertyChanged(nameof(HasBoxArt));

    partial void OnBackCoverArtChanged(Bitmap? value) => OnPropertyChanged(nameof(HasBackCover));

    public string InfoLine
    {
        get
        {
            List<string> parts = new List<string>();
            if (!string.IsNullOrEmpty(TitleId))
            {
                parts.Add($"TitleID: {TitleId}");
            }

            if (!string.IsNullOrEmpty(Tag))
            {
                parts.Add($"Tag: {Tag}");
            }

            if (!string.IsNullOrEmpty(CompatStatus))
            {
                parts.Add($"Comp: {CompatStatus}");
            }

            if (!string.IsNullOrEmpty(PlaytimeText))
            {
                parts.Add($"Playtime: {PlaytimeText}");
            }

            return string.Join("  ·  ", parts);
        }
    }

    public void RefreshInfoLine() => OnPropertyChanged(nameof(InfoLine));
}