using System.ComponentModel;

namespace XeniaManager.BigScreen.ViewModels.Items;

/// <summary>
/// A single key on the virtual keyboard.
/// </summary>
public class KeyItem : INotifyPropertyChanged
{
    public char Character { get; }
    public char ShiftedCharacter { get; }
    public bool IsLetter { get; }
    public KeyAction Action { get; }
    public int Row { get; }
    public int Col { get; }

    public double KeyWidth { get; }

    private string _displayText;

    public string DisplayText
    {
        get
        {
            return _displayText;
        }
        set
        {
            _displayText = value;
            OnPropertyChanged(nameof(DisplayText));
        }
    }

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

    public KeyItem(char character, char shiftedCharacter, bool isLetter, KeyAction action, int row, int col, double keyWidth = 44)
    {
        Character = character;
        ShiftedCharacter = shiftedCharacter;
        IsLetter = isLetter;
        Action = action;
        Row = row;
        Col = col;
        KeyWidth = keyWidth;
        _displayText = character.ToString();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>
/// What a keyboard key does when activated.
/// </summary>
public enum KeyAction
{
    Type,
    Shift,
    Tab,
    Space,
    Backspace,
    CapsLock,
    CursorLeft,
    CursorRight
}