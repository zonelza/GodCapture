using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using ScreenCapture.Models;
using ScreenCapture.Services;
using WinPoint = System.Windows.Point;

namespace ScreenCapture.Views;

public partial class StickyImageWindow : Window
{
    private const double SnapDistance = 20;
    private bool _isDragging = false;
    private WinPoint _dragStartPoint;

    public StickyImageWindow(BitmapSource image)
    {
        InitializeComponent();
        StickyImage.Source = image;
        
        var aspectRatio = image.PixelWidth / (double)image.PixelHeight;
        if (aspectRatio > 1)
        {
            Width = 400;
            Height = 400 / aspectRatio;
        }
        else
        {
            Height = 400;
            Width = 400 * aspectRatio;
        }
        
        Left = SystemParameters.WorkArea.Width - Width - 50;
        Top = 100;
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1)
        {
            _isDragging = true;
            _dragStartPoint = e.GetPosition(this);
            DragMove();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var image = StickyImage.Source as BitmapSource;
            if (image == null) return;

            var settings = AppSettings.Load();
            var captureService = new ScreenCaptureService(settings);
            
            var fileName = captureService.SaveScreenshot(image);
            
            System.Windows.MessageBox.Show(
                $"Image saved: {fileName}",
                "Save Successful",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                $"Failed to save image: {ex.Message}",
                "Save Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
    
    private void SaveAsButton_Click(object sender, RoutedEventArgs e)
    {
        var image = StickyImage.Source as BitmapSource;
        if (image == null) return;
        
        var settings = AppSettings.Load();
        var saveDialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save Image As",
            Filter = GetImageFormatFilter(settings.ImageFormat),
            DefaultExt = settings.ImageFormat.ToLower(),
            FileName = $"Sticky_{DateTime.Now:yyyyMMdd_HHmmss}.{settings.ImageFormat.ToLower()}"
        };
        
        var result = saveDialog.ShowDialog();
        if (result == true)
        {
            try
            {
                var captureService = new ScreenCaptureService(settings);
                var savedPath = captureService.SaveScreenshotToPath(image, saveDialog.FileName);
                
                System.Windows.MessageBox.Show(
                    $"Image saved: {savedPath}",
                    "Save Successful",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    $"Failed to save image: {ex.Message}",
                    "Save Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
    
    private string GetImageFormatFilter(string format)
    {
        return format.ToUpper() switch
        {
            "PNG" => "PNG Files (*.png)|*.png|All Files (*.*)|*.*",
            "JPG" => "JPEG Files (*.jpg;*.jpeg)|*.jpg;*.jpeg|All Files (*.*)|*.*",
            "BMP" => "Bitmap Files (*.bmp)|*.bmp|All Files (*.*)|*.*",
            "GIF" => "GIF Files (*.gif)|*.gif|All Files (*.*)|*.*",
            _ => "All Image Files|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All Files (*.*)|*.*"
        };
    }

    private void Window_LocationChanged(object? sender, EventArgs e)
    {
        if (!_isDragging && IsLoaded)
        {
            ApplyMagneticSnapping();
        }
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (IsLoaded)
        {
            ApplyMagneticSnapping();
        }
    }

    private void ApplyMagneticSnapping()
    {
        var workArea = SystemParameters.WorkArea;
        var newLeft = Left;
        var newTop = Top;
        var changed = false;

        if (Math.Abs(Left) < SnapDistance)
        {
            newLeft = 0;
            changed = true;
        }
        else if (Math.Abs(Left + Width - workArea.Width) < SnapDistance)
        {
            newLeft = workArea.Width - Width;
            changed = true;
        }

        if (Math.Abs(Top) < SnapDistance)
        {
            newTop = 0;
            changed = true;
        }
        else if (Math.Abs(Top + Height - workArea.Height) < SnapDistance)
        {
            newTop = workArea.Height - Height;
            changed = true;
        }

        foreach (Window window in System.Windows.Application.Current.Windows)
        {
            if (window != this && window is StickyImageWindow otherSticky && window.IsVisible)
            {
                if (Math.Abs(Left - (otherSticky.Left + otherSticky.Width)) < SnapDistance &&
                    !(Top + Height < otherSticky.Top || Top > otherSticky.Top + otherSticky.Height))
                {
                    newLeft = otherSticky.Left + otherSticky.Width;
                    changed = true;
                }
                else if (Math.Abs(Left + Width - otherSticky.Left) < SnapDistance &&
                         !(Top + Height < otherSticky.Top || Top > otherSticky.Top + otherSticky.Height))
                {
                    newLeft = otherSticky.Left - Width;
                    changed = true;
                }

                if (Math.Abs(Top - (otherSticky.Top + otherSticky.Height)) < SnapDistance &&
                    !(Left + Width < otherSticky.Left || Left > otherSticky.Left + otherSticky.Width))
                {
                    newTop = otherSticky.Top + otherSticky.Height;
                    changed = true;
                }
                else if (Math.Abs(Top + Height - otherSticky.Top) < SnapDistance &&
                         !(Left + Width < otherSticky.Left || Left > otherSticky.Left + otherSticky.Width))
                {
                    newTop = otherSticky.Top - Height;
                    changed = true;
                }
            }
        }

        if (changed)
        {
            Left = newLeft;
            Top = newTop;
        }
    }
}
