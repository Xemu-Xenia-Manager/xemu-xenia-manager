using System.Threading.Tasks;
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

    private bool _backgroundLoadInFlight;

    public bool HasBoxArt
    {
        get
        {
            return BoxArt != null;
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
                ? LayoutConstants.DashboardCardSelectedWidth
                : LayoutConstants.DashboardCardWidth;
        }
    }

    public double CardHeight
    {
        get
        {
            return IsSelected
                ? LayoutConstants.DashboardCardIconSelectedHeight
                : LayoutConstants.DashboardCardIconHeight;
        }
    }

    public XemuCardViewModel(GameEntry game)
    {
        _game = game;
        Title = game.Name;
    }

    public void EnsureBackgroundLoaded()
    {
        if (BackgroundArt == null && !_backgroundLoadInFlight)
        {
            _backgroundLoadInFlight = true;
            TaskUtilities.RunSafely<XemuCardViewModel>(() => LoadBackgroundAsync(), "Loading Xemu card background art");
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

    partial void OnIsSelectedChanged(bool value)
    {
        if (value)
        {
            EnsureBackgroundLoaded();
        }

        OnPropertyChanged(nameof(CardWidth));
        OnPropertyChanged(nameof(CardHeight));
    }
}