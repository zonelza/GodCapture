using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ScreenCapture.Helpers;
using Point = System.Windows.Point;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ScreenCapture.Views;

public partial class WindowSelectionOverlay : Window
{
    private IntPtr _selectedWindowHandle;
    private WindowInteropHelper? _interopHelper;

    public IntPtr SelectedWindowHandle => _selectedWindowHandle;

    public WindowSelectionOverlay()
    {
        InitializeComponent();
        
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _interopHelper = new WindowInteropHelper(this);
        Focus();
    }

    private void Window_MouseMove(object sender, MouseEventArgs e)
    {
        // We need screen coordinates for EnumWindows checks
        NativeMethods.GetCursorPos(out var screenPoint);

        IntPtr foundWindow = IntPtr.Zero;
        NativeMethods.RECT foundRect = new NativeMethods.RECT();

        NativeMethods.EnumWindows((hWnd, lParam) =>
        {
            if (hWnd == _interopHelper?.Handle) return true; // Skip overlay window
            if (!NativeMethods.IsWindowVisible(hWnd)) return true;

            // Check if window is minimized
            if (NativeMethods.GetWindowLong(hWnd, -16) == 0x20000000) return true; // WS_MINIMIZE

            NativeMethods.GetWindowRect(hWnd, out var rect);
            
            // Check if point is inside
            if (screenPoint.X >= rect.Left && screenPoint.X <= rect.Right &&
                screenPoint.Y >= rect.Top && screenPoint.Y <= rect.Bottom)
            {
                // Verify it's not the desktop or shell if possible, or just accept it
                // We want the top-most window that contains the point
                foundWindow = hWnd;
                foundRect = rect;
                return false; // Stop enumeration
            }
            return true;
        }, IntPtr.Zero);

        if (foundWindow != IntPtr.Zero)
        {
            _selectedWindowHandle = foundWindow;
            
            // Convert screen rect to overlay coordinates
            var left = foundRect.Left - Left;
            var top = foundRect.Top - Top;
            
            Highlighter.Width = foundRect.Width;
            Highlighter.Height = foundRect.Height;
            Highlighter.Margin = new Thickness(left, top, 0, 0);
            Highlighter.Visibility = Visibility.Visible;
        }
        else
        {
            Highlighter.Visibility = Visibility.Collapsed;
            _selectedWindowHandle = IntPtr.Zero;
        }
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_selectedWindowHandle != IntPtr.Zero)
        {
            DialogResult = true;
            Close();
        }
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
        }
    }
}
