using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using ScreenCapture.Models;

namespace ScreenCapture.Helpers;

public static class WindowHelper
{
    public static List<WindowInfo> GetOpenWindows()
    {
        var windows = new List<WindowInfo>();

        NativeMethods.EnumWindows((hWnd, lParam) =>
        {
            if (!NativeMethods.IsWindowVisible(hWnd))
                return true;

            var length = NativeMethods.GetWindowTextLength(hWnd);
            if (length == 0)
                return true;

            var sb = new StringBuilder(length + 1);
            NativeMethods.GetWindowText(hWnd, sb, sb.Capacity);
            var title = sb.ToString();

            if (string.IsNullOrWhiteSpace(title))
                return true;

            NativeMethods.GetWindowRect(hWnd, out var rect);
            if (rect.Width <= 0 || rect.Height <= 0)
                return true;

            NativeMethods.GetWindowThreadProcessId(hWnd, out var processId);
            
            try
            {
                var process = Process.GetProcessById((int)processId);
                var windowInfo = new WindowInfo
                {
                    Handle = hWnd,
                    Title = title,
                    ProcessName = process.ProcessName
                };

                try
                {
                    var mainModule = process.MainModule;
                    if (mainModule != null)
                    {
                        var icon = System.Drawing.Icon.ExtractAssociatedIcon(mainModule.FileName);
                        if (icon != null)
                        {
                            windowInfo.Icon = Imaging.CreateBitmapSourceFromHIcon(
                                icon.Handle,
                                Int32Rect.Empty,
                                BitmapSizeOptions.FromEmptyOptions());
                        }
                    }
                }
                catch { }

                windows.Add(windowInfo);
            }
            catch { }

            return true;
        }, IntPtr.Zero);

        return windows;
    }

    public static System.Drawing.Rectangle GetWindowBounds(IntPtr hWnd)
    {
        if (NativeMethods.DwmGetWindowAttribute(hWnd, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS,
            out var rect, System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.RECT>()) == 0)
        {
            return new System.Drawing.Rectangle(rect.Left, rect.Top, rect.Width, rect.Height);
        }

        NativeMethods.GetWindowRect(hWnd, out rect);
        return new System.Drawing.Rectangle(rect.Left, rect.Top, rect.Width, rect.Height);
    }

    public static System.Drawing.Rectangle GetVirtualScreenBounds()
    {
        return new System.Drawing.Rectangle(
            (int)SystemParameters.VirtualScreenLeft,
            (int)SystemParameters.VirtualScreenTop,
            (int)SystemParameters.VirtualScreenWidth,
            (int)SystemParameters.VirtualScreenHeight);
    }
}
