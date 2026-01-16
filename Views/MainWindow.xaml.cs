using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using ScreenCapture.Services;
using ScreenCapture.ViewModels;
using Application = System.Windows.Application;
using WinPoint = System.Windows.Point;

namespace ScreenCapture.Views;

public partial class MainWindow : Window
{
    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(System.Drawing.Point pt);
    
    [DllImport("user32.dll")]
    private static extern IntPtr GetDesktopWindow();
    
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);
    
    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();
    
    private readonly HotkeyService _hotkeyService;
    private MainViewModel ViewModel => (MainViewModel)DataContext;
    private DispatcherTimer? _videoTimer;
    private bool _isVideoPlaying;
    private bool _isUserDraggingSlider = false;
    private bool _isDraggingImage = false;
    private WinPoint _dragStartPoint;

    public MainWindow()
    {
        InitializeComponent();
        _hotkeyService = new HotkeyService();
        
        // Initialize dragging events for slider manually since we handle logic in code-behind
        VideoProgressSlider.PreviewMouseLeftButtonDown += (s, e) => _isUserDraggingSlider = true;
        VideoProgressSlider.PreviewMouseLeftButtonUp += (s, e) => _isUserDraggingSlider = false;
        // Handle case where mouse leaves while dragging
        VideoProgressSlider.LostMouseCapture += (s, e) => _isUserDraggingSlider = false;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _hotkeyService.Initialize(this);
        _hotkeyService.RegisterDefaultHotkeys();
        
        _hotkeyService.ScreenshotHotkeyPressed += (s, args) =>
        {
            Dispatcher.Invoke(() =>
            {
                if (ViewModel.CaptureScreenCommand.CanExecute(null))
                {
                    ViewModel.CaptureScreenCommand.Execute(null);
                }
            });
        };

        _hotkeyService.RegionHotkeyPressed += (s, args) =>
        {
            Dispatcher.Invoke(() =>
            {
                if (ViewModel.CaptureRegionCommand.CanExecute(null))
                {
                    ViewModel.CaptureRegionCommand.Execute(null);
                }
            });
        };

        _hotkeyService.WindowHotkeyPressed += (s, args) =>
        {
            Dispatcher.Invoke(() =>
            {
                if (ViewModel.CaptureWindowCommand.CanExecute(null))
                {
                    ViewModel.CaptureWindowCommand.Execute(null);
                }
            });
        };

        _hotkeyService.RecordHotkeyPressed += (s, args) =>
        {
            Dispatcher.InvokeAsync(() =>
            {
                if (!ViewModel.IsRecording && ViewModel.StartRecordingCommand.CanExecute(null))
                {
                    ViewModel.StartRecordingCommand.Execute(null);
                }
            });
        };

        _hotkeyService.StopRecordHotkeyPressed += (s, args) =>
        {
            Dispatcher.InvokeAsync(() =>
            {
                if (ViewModel.IsRecording)
                {
                    ViewModel.StopRecordingCommand.Execute(null);
                }
            });
        };

        ApplyAlwaysOnTop();
        ViewModel.PropertyChanged += (s, args) =>
        {
            if (args.PropertyName == nameof(ViewModel.WindowAlwaysOnTop))
            {
                ApplyAlwaysOnTop();
            }
        };
    }

    private void ApplyAlwaysOnTop()
    {
        Topmost = ViewModel.WindowAlwaysOnTop;
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        // Close button now directly closes the application
        ExitApplication();
    }

    private void Window_StateChanged(object sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && ViewModel.Settings.MinimizeToTray)
        {
            Hide();
        }
    }

    private void ShowWindow_Click(object sender, RoutedEventArgs e)
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void QuickScreenshot_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.CaptureScreenCommand.CanExecute(null))
        {
            ViewModel.CaptureScreenCommand.Execute(null);
            ViewModel.SaveScreenshotCommand.Execute(null);
        }
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        ExitApplication();
    }

    private void ExitApplication()
    {
        _hotkeyService.Dispose();
        TrayIcon.Dispose();
        Application.Current.Shutdown();
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.OpenSettingsCommand.CanExecute(null))
        {
            ViewModel.OpenSettingsCommand.Execute(null);
        }
    }

    private void Help_Click(object sender, RoutedEventArgs e)
    {
        System.Windows.MessageBox.Show(
            "Screen Capture - Usage Help\n\n" +
            "SCREENSHOT:\n" +
            "• Full Screen - Captures entire screen\n" +
            "• Region - Select a specific area to capture\n" +
            "• Window - Click on any window to capture it\n\n" +
            "RECORDING:\n" +
            "• Full Screen - Records entire screen\n" +
            "• Region - Records a specific area\n" +
            "• Window - Records a specific window\n" +
            "• Use Pause/Resume during recording\n" +
            "• Click Stop to finish and save video\n\n" +
            "HOTKEYS:\n" +
            "• Ctrl+Shift+S - Quick Screenshot\n" +
            "• Ctrl+Shift+R - Start Recording\n" +
            "• Ctrl+Shift+X - Stop Recording\n\n" +
            "PREVIEW:\n" +
            "• Edit - Open image editor\n" +
            "• Save - Save to configured folder\n" +
            "• Copy - Copy to clipboard\n" +
            "• Sticky - Create floating comparison window\n" +
            "• Drag image outside window to create sticky\n\n" +
            "STICKY WINDOWS:\n" +
            "• Drag preview image out to create floating window\n" +
            "• Windows auto-snap to screen edges\n" +
            "• Windows auto-snap to each other\n" +
            "• Perfect for comparing multiple screenshots\n" +
            "• Click X to close individual sticky windows\n\n" +
            "SETTINGS:\n" +
            "• Configure save location\n" +
            "• Set video quality and format\n" +
            "• Enable/disable stock ticker\n" +
            "• Customize hotkeys",
            "Help - Screen Capture",
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Information);
    }

    private void About_Click(object sender, RoutedEventArgs e)
    {
        var appName = LocalizationService.Instance.GetString("About_AppName");
        var version = LocalizationService.Instance.GetString("About_Version");
        var description = LocalizationService.Instance.GetString("About_Description");
        var copyright = LocalizationService.Instance.GetString("About_Copyright");
        var title = LocalizationService.Instance.GetString("About_Title");
        
        System.Windows.MessageBox.Show(
            $"{appName}\n\n{version}\n\n{description}\n\n{copyright}",
            title,
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Information);
    }

    private void Language_SimplifiedChinese_Click(object sender, RoutedEventArgs e)
    {
        LocalizationService.Instance.SetLanguage("zh-CN");
        ViewModel.Settings.Language = "zh-CN";
        ViewModel.Settings.Save();
    }

    private void Language_TraditionalChinese_Click(object sender, RoutedEventArgs e)
    {
        LocalizationService.Instance.SetLanguage("zh-TW");
        ViewModel.Settings.Language = "zh-TW";
        ViewModel.Settings.Save();
    }

    private void Language_English_Click(object sender, RoutedEventArgs e)
    {
        LocalizationService.Instance.SetLanguage("en-US");
        ViewModel.Settings.Language = "en-US";
        ViewModel.Settings.Save();
    }

    private void Theme_Dark_Click(object sender, RoutedEventArgs e)
    {
        ThemeService.Instance.SetTheme("Dark");
        ViewModel.Settings.Theme = "Dark";
        ViewModel.Settings.Save();
    }

    private void Theme_Light_Click(object sender, RoutedEventArgs e)
    {
        ThemeService.Instance.SetTheme("Light");
        ViewModel.Settings.Theme = "Light";
        ViewModel.Settings.Save();
    }

    #region Video Player Controls

    private void VideoPlayer_MediaOpened(object sender, RoutedEventArgs e)
    {
        if (VideoPlayer.NaturalDuration.HasTimeSpan)
        {
            VideoProgressSlider.Maximum = VideoPlayer.NaturalDuration.TimeSpan.TotalSeconds;
            UpdateTimeDisplay();
            
            // Initialize timer for updating progress
            if (_videoTimer == null)
            {
                _videoTimer = new DispatcherTimer();
                _videoTimer.Interval = TimeSpan.FromMilliseconds(100);
                _videoTimer.Tick += VideoTimer_Tick;
            }
        }
    }

    private void VideoPlayer_MediaEnded(object sender, RoutedEventArgs e)
    {
        _isVideoPlaying = false;
        PlayPauseButton.Content = "▶";
        _videoTimer?.Stop();
        VideoPlayer.Position = TimeSpan.Zero;
        VideoProgressSlider.Value = 0;
        UpdateTimeDisplay();
    }

    private void PlayPauseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isVideoPlaying)
        {
            VideoPlayer.Pause();
            _isVideoPlaying = false;
            PlayPauseButton.Content = "▶";
            _videoTimer?.Stop();
        }
        else
        {
            VideoPlayer.Play();
            _isVideoPlaying = true;
            PlayPauseButton.Content = "⏸";
            _videoTimer?.Start();
        }
    }

    private void VideoProgressSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isUserDraggingSlider)
        {
            VideoPlayer.Position = TimeSpan.FromSeconds(VideoProgressSlider.Value);
            UpdateTimeDisplay();
        }
    }

    private void VideoTimer_Tick(object? sender, EventArgs e)
    {
        if (!_isUserDraggingSlider && VideoPlayer.NaturalDuration.HasTimeSpan)
        {
            VideoProgressSlider.Value = VideoPlayer.Position.TotalSeconds;
            UpdateTimeDisplay();
        }
    }

    private void UpdateTimeDisplay()
    {
        var current = VideoPlayer.Position;
        var total = VideoPlayer.NaturalDuration.HasTimeSpan ? VideoPlayer.NaturalDuration.TimeSpan : TimeSpan.Zero;
        TimeDisplay.Text = $"{current:mm\\:ss} / {total:mm\\:ss}";
    }

    #endregion

    #region Image Preview Drag and Drop

    private void PreviewImage_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && ViewModel.LastCapture != null)
        {
            _isDraggingImage = true;
            _dragStartPoint = e.GetPosition(this);
        }
    }

    private Window? _dragPreviewWindow;
    private DispatcherTimer? _dragTimer;
    
    private void PreviewImage_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_isDraggingImage && e.LeftButton == MouseButtonState.Pressed && ViewModel.LastCapture != null)
        {
            WinPoint currentPosition = e.GetPosition(this);
            System.Windows.Vector diff = _dragStartPoint - currentPosition;

            if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
                Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
            {
                _isDraggingImage = false;
                
                // Create a simple floating window to show during drag
                _dragPreviewWindow = new Window
                {
                    WindowStyle = WindowStyle.None,
                    AllowsTransparency = true,
                    Background = System.Windows.Media.Brushes.Transparent,
                    ShowInTaskbar = false,
                    Topmost = true,
                    Width = 150,
                    Height = 150,
                    IsHitTestVisible = false
                };
                
                var dragImage = new System.Windows.Controls.Image
                {
                    Source = ViewModel.LastCapture,
                    Stretch = System.Windows.Media.Stretch.Uniform,
                    Opacity = 0.7
                };
                
                _dragPreviewWindow.Content = dragImage;
                
                // Initial position
                var initialPos = System.Windows.Forms.Cursor.Position;
                _dragPreviewWindow.Left = initialPos.X - _dragPreviewWindow.Width / 2;
                _dragPreviewWindow.Top = initialPos.Y - _dragPreviewWindow.Height / 2;
                _dragPreviewWindow.Show();
                
                // Use timer to track mouse globally
                _dragTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(16) // ~60fps
                };
                _dragTimer.Tick += DragTimer_Tick;
                _dragTimer.Start();
            }
        }
    }
    
    private void DragTimer_Tick(object? sender, EventArgs e)
    {
        // Check if left mouse button is still pressed
        if ((System.Windows.Forms.Control.MouseButtons & System.Windows.Forms.MouseButtons.Left) == 0)
        {
            // Mouse released - stop dragging
            StopDragging(true);
            return;
        }
        
        // Update drag window position
        if (_dragPreviewWindow != null)
        {
            var pos = System.Windows.Forms.Cursor.Position;
            _dragPreviewWindow.Left = pos.X - _dragPreviewWindow.Width / 2;
            _dragPreviewWindow.Top = pos.Y - _dragPreviewWindow.Height / 2;
        }
    }
    
    private void StopDragging(bool createWindow)
    {
        _dragTimer?.Stop();
        _dragTimer = null;
        
        if (_dragPreviewWindow != null)
        {
            _dragPreviewWindow.Close();
            _dragPreviewWindow = null;
        }
        
        if (createWindow)
        {
            CreateStickyWindowAtCursor();
        }
    }
    
    private void PreviewImage_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _isDraggingImage = false;
    }
    
    private void SaveAs_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.LastCapture == null) return;
        
        var settings = ViewModel.Settings;
        var saveDialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save Image As",
            Filter = GetImageFormatFilter(settings.ImageFormat),
            DefaultExt = settings.ImageFormat.ToLower(),
            FileName = $"Screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.{settings.ImageFormat.ToLower()}"
        };
        
        var result = saveDialog.ShowDialog();
        if (result == true)
        {
            try
            {
                var captureService = new ScreenCaptureService(settings);
                var savedPath = captureService.SaveScreenshotToPath(ViewModel.LastCapture, saveDialog.FileName);
                
                ViewModel.StatusMessage = $"Image saved: {savedPath}";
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
    
    private bool IsMouseOverOwnWindow()
    {
        var cursorPos = System.Windows.Forms.Cursor.Position;
        
        // Check if cursor is over our main window
        if (cursorPos.X >= Left && cursorPos.X <= Left + ActualWidth &&
            cursorPos.Y >= Top && cursorPos.Y <= Top + ActualHeight)
        {
            return true;
        }
        
        return false;
    }
    
    private void CreateStickyWindowAtCursor()
    {
        if (ViewModel.LastCapture == null) return;
        
        // Don't create if dropped back on our own window
        if (IsMouseOverOwnWindow())
        {
            ViewModel.StatusMessage = LocalizationService.Instance.GetString("Status_MustDropOnDesktop") ?? "Please drop on desktop";
            return;
        }
        
        // Get cursor position
        var cursorPos = System.Windows.Forms.Cursor.Position;
        
        // Create sticky window
        var stickyWindow = new Views.StickyImageWindow(ViewModel.LastCapture);
        
        // Position window at cursor
        stickyWindow.Left = cursorPos.X - stickyWindow.Width / 2;
        stickyWindow.Top = cursorPos.Y - stickyWindow.Height / 2;
        
        stickyWindow.Show();
        ViewModel.StatusMessage = LocalizationService.Instance.GetString("Status_StickyCreated") ?? "Sticky window created";
    }

    #endregion
}
