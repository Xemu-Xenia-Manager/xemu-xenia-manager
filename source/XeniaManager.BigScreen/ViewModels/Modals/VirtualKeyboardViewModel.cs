using System;
using System.Collections.Generic;
using System.Linq;
using XeniaManager.BigScreen.Models;
using XeniaManager.BigScreen.ViewModels.Items;
using XeniaManager.Logging;

namespace XeniaManager.BigScreen.ViewModels.Modals;

/// <summary>
/// On-screen QWERTY keyboard modal for controller-driven text input.
/// Arrow keys move the cursor, A types, Y deletes, X confirms, B cancels.
/// </summary>
public class VirtualKeyboardViewModel : ModalViewModelBase<string?>
{
    private readonly char[,] _keys;
    private readonly int _rows;
    private readonly int _cols;
    private readonly int _maxLen;
    private readonly Func<char, bool> _validator;

    private int _cursorRow;
    private int _cursorCol;
    private string _buffer = "";

    /// <summary>
    /// The title shown at the top of the keyboard.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// The current input buffer (live-updated as the user types).
    /// </summary>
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

    /// <summary>
    /// The text shown in the input preview (buffer + cursor block).
    /// </summary>
    public string CursorText
    {
        get
        {
            return _buffer + "█";
        }
    }

    /// <summary>
    /// Keys for row 0 (QWERTYUIOP).
    /// </summary>
    public List<KeyItem> Row0Keys { get; }

    /// <summary>
    /// Keys for row 1 (ASDFGHJKL).
    /// </summary>
    public List<KeyItem> Row1Keys { get; }

    /// <summary>
    /// Keys for row 2 (ZXCVBNM).
    /// </summary>
    public List<KeyItem> Row2Keys { get; }

    public VirtualKeyboardViewModel(
        string title,
        string initialValue = "",
        int maxLength = 50,
        Func<char, bool>? validator = null)
    {
        Title = title;
        _maxLen = maxLength;
        _validator = validator ?? (_ => true);
        Buffer = initialValue;

        // QWERTY layout (3 rows)
        string[] rows =
        {
            "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM"
        };

        _rows = rows.Length;
        _cols = rows[0].Length; // 10 (row 0 is longest)
        _keys = new char[_rows, _cols];

        Row0Keys = new List<KeyItem>();
        Row1Keys = new List<KeyItem>();
        Row2Keys = new List<KeyItem>();

        for (int r = 0; r < _rows; r++)
        {
            for (int c = 0; c < _cols; c++)
            {
                if (c < rows[r].Length)
                {
                    _keys[r, c] = rows[r][c];
                    KeyItem item = new KeyItem(rows[r][c], r, c);
                    switch (r)
                    {
                        case 0: Row0Keys.Add(item); break;
                        case 1: Row1Keys.Add(item); break;
                        case 2: Row2Keys.Add(item); break;
                    }
                }
                else
                {
                    _keys[r, c] = ' ';
                }
            }
        }

        _cursorRow = 0;
        _cursorCol = 0;
        UpdateKeyStates();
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
                TypeChar();
                return true;
            case NavigationCommand.Details: // Y
                DeleteChar();
                return true;
            case NavigationCommand.CycleSort: // X
                Confirm();
                return true;
            case NavigationCommand.Back:
                Close(null);
                return true;
            default:
                return false;
        }
    }

    private void MoveCursor(int dCol, int dRow)
    {
        int newRow = Math.Clamp(_cursorRow + dRow, 0, _rows - 1);
        int newCol = Math.Clamp(_cursorCol + dCol, 0, _cols - 1);

        // Skip padding spaces (rows shorter than 10)
        if (_keys[newRow, newCol] == ' ')
        {
            return;
        }

        _cursorRow = newRow;
        _cursorCol = newCol;
        UpdateKeyStates();
    }

    private void TypeChar()
    {
        if (_buffer.Length >= _maxLen)
        {
            return;
        }

        char c = _keys[_cursorRow, _cursorCol];
        if (c == ' ' || !_validator(c))
        {
            return;
        }

        Buffer = _buffer + c;
        Logger.Debug<VirtualKeyboardViewModel>($"Typed '{c}', buffer='{_buffer}'");
    }

    private void DeleteChar()
    {
        if (_buffer.Length == 0)
        {
            return;
        }

        Buffer = _buffer[..^1];
    }

    private void Confirm()
    {
        Logger.Info<VirtualKeyboardViewModel>($"Keyboard confirmed: '{_buffer}'");
        Close(_buffer);
    }

    private void UpdateKeyStates()
    {
        // Unfocus all, focus the current
        foreach (KeyItem k in Row0Keys)
        {
            k.IsFocused = false;
        }

        foreach (KeyItem k in Row1Keys)
        {
            k.IsFocused = false;
        }

        foreach (KeyItem k in Row2Keys)
        {
            k.IsFocused = false;
        }

        // Find the focused key
        KeyItem? target = null;
        if (_cursorRow == 0)
        {
            target = Row0Keys.FirstOrDefault(k => k.Col == _cursorCol);
        }
        else if (_cursorRow == 1)
        {
            target = Row1Keys.FirstOrDefault(k => k.Col == _cursorCol);
        }
        else if (_cursorRow == 2)
        {
            target = Row2Keys.FirstOrDefault(k => k.Col == _cursorCol);
        }

        if (target != null)
        {
            target.IsFocused = true;
        }
    }
}