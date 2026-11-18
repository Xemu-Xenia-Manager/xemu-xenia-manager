using System.ComponentModel;

namespace XeniaManager.BigScreen.ViewModels.Items;

/// <summary>
/// A single key on the virtual keyboard. Exposes IsFocused for XAML highlighting.
/// </summary>
public class KeyItem : INotifyPropertyChanged
{
    public char Character { get; }
    public int Row { get; }
    public int Col { get; }

    private bool _isFocused;

    public bool IsFocused
    {
        get
        {
            return _isFocused;
        }
        set
        {
            _isFocused = value;
            OnPropertyChanged(nameof(IsFocused));
        }
    }

    public KeyItem(char character, int row, int col)
    {
        Character = character;
        Row = row;
        Col = col;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}