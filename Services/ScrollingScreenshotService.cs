using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Media.Imaging;
using System.Windows.Forms;

namespace ScreenCapture.Services;

public class ScrollingScreenshotService
{
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string className, string windowTitle);

    private const uint WM_VSCROLL = 0x0115;
    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_KEYUP = 0x0101;
    private const uint VK_NEXT = 0x22; // Page Down key
    private const uint VK_PRIOR = 0x21; // Page Up key
    private const uint SB_PAGEDOWN = 3;
    private const uint SB_LINEDOWN = 1;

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
            // Force window to foreground
            ForceForegroundWindow(windowHandle);
            Thread.Sleep(800);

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
                // Try multiple scroll methods
                bool scrolled = TryScrollWindow(windowHandle);
                Thread.Sleep(500);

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

    private void ForceForegroundWindow(IntPtr hWnd)
    {
        uint foreThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        uint appThread = GetCurrentThreadId();

        if (foreThread != appThread)
        {
            AttachThreadInput(foreThread, appThread, true);
            SetForegroundWindow(hWnd);
            AttachThreadInput(foreThread, appThread, false);
        }
        else
        {
            SetForegroundWindow(hWnd);
        }
    }

    private bool TryScrollWindow(IntPtr windowHandle)
    {
        try
        {
            // Method 1: Use SendKeys (most reliable for most applications)
            SendKeys.SendWait("{PGDN}");
            Thread.Sleep(100);
            
            // Method 2: Send Page Down key message
            SendMessage(windowHandle, WM_KEYDOWN, (IntPtr)VK_NEXT, IntPtr.Zero);
            Thread.Sleep(50);
            SendMessage(windowHandle, WM_KEYUP, (IntPtr)VK_NEXT, IntPtr.Zero);
            
            // Method 3: Send scroll message
            SendMessage(windowHandle, WM_VSCROLL, (IntPtr)SB_PAGEDOWN, IntPtr.Zero);
            
            // Method 4: Try to find and scroll child windows
            IntPtr child = FindWindowEx(windowHandle, IntPtr.Zero, null, null);
            if (child != IntPtr.Zero)
            {
                SendMessage(child, WM_VSCROLL, (IntPtr)SB_PAGEDOWN, IntPtr.Zero);
                SendMessage(child, WM_KEYDOWN, (IntPtr)VK_NEXT, IntPtr.Zero);
                Thread.Sleep(50);
                SendMessage(child, WM_KEYUP, (IntPtr)VK_NEXT, IntPtr.Zero);
            }
            
            return true;
        }
        catch
        {
            return false;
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
        
        // Calculate actual overlap for each pair of images
        var actualOverlaps = new List<int>();
        for (int i = 0; i < images.Count - 1; i++)
        {
            int overlap = FindBestOverlap(images[i], images[i + 1], overlapHeight);
            actualOverlaps.Add(overlap);
        }

        // Calculate total height with actual overlaps
        int totalHeight = images[0].Height;
        for (int i = 0; i < actualOverlaps.Count; i++)
        {
            totalHeight += images[i + 1].Height - actualOverlaps[i];
        }

        var result = new Bitmap(width, totalHeight);
        using (var graphics = Graphics.FromImage(result))
        {
            graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            graphics.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;
            
            int currentY = 0;
            graphics.DrawImage(images[0], 0, currentY);
            currentY += images[0].Height;

            for (int i = 0; i < actualOverlaps.Count; i++)
            {
                currentY -= actualOverlaps[i];
                graphics.DrawImage(images[i + 1], 0, currentY);
                currentY += images[i + 1].Height;
            }
        }

        return result;
    }

    private int FindBestOverlap(Bitmap img1, Bitmap img2, int maxOverlap)
    {
        int bestOverlap = 0;
        double bestScore = double.MaxValue;
        int minOverlap = Math.Min(50, maxOverlap / 2);

        // Search for best overlap position
        for (int overlap = minOverlap; overlap <= maxOverlap; overlap += 5)
        {
            double score = CalculateOverlapDifference(img1, img2, overlap);
            if (score < bestScore)
            {
                bestScore = score;
                bestOverlap = overlap;
            }
        }

        return bestOverlap;
    }

    private double CalculateOverlapDifference(Bitmap img1, Bitmap img2, int overlap)
    {
        if (overlap > img1.Height || overlap > img2.Height) return double.MaxValue;

        int startY1 = img1.Height - overlap;
        int startY2 = 0;
        
        long totalDiff = 0;
        int pixelCount = 0;
        int step = Math.Max(1, img1.Width / 100); // Sample every N pixels for performance

        for (int y = 0; y < overlap; y++)
        {
            for (int x = 0; x < img1.Width; x += step)
            {
                var pixel1 = img1.GetPixel(x, startY1 + y);
                var pixel2 = img2.GetPixel(x, startY2 + y);

                int diff = Math.Abs(pixel1.R - pixel2.R) +
                          Math.Abs(pixel1.G - pixel2.G) +
                          Math.Abs(pixel1.B - pixel2.B);
                
                totalDiff += diff;
                pixelCount++;
            }
        }

        return pixelCount > 0 ? (double)totalDiff / pixelCount : double.MaxValue;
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
