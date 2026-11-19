using System;
using System.Collections.Generic;
using System.Linq;
using XeniaManager.BigScreen.Models;
using XeniaManager.BigScreen.ViewModels.Items;
using XeniaManager.Logging;

namespace XeniaManager.BigScreen.ViewModels.Modals;

/// <summary>
/// Full QWERTY keyboard modal with shift, caps lock, tab, space, backspace,
/// and text cursor movement.
/// </summary>
public class VirtualKeyboardViewModel : ModalViewModelBase<string?>
{
    private List<List<KeyItem>> _rows = new List<List<KeyItem>>();
    private readonly int _maxLen;
    private readonly Func<char, bool> _validator;

    private int _cursorRow;
    private int _cursorCol;
    private string _buffer = "";
    private int _textCursor;
    private bool _isShifted;
    private bool _isCapsLock;

    public string Title { get; }

    public string Buffer
    {
        get
        {
            return _buffer;
        }
        private set
        {
            _buffer = value;
            OnPropertyChanged(nameof(Buffer));
            OnPropertyChanged(nameof(CursorText));
        }
    }

    public string CursorText
    {
        get
        {
            int pos = Math.Min(_textCursor, _buffer.Length);
            return _buffer[..pos] + "█" + _buffer[pos..];
        }
    }

    public bool IsShifted
    {
        get
        {
            return _isShifted;
        }
        private set
        {
            _isShifted = value;
            OnPropertyChanged(nameof(IsShifted));
            UpdateDisplayTexts();
        }
    }

    public bool IsCapsLock
    {
        get
        {
            return _isCapsLock;
        }
        private set
        {
            _isCapsLock = value;
            OnPropertyChanged(nameof(IsCapsLock));
            UpdateDisplayTexts();
        }
    }

    public List<KeyItem> Row0Keys { get; private set; } = new List<KeyItem>();
    public List<KeyItem> Row1Keys { get; private set; } = new List<KeyItem>();
    public List<KeyItem> Row2Keys { get; private set; } = new List<KeyItem>();
    public List<KeyItem> Row3Keys { get; private set; } = new List<KeyItem>();
    public List<KeyItem> Row4Keys { get; private set; } = new List<KeyItem>();

    public VirtualKeyboardViewModel(
        string title,
        string initialValue = "",
        int maxLength = 50,
        Func<char, bool>? validator = null)
    {
        Title = title;
        _maxLen = maxLength;
        _validator = validator ?? (_ => true);
        _buffer = initialValue;
        _textCursor = _buffer.Length;

        BuildLayout();
        UpdateDisplayTexts();

        _cursorRow = 1;
        _cursorCol = 0;
        UpdateKeyStates();
    }

    private void BuildLayout()
    {
        _rows = new List<List<KeyItem>>();

        // Row 0: ` 1 2 3 4 5 6 7 8 9 0 - =
        string row0 = "`1234567890-=";
        string row0Shift = "~!@#$%^&*()_+";
        Row0Keys = new List<KeyItem>();
        for (int i = 0; i < row0.Length; i++)
        {
            Row0Keys.Add(new KeyItem(row0[i], row0Shift[i], false, KeyAction.Type, 0, i));
        }

        _rows.Add(Row0Keys);

        // Row 1: Q W E R T Y U I O P [ ] \
        string row1 = "qwertyuiop[]\\";
        string row1Shift = "QWERTYUIOP{}|";
        Row1Keys = new List<KeyItem>();
        for (int i = 0; i < row1.Length; i++)
        {
            bool isLetter = i < 10;
            Row1Keys.Add(new KeyItem(row1[i], row1Shift[i], isLetter, KeyAction.Type, 1, i));
        }

        _rows.Add(Row1Keys);

        // Row 2: A S D F G H J K L ; '
        string row2 = "asdfghjkl;'";
        string row2Shift = "ASDFGHJKL:\"";
        Row2Keys = new List<KeyItem>();
        for (int i = 0; i < row2.Length; i++)
        {
            bool isLetter = i < 9;
            Row2Keys.Add(new KeyItem(row2[i], row2Shift[i], isLetter, KeyAction.Type, 2, i));
        }

        _rows.Add(Row2Keys);

        // Row 3: Z X C V B N M , . /
        string row3 = "zxcvbnm,./";
        string row3Shift = "ZXCVBNM<>?";
        Row3Keys = new List<KeyItem>();
        for (int i = 0; i < row3.Length; i++)
        {
            bool isLetter = i < 7;
            Row3Keys.Add(new KeyItem(row3[i], row3Shift[i], isLetter, KeyAction.Type, 3, i));
        }

        _rows.Add(Row3Keys);

        // Row 4: SHIFT TAB ◀ SPACE ▶ ⌫ CAPS
        Row4Keys = new List<KeyItem>
        {
            new KeyItem('⇧', '⇧', false, KeyAction.Shift, 4, 0, 72),
            new KeyItem('\t', '\t', false, KeyAction.Tab, 4, 1, 56),
            new KeyItem('<', '<', false, KeyAction.CursorLeft, 4, 2, 44),
            new KeyItem(' ', ' ', false, KeyAction.Space, 4, 3, 120),
            new KeyItem('>', '>', false, KeyAction.CursorRight, 4, 4, 44),
            new KeyItem('⌫', '⌫', false, KeyAction.Backspace, 4, 5, 56),
            new KeyItem('C', 'C', false, KeyAction.CapsLock, 4, 6, 72)
        };
        _rows.Add(Row4Keys);
    }

    public override bool HandleInput(NavigationCommand command)
    {
        switch (command)
        {
            case NavigationCommand.MoveUp:
                MoveCursor(0, -1);
                return true;
            case NavigationCommand.MoveDown:
                MoveCursor(0, 1);
                return true;
            case NavigationCommand.MoveLeft:
                MoveCursor(-1, 0);
                return true;
            case NavigationCommand.MoveRight:
                MoveCursor(1, 0);
                return true;
            case NavigationCommand.Activate:
                ActivateKey();
                return true;
            case NavigationCommand.Details:
                DeleteChar();
                return true;
            case NavigationCommand.CycleSort:
                Confirm();
                return true;
            case NavigationCommand.Back:
                Close(null);
                return true;
            case NavigationCommand.Start:
                IsCapsLock = !IsCapsLock;
                Logger.Debug<VirtualKeyboardViewModel>($"Caps Lock: {IsCapsLock}");
                return true;
            case NavigationCommand.ToggleView:
                InsertChar('\t');
                return true;
            default:
                return false;
        }
    }

    private void MoveCursor(int dCol, int dRow)
    {
        int newRow = Math.Clamp(_cursorRow + dRow, 0, _rows.Count - 1);
        int maxCol = _rows[newRow].Count - 1;
        int newCol;

        if (newRow != _cursorRow)
        {
            newCol = Math.Clamp(_cursorCol, 0, maxCol);
        }
        else
        {
            newCol = Math.Clamp(_cursorCol + dCol, 0, maxCol);
        }

        _cursorRow = newRow;
        _cursorCol = newCol;
        UpdateKeyStates();
    }

    private void ActivateKey()
    {
        KeyItem key = _rows[_cursorRow][_cursorCol];

        switch (key.Action)
        {
            case KeyAction.Type:
                char c = GetTypedChar(key);
                if (_validator(c))
                {
                    InsertChar(c);
                    if (key.IsLetter && _isShifted && !_isCapsLock)
                    {
                        IsShifted = false;
                    }
                }

                break;
            case KeyAction.Shift:
                IsShifted = !IsShifted;
                Logger.Debug<VirtualKeyboardViewModel>($"Shift: {IsShifted}");
                break;
            case KeyAction.Tab:
                InsertChar('\t');
                break;
            case KeyAction.Space:
                InsertChar(' ');
                break;
            case KeyAction.Backspace:
                DeleteChar();
                break;
            case KeyAction.CapsLock:
                IsCapsLock = !IsCapsLock;
                Logger.Debug<VirtualKeyboardViewModel>($"Caps Lock: {IsCapsLock}");
                break;
            case KeyAction.CursorLeft:
                if (_textCursor > 0)
                {
                    _textCursor--;
                    OnPropertyChanged(nameof(CursorText));
                }

                break;
            case KeyAction.CursorRight:
                if (_textCursor < _buffer.Length)
                {
                    _textCursor++;
                    OnPropertyChanged(nameof(CursorText));
                }

                break;
        }
    }

    private char GetTypedChar(KeyItem key)
    {
        if (key.IsLetter)
        {
            if (_isCapsLock != _isShifted)
            {
                return key.ShiftedCharacter;
            }

            return key.Character;
        }

        return _isShifted ? key.ShiftedCharacter : key.Character;
    }

    private void InsertChar(char c)
    {
        if (_buffer.Length >= _maxLen)
        {
            return;
        }

        int pos = Math.Min(_textCursor, _buffer.Length);
        _buffer = _buffer[..pos] + c + _buffer[pos..];
        _textCursor = pos + 1;
        Buffer = _buffer;
        Logger.Debug<VirtualKeyboardViewModel>($"Typed '{c}', buffer='{_buffer}', cursor={_textCursor}");
    }

    private void DeleteChar()
    {
        if (_buffer.Length == 0)
        {
            return;
        }

        int pos = Math.Min(_textCursor, _buffer.Length);
        if (pos > 0)
        {
            _buffer = _buffer[..(pos - 1)] + _buffer[pos..];
            _textCursor = pos - 1;
            Buffer = _buffer;
        }
    }

    private void Confirm()
    {
        Logger.Info<VirtualKeyboardViewModel>($"Keyboard confirmed: '{_buffer}'");
        Close(_buffer);
    }

    private void UpdateKeyStates()
    {
        foreach (List<KeyItem> row in _rows)
        foreach (KeyItem k in row)
        {
            k.IsFocused = false;
        }

        if (_cursorRow < _rows.Count && _cursorCol < _rows[_cursorRow].Count)
        {
            _rows[_cursorRow][_cursorCol].IsFocused = true;
        }
    }

    private void UpdateDisplayTexts()
    {
        foreach (List<KeyItem> row in _rows)
        {
            foreach (KeyItem key in row)
            {
                switch (key.Action)
                {
                    case KeyAction.Type:
                        if (key.IsLetter)
                        {
                            bool showUpper = _isCapsLock != _isShifted;
                            key.DisplayText = (showUpper ? key.ShiftedCharacter : key.Character).ToString();
                        }
                        else
                        {
                            key.DisplayText = (_isShifted ? key.ShiftedCharacter : key.Character).ToString();
                        }

                        break;
                    case KeyAction.Shift:
                        key.DisplayText = _isShifted ? "SHIFT✓" : "SHIFT";
                        break;
                    case KeyAction.CapsLock:
                        key.DisplayText = _isCapsLock ? "CAPS✓" : "CAPS";
                        break;
                    case KeyAction.Space:
                        key.DisplayText = "SPACE";
                        break;
                    case KeyAction.Tab:
                        key.DisplayText = "TAB";
                        break;
                    case KeyAction.Backspace:
                        key.DisplayText = "⌫";
                        break;
                    case KeyAction.CursorLeft:
                        key.DisplayText = "◀";
                        break;
                    case KeyAction.CursorRight:
                        key.DisplayText = "▶";
                        break;
                }
            }
        }
    }
}