using System;
using System.Runtime.InteropServices;
using XeniaManager.Core.Models;
using XeniaManager.Core.Services;
using XeniaManager.Logging;

namespace XeniaManager.BigScreen.Services;

/// <summary>
/// Synthesizes mouse events from gamepad D-pad and buttons while a native
/// file dialog is open. D-pad moves the cursor, A = left click, B = right
/// click, Y = Escape (cancel dialog).
/// </summary>
public class VirtualMouseService : IDisposable
{
    private const int MoveStep = 15;

    private readonly IGamepadInputService _gamepadService;
    private bool _active;
    public static bool IsActive { get; private set; }

    public VirtualMouseService(IGamepadInputService gamepadService)
    {
        _gamepadService = gamepadService;
    }

    public void Start()
    {
        if (_active)
        {
            return;
        }

        _active = true;
        IsActive = true;
        _gamepadService.ButtonPressed += OnButtonPressed;
        Logger.Info<VirtualMouseService>("Virtual mouse STARTED");
    }

    public void Stop()
    {
        if (!_active)
        {
            return;
        }

        _active = false;
        IsActive = false;
        _gamepadService.ButtonPressed -= OnButtonPressed;
        Logger.Debug<VirtualMouseService>("Virtual mouse stopped");
    }

    private void OnButtonPressed(GamepadButton button)
    {
        if (!_active)
        {
            return;
        }

        Logger.Debug<VirtualMouseService>($"VMouse: {button}");

        switch (button)
        {
            case GamepadButton.DpadUp:
                MoveMouse(0, -MoveStep);
                break;
            case GamepadButton.DpadDown:
                MoveMouse(0, MoveStep);
                break;
            case GamepadButton.DpadLeft:
                MoveMouse(-MoveStep, 0);
                break;
            case GamepadButton.DpadRight:
                MoveMouse(MoveStep, 0);
                break;
            case GamepadButton.A:
                ClickMouse(true);
                break;
            case GamepadButton.B:
                ClickMouse(false);
                break;
            case GamepadButton.Y:
                SendEscape();
                break;
        }
    }

    private static void MoveMouse(int dx, int dy)
    {
        INPUT input = new INPUT
        {
            type = INPUT_MOUSE,
            mi = new MOUSEINPUT
            {
                dx = dx,
                dy = dy,
                dwFlags = MOUSEEVENTF_MOVE,
                dwExtraInfo = GetMessageExtraInfo()
            }
        };
        uint sent = SendInput(1, ref input, Marshal.SizeOf<INPUT>());
        if (sent == 0)
        {
            Logger.Error<VirtualMouseService>($"SendInput FAILED, struct size = {Marshal.SizeOf<INPUT>()}");
        }
    }

    private static void ClickMouse(bool left)
    {
        uint down = left ? MOUSEEVENTF_LEFTDOWN : MOUSEEVENTF_RIGHTDOWN;
        uint up = left ? MOUSEEVENTF_LEFTUP : MOUSEEVENTF_RIGHTUP;

        INPUT input = new INPUT
        {
            type = INPUT_MOUSE,
            mi = new MOUSEINPUT
            {
                dwFlags = down,
                dwExtraInfo = GetMessageExtraInfo()
            }
        };
        uint sent = SendInput(1, ref input, Marshal.SizeOf<INPUT>());
        if (sent == 0)
        {
            Logger.Error<VirtualMouseService>($"SendInput click FAILED, struct size = {Marshal.SizeOf<INPUT>()}");
        }

        input.mi.dwFlags = up;
        SendInput(1, ref input, Marshal.SizeOf<INPUT>());
    }

    private static void SendEscape()
    {
        INPUT input = new INPUT
        {
            type = INPUT_KEYBOARD,
            ki = new KEYBDINPUT
            {
                wVk = 0x1B,
                dwFlags = 0
            }
        };
        SendInput(1, ref input, Marshal.SizeOf<INPUT>());

        input.ki.dwFlags = KEYEVENTF_KEYUP;
        SendInput(1, ref input, Marshal.SizeOf<INPUT>());
    }

    public void Dispose() => Stop();

    // --- P/Invoke ---

    private const uint INPUT_MOUSE = 0;
    private const uint INPUT_KEYBOARD = 1;
    private const uint MOUSEEVENTF_MOVE = 0x0001;
    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    [StructLayout(LayoutKind.Explicit)]
    private struct INPUT
    {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public MOUSEINPUT mi;
        [FieldOffset(8)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public uint _pad;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public uint _pad;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, ref INPUT pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern IntPtr GetMessageExtraInfo();
}