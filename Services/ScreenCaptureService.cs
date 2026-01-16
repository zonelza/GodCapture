using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using ScreenCapture.Helpers;
using ScreenCapture.Models;

namespace ScreenCapture.Services;

public class ScreenCaptureService
{
    private readonly AppSettings _settings;

    public ScreenCaptureService(AppSettings settings)
    {
        _settings = settings;
    }

    public BitmapSource CaptureFullScreen(bool includeCursor = true)
    {
        var bounds = WindowHelper.GetVirtualScreenBounds();
        return CaptureRegion(bounds, includeCursor);
    }

    public BitmapSource CaptureWindow(IntPtr hWnd, bool includeCursor = true)
    {
        var bounds = WindowHelper.GetWindowBounds(hWnd);
        return CaptureRegion(bounds, includeCursor);
    }

    public BitmapSource CaptureRegion(Rectangle region, bool includeCursor = true)
    {
        using var bitmap = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        
        graphics.CopyFromScreen(region.Left, region.Top, 0, 0, region.Size, CopyPixelOperation.SourceCopy);

        if (includeCursor && _settings.IncludeCursor)
        {
            DrawCursor(graphics, region);
        }

        return ConvertToBitmapSource(bitmap);
    }

    private void DrawCursor(Graphics graphics, Rectangle captureRegion)
    {
        var cursorInfo = new NativeMethods.CURSORINFO();
        cursorInfo.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(cursorInfo);

        if (NativeMethods.GetCursorInfo(out cursorInfo) && cursorInfo.flags == NativeMethods.CURSOR_SHOWING)
        {
            var hIcon = NativeMethods.CopyIcon(cursorInfo.hCursor);
            if (hIcon != IntPtr.Zero)
            {
                try
                {
                    if (NativeMethods.GetIconInfo(hIcon, out var iconInfo))
                    {
                        var cursorX = cursorInfo.ptScreenPos.X - captureRegion.Left - iconInfo.xHotspot;
                        var cursorY = cursorInfo.ptScreenPos.Y - captureRegion.Top - iconInfo.yHotspot;

                        using var cursorIcon = Icon.FromHandle(hIcon);
                        graphics.DrawIcon(cursorIcon, cursorX, cursorY);

                        if (iconInfo.hbmMask != IntPtr.Zero)
                            NativeMethods.DeleteObject(iconInfo.hbmMask);
                        if (iconInfo.hbmColor != IntPtr.Zero)
                            NativeMethods.DeleteObject(iconInfo.hbmColor);
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }
    }

    public string SaveScreenshot(BitmapSource image, string? customPath = null)
    {
        var savePath = customPath ?? _settings.SavePath;
        if (!Directory.Exists(savePath))
        {
            Directory.CreateDirectory(savePath);
        }

        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var extension = _settings.ImageFormat.ToLower();
        var fileName = $"Screenshot_{timestamp}.{extension}";
        var filePath = Path.Combine(savePath, fileName);

        BitmapEncoder encoder = _settings.ImageFormat.ToUpper() switch
        {
            "PNG" => new PngBitmapEncoder(),
            "JPG" or "JPEG" => new JpegBitmapEncoder { QualityLevel = 95 },
            "BMP" => new BmpBitmapEncoder(),
            "GIF" => new GifBitmapEncoder(),
            _ => new PngBitmapEncoder()
        };

        encoder.Frames.Add(BitmapFrame.Create(image));

        using var stream = new FileStream(filePath, FileMode.Create);
        encoder.Save(stream);

        return filePath;
    }

    public string SaveScreenshotToPath(BitmapSource image, string filePath)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var extension = Path.GetExtension(filePath).TrimStart('.').ToUpper();
        BitmapEncoder encoder = extension switch
        {
            "PNG" => new PngBitmapEncoder(),
            "JPG" or "JPEG" => new JpegBitmapEncoder { QualityLevel = 95 },
            "BMP" => new BmpBitmapEncoder(),
            "GIF" => new GifBitmapEncoder(),
            _ => new PngBitmapEncoder()
        };

        encoder.Frames.Add(BitmapFrame.Create(image));

        using var stream = new FileStream(filePath, FileMode.Create);
        encoder.Save(stream);

        return filePath;
    }

    public void CopyToClipboard(BitmapSource image)
    {
        System.Windows.Clipboard.SetImage(image);
    }

    private static BitmapSource ConvertToBitmapSource(Bitmap bitmap)
    {
        var bitmapData = bitmap.LockBits(
            new Rectangle(0, 0, bitmap.Width, bitmap.Height),
            ImageLockMode.ReadOnly,
            bitmap.PixelFormat);

        var bitmapSource = BitmapSource.Create(
            bitmapData.Width,
            bitmapData.Height,
            bitmap.HorizontalResolution,
            bitmap.VerticalResolution,
            System.Windows.Media.PixelFormats.Bgra32,
            null,
            bitmapData.Scan0,
            bitmapData.Stride * bitmapData.Height,
            bitmapData.Stride);

        bitmap.UnlockBits(bitmapData);
        bitmapSource.Freeze();

        return bitmapSource;
    }
}
