using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms; // Ensure UseWindowsForms is enabled in csproj
using System.Windows.Media.Imaging;

namespace ScreenCapture.Services;

public class ScrollingScreenshotService
{
    // P/Invoke definitions
    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int X, int Y);

    [DllImport("user32.dll")]
    private static extern void mouse_event(uint dwFlags, uint dx, uint dy, int dwData, int dwExtraInfo);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    private const uint MOUSEEVENTF_WHEEL = 0x0800;
    private const int WHEEL_DELTA = 120;

    public BitmapSource CaptureScrollingWindow(IntPtr windowHandle)
    {
        var captures = new List<Bitmap>();
        var offsets = new List<int>();

        try
        {
            // 1. Activate window and move mouse to center
            PrepareWindow(windowHandle);

            // 2. Scroll to top
            ScrollToTop();

            // 3. Capture loop
            var firstCapture = CaptureWindow(windowHandle);
            captures.Add(firstCapture);
            offsets.Add(0);

            int maxScrolls = 50;
            int scrollCount = 0;
            int currentTotalHeight = firstCapture.Height;

            // Keep track of the last valid capture to compare against
            Bitmap lastCapture = firstCapture;

            while (scrollCount < maxScrolls)
            {
                // Scroll down
                PerformScrollDown();
                Thread.Sleep(600); // Wait for scroll animation/rendering

                var currentCapture = CaptureWindow(windowHandle);

                // Calculate scroll distance (offset)
                int dy = CalculateScrollDistance(lastCapture, currentCapture);

                // If offset is 0 or very small, we haven't moved (end of content)
                if (dy <= 0)
                {
                    currentCapture.Dispose();
                    break;
                }

                captures.Add(currentCapture);
                offsets.Add(dy);

                lastCapture = currentCapture;
                scrollCount++;
            }

            // 4. Stitch images
            return StitchImages(captures, offsets);
        }
        finally
        {
            // Cleanup
            foreach (var bmp in captures)
            {
                bmp?.Dispose();
            }
        }
    }

    private void PrepareWindow(IntPtr hWnd)
    {
        SetForegroundWindow(hWnd);
        Thread.Sleep(300);

        if (GetWindowRect(hWnd, out RECT rect))
        {
            int centerX = rect.Left + (rect.Right - rect.Left) / 2;
            int centerY = rect.Top + (rect.Bottom - rect.Top) / 2;
            SetCursorPos(centerX, centerY);
        }
        Thread.Sleep(200);
    }

    private void ScrollToTop()
    {
        // Vigorously scroll up
        for (int i = 0; i < 15; i++)
        {
            mouse_event(MOUSEEVENTF_WHEEL, 0, 0, 120 * 5, 0); // Scroll up 5 clicks
            Thread.Sleep(50);
        }
        Thread.Sleep(1000); // Give it time to settle
    }

    private void PerformScrollDown()
    {
        // Scroll down a moderate amount (e.g., 3 clicks)
        mouse_event(MOUSEEVENTF_WHEEL, 0, 0, -120 * 3, 0);
    }

    private Bitmap CaptureWindow(IntPtr windowHandle)
    {
        GetWindowRect(windowHandle, out RECT rect);
        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;

        // Sanity check
        width = Math.Max(1, width);
        height = Math.Max(1, height);

        var bitmap = new Bitmap(width, height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(width, height));
        }
        return bitmap;
    }

    /// <summary>
    /// Calculates how many pixels the content moved UP (so we scrolled DOWN).
    /// Returns dy such that img1[dy] matches img2[0].
    /// </summary>
    private int CalculateScrollDistance(Bitmap img1, Bitmap img2)
    {
        if (img1.Width != img2.Width || img1.Height != img2.Height) return 0;

        int width = img1.Width;
        int height = img1.Height;

        // We assume we scrolled down, so img2 shows content that was below img1.
        // But since we only scroll a bit (3 clicks), img2 overlaps significantly with img1.
        // img2's Top (row 0) should match some row 'y' in img1.
        // If matches at 'y', then 'y' is the distance we scrolled.

        // Optimize: Check only reasonable range.
        // We scrolled 3 clicks. Each click is usually ~30-50 pixels. So ~100-200 pixels.
        // But it varies. Let's check from y=10 to y=height/2.

        // Sampling columns for performance
        int[] sampleCols = { width / 4, width / 2, width * 3 / 4 };

        for (int y = 10; y < height - 10; y++)
        {
            bool match = true;

            // Check sample columns first
            foreach (int x in sampleCols)
            {
                Color c1 = img1.GetPixel(x, y);
                Color c2 = img2.GetPixel(x, 0);

                if (!ColorsMatch(c1, c2))
                {
                    match = false;
                    break;
                }
            }

            if (match)
            {
                // Verify with a full row check
                if (CheckRowMatch(img1, y, img2, 0))
                {
                    // Also verify a second row to avoid false positives (e.g. solid background)
                    // Check row 10 in img2 matches row y+10 in img1
                    if (y + 10 < height && CheckRowMatch(img1, y + 10, img2, 10))
                    {
                        return y;
                    }
                }
            }
        }

        return 0; // No match found
    }

    private bool CheckRowMatch(Bitmap img1, int y1, Bitmap img2, int y2)
    {
        int width = img1.Width;
        // Check every Nth pixel
        int step = Math.Max(1, width / 50);

        for (int x = 0; x < width; x += step)
        {
            Color c1 = img1.GetPixel(x, y1);
            Color c2 = img2.GetPixel(x, y2);
            if (!ColorsMatch(c1, c2)) return false;
        }
        return true;
    }

    private bool ColorsMatch(Color c1, Color c2)
    {
        return Math.Abs(c1.R - c2.R) <= 10 &&
               Math.Abs(c1.G - c2.G) <= 10 &&
               Math.Abs(c1.B - c2.B) <= 10;
    }

    private BitmapSource StitchImages(List<Bitmap> captures, List<int> offsets)
    {
        if (captures.Count == 0) return null;

        int width = captures[0].Width;

        // Calculate total height
        // Image 0 is at 0.
        // Image 1 is at offsets[1] (relative to Img 0)
        // Image 2 is at offsets[1] + offsets[2] (relative to Img 0)

        int totalHeight = captures[0].Height;
        int currentY = 0;

        var absOffsets = new List<int>();
        absOffsets.Add(0);

        for (int i = 1; i < offsets.Count; i++)
        {
            currentY += offsets[i];
            absOffsets.Add(currentY);
        }

        // The last image ends at last_abs_offset + height
        totalHeight = absOffsets[absOffsets.Count - 1] + captures[captures.Count - 1].Height;

        var result = new Bitmap(width, totalHeight);
        using (var g = Graphics.FromImage(result))
        {
            // Fill with background just in case
            g.Clear(Color.White);

            for (int i = 0; i < captures.Count; i++)
            {
                g.DrawImage(captures[i], 0, absOffsets[i]);
            }
        }

        return ConvertToBitmapSource(result);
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
