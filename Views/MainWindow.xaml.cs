using System.ComponentModel;
using System.Windows;
using ScreenCapture.Services;
using ScreenCapture.ViewModels;
using Application = System.Windows.Application;

namespace ScreenCapture.Views;

public partial class MainWindow : Window
{
    private readonly HotkeyService _hotkeyService;
    private MainViewModel ViewModel => (MainViewModel)DataContext;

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
}
