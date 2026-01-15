using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using ScreenCapture.Services;
using ScreenCapture.ViewModels;
using Application = System.Windows.Application;

namespace ScreenCapture.Views;

public partial class MainWindow : Window
{
    private readonly HotkeyService _hotkeyService;
    private MainViewModel ViewModel => (MainViewModel)DataContext;
    private DispatcherTimer _videoTimer;
    private bool _isVideoPlaying;
    private bool _isUserDraggingSlider;

    public MainWindow()
    {
        InitializeComponent();
        _hotkeyService = new HotkeyService();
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

    private void VideoTimer_Tick(object sender, EventArgs e)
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
}
