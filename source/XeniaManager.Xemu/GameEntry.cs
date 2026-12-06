using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace XeniaManager.Xemu;

public class GameEntry : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(string name)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string FilePath { get; set; } = "";
    public string Emulator { get; set; } = "xemu";
    public string? CompatibilityStatus { get; set; }
    public string? TitleId { get; set; }
    public string? Tag { get; set; }
    public DateTime? LastPlayed { get; set; }
    public TimeSpan TimePlayed { get; set; }
    public XemuMetadata? Metadata { get; set; }

    private bool _isSelected;

    public bool IsSelected
    {
        get
        {
            return _isSelected;
        }
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DisplayCoverPath)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasDisplayCover)));
            }
        }
    }

    public string? BackCoverUrl
    {
        get
        {
            return Tag != null
                ? $"https://raw.githubusercontent.com/xemu-project/xdb/master/titles/{Tag}/cover_back.jpg"
                : null;
        }
    }

    private string? _boxArtPath;
    private string? _backCoverPath;

    public string? BoxArtPath
    {
        get
        {
            return _boxArtPath;
        }
        set
        {
            _boxArtPath = value;
            OnPropertyChanged(nameof(BoxArtPath));
            OnPropertyChanged(nameof(HasBoxArt));
            OnPropertyChanged(nameof(DisplayCoverPath));
            OnPropertyChanged(nameof(HasDisplayCover));
        }
    }

    public string? BackCoverPath
    {
        get
        {
            return _backCoverPath;
        }
        set
        {
            if (_backCoverPath == value)
            {
                return;
            }

            _backCoverPath = value;
            OnPropertyChanged(nameof(BackCoverPath));
            OnPropertyChanged(nameof(DisplayCoverPath));
            OnPropertyChanged(nameof(HasDisplayCover));
        }
    }

    public string? DisplayCoverPath
    {
        get
        {
            return IsSelected ? BackCoverPath ?? BoxArtPath : BoxArtPath;
        }
    }

    public bool HasDisplayCover
    {
        get
        {
            return !string.IsNullOrEmpty(DisplayCoverPath);
        }
    }

    public bool HasBoxArt
    {
        get
        {
            return !string.IsNullOrEmpty(BoxArtPath);
        }
    }

    public string PlaytimeDisplay
    {
        get
        {
            if (TimePlayed == TimeSpan.Zero && LastPlayed == null)
            {
                return "";
            }

            List<string> parts = new List<string>();
            if (TimePlayed > TimeSpan.Zero)
            {
                parts.Add(FormatTimeSpan(TimePlayed));
            }

            if (LastPlayed.HasValue)
            {
                parts.Add($"Last: {LastPlayed.Value:MMM d}");
            }

            return string.Join(" · ", parts);
        }
    }

    private static string FormatTimeSpan(TimeSpan ts)
    {
        if (ts.TotalHours >= 1)
        {
            return $"{(int)ts.TotalHours}h {ts.Minutes}m";
        }

        return $"{ts.Minutes}m";
    }
}