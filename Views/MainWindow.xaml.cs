using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using ScreenCapture.Services;
using ScreenCapture.ViewModels;
using Application = System.Windows.Application;
using WinPoint = System.Windows.Point;

namespace ScreenCapture.Views;

public partial class MainWindow : Window
{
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
        if (ViewModel.Settings.MinimizeToTray)
        {
            e.Cancel = true;
            Hide();
            TrayIcon.ShowBalloonTip("Screen Capture", "Application minimized to tray", Hardcodet.Wpf.TaskbarNotification.BalloonIcon.Info);
        }
        else
        {
            ExitApplication();
        }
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
        System.Windows.MessageBox.Show(
            "Screen Capture Application\n\n" +
            "Version: 1.0.0\n\n" +
            "A powerful screen capture and recording tool with advanced features.\n\n" +
            "© 2026 Screen Capture\n" +
            "All rights reserved.",
            "About Screen Capture",
            System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Information);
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

                WinPoint screenPosition = PointToScreen(currentPosition);
                
                var windowBounds = new System.Drawing.Rectangle(
                    (int)Left, 
                    (int)Top, 
                    (int)ActualWidth, 
                    (int)ActualHeight);

                if (screenPosition.X < windowBounds.Left || 
                    screenPosition.X > windowBounds.Right ||
                    screenPosition.Y < windowBounds.Top || 
                    screenPosition.Y > windowBounds.Bottom)
                {
                    if (ViewModel.CreateStickyWindowCommand.CanExecute(null))
                    {
                        ViewModel.CreateStickyWindowCommand.Execute(null);
                    }
                }
            }
        }
        else if (e.LeftButton == MouseButtonState.Released)
        {
            _isDraggingImage = false;
        }
    }

    #endregion
}
