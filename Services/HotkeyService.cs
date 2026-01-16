using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using ScreenCapture.Helpers;

namespace ScreenCapture.Services;

public class HotkeyService : IDisposable
{
    private readonly Dictionary<int, Action> _hotkeyActions = new();
    private HwndSource? _source;
    private IntPtr _windowHandle;
    private int _currentId;

    public event EventHandler? ScreenshotHotkeyPressed;
    public event EventHandler? RegionHotkeyPressed;
    public event EventHandler? WindowHotkeyPressed;
    public event EventHandler? RecordHotkeyPressed;
    public event EventHandler? StopRecordHotkeyPressed;

    public void Initialize(Window window)
    {
        var helper = new WindowInteropHelper(window);
        _windowHandle = helper.Handle;
        _source = HwndSource.FromHwnd(_windowHandle);
        _source?.AddHook(HwndHook);
    }

    public bool RegisterHotkey(ModifierKeys modifiers, Key key, Action callback)
    {
        var id = ++_currentId;
        uint mod = 0;

        if (modifiers.HasFlag(ModifierKeys.Alt))
            mod |= NativeMethods.MOD_ALT;
        if (modifiers.HasFlag(ModifierKeys.Control))
            mod |= NativeMethods.MOD_CONTROL;
        if (modifiers.HasFlag(ModifierKeys.Shift))
            mod |= NativeMethods.MOD_SHIFT;
        if (modifiers.HasFlag(ModifierKeys.Windows))
            mod |= NativeMethods.MOD_WIN;

        var vk = (uint)KeyInterop.VirtualKeyFromKey(key);

        if (NativeMethods.RegisterHotKey(_windowHandle, id, mod, vk))
        {
            _hotkeyActions[id] = callback;
            return true;
        }

        return false;
    }

    public void RegisterDefaultHotkeys()
    {
        RegisterHotkey(ModifierKeys.Control | ModifierKeys.Shift, Key.S, 
            () => ScreenshotHotkeyPressed?.Invoke(this, EventArgs.Empty));
        
        RegisterHotkey(ModifierKeys.Control | ModifierKeys.Shift, Key.D, 
            () => RegionHotkeyPressed?.Invoke(this, EventArgs.Empty));
        
        RegisterHotkey(ModifierKeys.Control | ModifierKeys.Shift, Key.F, 
            () => WindowHotkeyPressed?.Invoke(this, EventArgs.Empty));
        
        RegisterHotkey(ModifierKeys.Control | ModifierKeys.Shift, Key.R, 
            () => RecordHotkeyPressed?.Invoke(this, EventArgs.Empty));
        
        RegisterHotkey(ModifierKeys.Control | ModifierKeys.Shift, Key.X, 
            () => StopRecordHotkeyPressed?.Invoke(this, EventArgs.Empty));
    }

    private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY)
        {
            var id = wParam.ToInt32();
            if (_hotkeyActions.TryGetValue(id, out var action))
            {
                action?.Invoke();
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    public void UnregisterAll()
    {
        foreach (var id in _hotkeyActions.Keys)
        {
            NativeMethods.UnregisterHotKey(_windowHandle, id);
        }
        _hotkeyActions.Clear();
    }

    public void Dispose()
    {
        UnregisterAll();
        _source?.RemoveHook(HwndHook);
    }

    public static (ModifierKeys modifiers, Key key) ParseHotkeyString(string hotkeyString)
    {
        var modifiers = ModifierKeys.None;
        var key = Key.None;

        var parts = hotkeyString.Split('+');
        foreach (var part in parts)
        {
            var trimmed = part.Trim().ToLower();
            switch (trimmed)
            {
                case "ctrl":
                case "control":
                    modifiers |= ModifierKeys.Control;
                    break;
                case "alt":
                    modifiers |= ModifierKeys.Alt;
                    break;
                case "shift":
                    modifiers |= ModifierKeys.Shift;
                    break;
                case "win":
                case "windows":
                    modifiers |= ModifierKeys.Windows;
                    break;
                default:
                    if (Enum.TryParse<Key>(part.Trim(), true, out var parsedKey))
                    {
                        key = parsedKey;
                    }
                    break;
            }
        }

        return (modifiers, key);
    }
}
