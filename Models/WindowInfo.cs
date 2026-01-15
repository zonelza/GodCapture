using System.Windows.Media.Imaging;

namespace ScreenCapture.Models;

public class WindowInfo
{
    public IntPtr Handle { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ProcessName { get; set; } = string.Empty;
    public BitmapSource? Icon { get; set; }

    public override string ToString() => Title;
}
