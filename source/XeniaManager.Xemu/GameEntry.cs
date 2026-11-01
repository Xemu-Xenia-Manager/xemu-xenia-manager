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

    private string? _boxArtPath;
    public string? BoxArtPath
    {
        get => _boxArtPath;
        set
        {
            _boxArtPath = value;
            OnPropertyChanged(nameof(BoxArtPath));
            OnPropertyChanged(nameof(HasBoxArt));
        }
    }

    public bool HasBoxArt => !string.IsNullOrEmpty(BoxArtPath);
}