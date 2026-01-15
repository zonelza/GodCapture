using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Media.Imaging;

namespace ScreenCapture.Services;

public class ScrollingScreenshotService
{
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    private const uint WM_VSCROLL = 0x0115;
    private const uint SB_PAGEDOWN = 3;
    private const uint SB_PAGEUP = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    public BitmapSource CaptureScrollingWindow(IntPtr windowHandle)
    {
        var screenshots = new List<Bitmap>();
        
        try
        {
            SetForegroundWindow(windowHandle);
            Thread.Sleep(500);

            GetWindowRect(windowHandle, out RECT rect);
            int width = rect.Right - rect.Left;
            int height = rect.Bottom - rect.Top;

            var firstCapture = CaptureWindow(windowHandle);
            screenshots.Add(firstCapture);

            int scrollCount = 0;
            int maxScrolls = 50;
            int overlapHeight = height / 4;

            while (scrollCount < maxScrolls)
            {
                SendMessage(windowHandle, WM_VSCROLL, (IntPtr)SB_PAGEDOWN, IntPtr.Zero);
                Thread.Sleep(300);

                var newCapture = CaptureWindow(windowHandle);
                
                if (ImagesAreSimilar(screenshots[screenshots.Count - 1], newCapture, overlapHeight))
                {
                    newCapture.Dispose();
                    break;
                }

                screenshots.Add(newCapture);
                scrollCount++;
            }

            var stitched = StitchImages(screenshots, overlapHeight);
            return ConvertToBitmapSource(stitched);
        }
        finally
        {
            foreach (var bmp in screenshots)
            {
                bmp?.Dispose();
            }
        }
    }

    private Bitmap CaptureWindow(IntPtr windowHandle)
    {
        GetWindowRect(windowHandle, out RECT rect);
        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;

        var bitmap = new Bitmap(width, height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(width, height));
        }
        return bitmap;
    }

    private bool ImagesAreSimilar(Bitmap img1, Bitmap img2, int compareHeight)
    {
        if (img1.Width != img2.Width) return false;

        int startY1 = Math.Max(0, img1.Height - compareHeight);
        int startY2 = 0;
        int height = Math.Min(compareHeight, img1.Height);

        int differences = 0;
        int threshold = (int)(img1.Width * height * 0.05);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < img1.Width; x++)
            {
                var pixel1 = img1.GetPixel(x, startY1 + y);
                var pixel2 = img2.GetPixel(x, startY2 + y);

                if (Math.Abs(pixel1.R - pixel2.R) > 10 ||
                    Math.Abs(pixel1.G - pixel2.G) > 10 ||
                    Math.Abs(pixel1.B - pixel2.B) > 10)
                {
                    differences++;
                    if (differences > threshold) return false;
                }
            }
        }

        return true;
    }

    private Bitmap StitchImages(List<Bitmap> images, int overlapHeight)
    {
        if (images.Count == 0) return null;
        if (images.Count == 1) return new Bitmap(images[0]);

        int width = images[0].Width;
        int totalHeight = images[0].Height;

        for (int i = 1; i < images.Count; i++)
        {
            totalHeight += images[i].Height - overlapHeight;
        }

        var result = new Bitmap(width, totalHeight);
        using (var graphics = Graphics.FromImage(result))
        {
            int currentY = 0;
            graphics.DrawImage(images[0], 0, currentY);
            currentY += images[0].Height - overlapHeight;

            for (int i = 1; i < images.Count; i++)
            {
                graphics.DrawImage(images[i], 0, currentY);
                currentY += images[i].Height - overlapHeight;
            }
        }

        return result;
    }

    private BitmapSource ConvertToBitmapSource(Bitmap bitmap)
    {
        var bitmapData = bitmap.LockBits(
            new Rectangle(0, 0, bitmap.Width, bitmap.Height),
            ImageLockMode.ReadOnly,
            bitmap.PixelFormat);

        var bitmapSource = BitmapSource.Create(
            bitmapData.Width, bitmapData.Height,
            96, 96,
            System.Windows.Media.PixelFormats.Bgr32, null,
            bitmapData.Scan0, bitmapData.Stride * bitmapData.Height, bitmapData.Stride);

        bitmap.UnlockBits(bitmapData);
        bitmap.Dispose();

        return bitmapSource;
    }
}
