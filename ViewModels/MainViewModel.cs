using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using ScreenCapture.Helpers;
using ScreenCapture.Models;
using ScreenCapture.Services;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;
using MessageBoxResult = System.Windows.MessageBoxResult;
using Visibility = System.Windows.Visibility;
using ICommand = System.Windows.Input.ICommand;

namespace ScreenCapture.ViewModels;

public class MainViewModel : BaseViewModel
{
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
    
    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    
    private const int SW_RESTORE = 9;
    
    private readonly ScreenCaptureService _captureService;
    private readonly ScreenRecorderService _recorderService;
    private readonly StockService _stockService;
    private readonly AppSettings _settings;

    private BitmapSource? _lastCapture;
    private string? _lastVideoPath;
    private bool _isImagePreview = true;
    private bool _isVideoPreview;
    private string _statusMessage = "Ready";
    private string _recordingTime = "00:00:00";
    private string _stockTickerText = "Loading stocks...";
    private bool _isRecording;
    private bool _isPaused;
    private bool _isProcessing;
    private bool _showPreview;
    private bool _windowAlwaysOnTop;
    private bool _stockTickerVisible = true;
    private System.Windows.Threading.DispatcherTimer _stockDataTimer;
    private System.Windows.Threading.DispatcherTimer _stockDisplayTimer;
    private List<StockInfo> _currentStocks = new();
    private int _currentStockIndex = 0;

    public MainViewModel()
    {
        _settings = AppSettings.Load();
        _windowAlwaysOnTop = _settings.WindowAlwaysOnTop;
        _captureService = new ScreenCaptureService(_settings);
        _recorderService = new ScreenRecorderService(_settings);
        _stockService = new StockService();

        _recorderService.StateChanged += OnRecordingStateChanged;
        _recorderService.RecordingTimeUpdated += OnRecordingTimeUpdated;
        _recorderService.RecordingCompleted += OnRecordingCompleted;
        _recorderService.RecordingError += OnRecordingError;

        CaptureScreenCommand = new RelayCommand(CaptureScreen);
        CaptureRegionCommand = new RelayCommand(CaptureRegion);
        CaptureWindowCommand = new RelayCommand(CaptureWindowInteractive);
        
        StartRecordingCommand = new AsyncRelayCommand(async () => await StartRecording(CaptureMode.FullScreen), () => !IsRecording && !IsProcessing);
        StartRegionRecordingCommand = new AsyncRelayCommand(async () => await StartRecording(CaptureMode.Region), () => !IsRecording && !IsProcessing);
        StartWindowRecordingCommand = new AsyncRelayCommand(async () => await StartRecording(CaptureMode.Window), () => !IsRecording && !IsProcessing);
        
        StopRecordingCommand = new AsyncRelayCommand(StopRecording, () => IsRecording && !IsProcessing);
        PauseRecordingCommand = new RelayCommand(PauseRecording, () => IsRecording && !IsPaused && !IsProcessing);
        ResumeRecordingCommand = new RelayCommand(ResumeRecording, () => IsPaused && !IsProcessing);
        
        SaveScreenshotCommand = new RelayCommand(SaveScreenshot, () => LastCapture != null && !IsProcessing);
        CopyToClipboardCommand = new RelayCommand(CopyToClipboard, () => LastCapture != null && !IsProcessing);
        OpenSaveFolderCommand = new RelayCommand(OpenSaveFolder);
        OpenSettingsCommand = new RelayCommand(OpenSettings);
        ToggleAlwaysOnTopCommand = new RelayCommand(ToggleAlwaysOnTop);
        ToggleStockTickerVisibilityCommand = new RelayCommand(ToggleStockTickerVisibility);
        EditImageCommand = new RelayCommand(EditImage, () => LastCapture != null && !IsProcessing);
        CreateStickyWindowCommand = new RelayCommand(CreateStickyWindow, () => LastCapture != null && !IsProcessing);

        // Timer for fetching stock data (every 30 seconds)
        _stockDataTimer = new System.Windows.Threading.DispatcherTimer();
        _stockDataTimer.Interval = TimeSpan.FromSeconds(30);
        _stockDataTimer.Tick += async (s, e) => await RefreshStockData();

        // Timer for rotating stock display (every 3 seconds)
        _stockDisplayTimer = new System.Windows.Threading.DispatcherTimer();
        _stockDisplayTimer.Interval = TimeSpan.FromSeconds(3);
        _stockDisplayTimer.Tick += (s, e) => RotateTicker();

        UpdateStockTimersState();

        // Initial update if enabled
        if (StockTickerEnabled)
        {
            _stockTickerVisible = true;
            _ = RefreshStockData();
        }
        else
        {
            _stockTickerVisible = false;
        }
    }

    private void UpdateStockTimersState()
    {
        if (StockTickerEnabled)
        {
            _stockDataTimer.Start();
            _stockDisplayTimer.Start();
        }
        else
        {
            _stockDataTimer.Stop();
            _stockDisplayTimer.Stop();
            _stockTickerVisible = false;
            OnPropertyChanged(nameof(StockTickerVisible));
        }
    }

    private async Task RefreshStockData()
    {
        if (!StockTickerEnabled) return;

        try
        {
            _currentStocks = await _stockService.GetStockDataAsync(_settings.StockSymbols);
            if (_currentStocks.Count > 0)
            {
                _currentStockIndex = 0;
                RotateTicker();
            }
        }
        catch
        {
            StockTickerText = "Stock data unavailable";
        }
    }

    private void RotateTicker()
    {
        if (!StockTickerEnabled || _currentStocks.Count == 0) return;

        var stock = _currentStocks[_currentStockIndex];
        
        var arrow = stock.Change >= 0 ? "↑" : "↓";
        var sign = stock.Change >= 0 ? "+" : "";
        
        StockTickerText = $"{stock.Symbol}: {stock.Price:F2} {arrow} {sign}{stock.Change:F2} ({sign}{stock.ChangePercent:F2}%)  Open: {stock.Open:F2}  Prev: {stock.PreviousClose:F2}";
        
        _currentStockIndex = (_currentStockIndex + 1) % _currentStocks.Count;
    }

    public string StockTickerText
    {
        get => _stockTickerText;
        set => SetProperty(ref _stockTickerText, value);
    }

    public bool IsProcessing
    {
        get => _isProcessing;
        set => SetProperty(ref _isProcessing, value);
    }

    public BitmapSource? LastCapture
    {
        get => _lastCapture;
        set
        {
            if (SetProperty(ref _lastCapture, value))
            {
                ShowPreview = value != null;
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public string RecordingTime
    {
        get => _recordingTime;
        set => SetProperty(ref _recordingTime, value);
    }

    public bool IsRecording
    {
        get => _isRecording;
        set => SetProperty(ref _isRecording, value);
    }

    public bool IsPaused
    {
        get => _isPaused;
        set => SetProperty(ref _isPaused, value);
    }

    public bool ShowPreview
    {
        get => _showPreview;
        set => SetProperty(ref _showPreview, value);
    }

    public bool IsImagePreview
    {
        get => _isImagePreview;
        set => SetProperty(ref _isImagePreview, value);
    }

    public bool IsVideoPreview
    {
        get => _isVideoPreview;
        set => SetProperty(ref _isVideoPreview, value);
    }

    public string? LastVideoPath
    {
        get => _lastVideoPath;
        set => SetProperty(ref _lastVideoPath, value);
    }

    public bool WindowAlwaysOnTop
    {
        get => _windowAlwaysOnTop;
        set => SetProperty(ref _windowAlwaysOnTop, value);
    }

    public bool StockTickerEnabled
    {
        get => _settings.EnableStockTicker;
        set
        {
            if (_settings.EnableStockTicker != value)
            {
                _settings.EnableStockTicker = value;
                OnPropertyChanged();
                UpdateStockTimersState();
                if (value)
                {
                    _stockTickerVisible = true;
                    OnPropertyChanged(nameof(StockTickerVisible));
                    _ = RefreshStockData();
                }
                _settings.Save();
            }
        }
    }

    public bool StockTickerVisible
    {
        get => _stockTickerVisible && StockTickerEnabled;
        set
        {
            if (SetProperty(ref _stockTickerVisible, value))
            {
                OnPropertyChanged();
            }
        }
    }

    public AppSettings Settings => _settings;

    public ICommand CaptureScreenCommand { get; }
    public ICommand CaptureRegionCommand { get; }
    public ICommand CaptureWindowCommand { get; }
    public ICommand StartRecordingCommand { get; }
    public ICommand StartRegionRecordingCommand { get; }
    public ICommand StartWindowRecordingCommand { get; }
    public ICommand StopRecordingCommand { get; }
    public ICommand PauseRecordingCommand { get; }
    public ICommand ResumeRecordingCommand { get; }
    public ICommand SaveScreenshotCommand { get; }
    public ICommand CopyToClipboardCommand { get; }
    public ICommand OpenSaveFolderCommand { get; }
    public ICommand OpenSettingsCommand { get; }
    public ICommand ToggleAlwaysOnTopCommand { get; }
    public ICommand ToggleStockTickerVisibilityCommand { get; }
    public ICommand EditImageCommand { get; }
    public ICommand CreateStickyWindowCommand { get; }

    private void CaptureScreen()
    {
        HideWindowAndExecute(() =>
        {
            try
            {
                LastCapture = _captureService.CaptureFullScreen();
                StatusMessage = "Full screen captured";
                IsImagePreview = true;
                IsVideoPreview = false;
                ShowPreview = true;
            }
            catch (Exception ex)
            {
                StatusMessage = $"Capture failed: {ex.Message}";
            }
        });
    }

    private void CaptureRegion()
    {
        HideWindowAndExecute(() =>
        {
            var regionWindow = new Views.RegionSelectionWindow();
            if (regionWindow.ShowDialog() == true && regionWindow.RegionSelected)
            {
                try
                {
                    LastCapture = _captureService.CaptureRegion(regionWindow.SelectedRegion);
                    StatusMessage = "Region captured";
                    IsImagePreview = true;
                    IsVideoPreview = false;
                    ShowPreview = true;
                }
                catch (Exception ex)
                {
                    StatusMessage = $"Capture failed: {ex.Message}";
                }
            }
        });
    }

    private void CaptureWindowInteractive()
    {
        HideWindowAndExecute(() =>
        {
            var overlay = new Views.WindowSelectionOverlay();
            if (overlay.ShowDialog() == true && overlay.SelectedWindowHandle != IntPtr.Zero)
            {
                try
                {
                    LastCapture = _captureService.CaptureWindow(overlay.SelectedWindowHandle);
                    StatusMessage = "Window captured";
                    IsImagePreview = true;
                    IsVideoPreview = false;
                    ShowPreview = true;
                }
                catch (Exception ex)
                {
                    StatusMessage = $"Capture failed: {ex.Message}";
                }
            }
        });
    }

    private void HideWindowAndExecute(Action action)
    {
        // Debug check to see why it might be hiding
        // Check both property and settings to be safe
        if (WindowAlwaysOnTop || _settings.WindowAlwaysOnTop)
        {
            // If pinned, do NOT hide. Just execute.
            action();
            return;
        }

        var window = Application.Current.MainWindow;
        var wasMinimized = window?.WindowState == System.Windows.WindowState.Minimized;
        
        // Only hide if window is not minimized
        if (!wasMinimized && window?.Visibility == Visibility.Visible)
        {
            window?.Hide();
            // Give time for window to hide
            System.Threading.Thread.Sleep(200);
        }
        
        action();
        
        // Always restore and activate window after screenshot
        if (window != null)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                // Get window handle
                var windowHandle = new WindowInteropHelper(window).Handle;
                
                // Restore from minimized state using Win32 API
                if (window.WindowState == System.Windows.WindowState.Minimized)
                {
                    ShowWindow(windowHandle, SW_RESTORE);
                    window.WindowState = System.Windows.WindowState.Normal;
                }
                
                // Show window
                window.Show();
                
                // Temporarily set Topmost to bring window to front
                var wasTopmost = window.Topmost;
                window.Topmost = true;
                window.Topmost = wasTopmost;
                
                // Force window to foreground using Win32 API
                SetForegroundWindow(windowHandle);
                
                // Activate and focus
                window.Activate();
                window.Focus();
            });
        }
    }

    private async Task StartRecording(CaptureMode mode)
    {
        if (!_recorderService.IsFFmpegAvailable)
        {
            MessageBox.Show(
                "FFmpeg component is missing. Please ensure the application is correctly installed.",
                "Recording Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        try
        {
            System.Drawing.Rectangle? region = null;
            IntPtr? windowHandle = null;
            
            // Respect AlwaysOnTop for recording too
            var shouldHide = !WindowAlwaysOnTop && !_settings.WindowAlwaysOnTop;
            var window = Application.Current.MainWindow;
            var wasVisible = window?.Visibility == Visibility.Visible;
            
            if (mode == CaptureMode.Region)
            {
                if (wasVisible && shouldHide) window?.Hide();
                
                var regionWindow = new Views.RegionSelectionWindow();
                var result = regionWindow.ShowDialog();
                
                if (wasVisible && shouldHide) window?.Show();
                
                if (result != true || !regionWindow.RegionSelected)
                {
                    return;
                }
                region = regionWindow.SelectedRegion;
            }
            else if (mode == CaptureMode.Window)
            {
                if (wasVisible && shouldHide) window?.Hide();
                
                var overlay = new Views.WindowSelectionOverlay();
                var result = overlay.ShowDialog();
                
                if (wasVisible && shouldHide) window?.Show();
                
                if (result != true || overlay.SelectedWindowHandle == IntPtr.Zero)
                {
                    return;
                }
                windowHandle = overlay.SelectedWindowHandle;
            }

            RecordingTime = "00:00:00";
            await _recorderService.StartRecordingAsync(region, windowHandle);
            StatusMessage = "Recording started...";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Recording failed: {ex.Message}";
        }
    }

    private async Task StopRecording()
    {
        IsProcessing = true;
        StatusMessage = "Processing video...";
        try
        {
            await _recorderService.StopRecordingAsync();
            StatusMessage = "Recording stopped";
        }
        finally
        {
            IsProcessing = false;
        }
    }

    private void PauseRecording()
    {
        _recorderService.PauseRecording();
        StatusMessage = "Recording paused";
    }

    private void ResumeRecording()
    {
        _recorderService.ResumeRecording();
        StatusMessage = "Recording resumed";
    }

    private void SaveScreenshot()
    {
        if (LastCapture == null) return;

        try
        {
            var path = _captureService.SaveScreenshot(LastCapture);
            StatusMessage = $"Saved: {path}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Save failed: {ex.Message}";
        }
    }

    private void CopyToClipboard()
    {
        if (LastCapture == null) return;

        try
        {
            _captureService.CopyToClipboard(LastCapture);
            StatusMessage = "Copied to clipboard";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Copy failed: {ex.Message}";
        }
    }

    private void OpenSaveFolder()
    {
        try
        {
            Process.Start("explorer.exe", _settings.SavePath);
        }
        catch { }
    }

    private void OpenSettings()
    {
        var settingsWindow = new Views.SettingsWindow(_settings);
        settingsWindow.Owner = Application.Current.MainWindow;
        if (settingsWindow.ShowDialog() == true)
        {
            OnPropertyChanged(nameof(StockTickerEnabled));
            _ = RefreshStockData();
        }
    }

    private void ToggleAlwaysOnTop()
    {
        WindowAlwaysOnTop = !WindowAlwaysOnTop;
        _settings.WindowAlwaysOnTop = WindowAlwaysOnTop;
        _settings.Save();
        StatusMessage = WindowAlwaysOnTop ? "Window pinned (Always on Top)" : "Window unpinned";
    }

    private void ToggleStockTickerVisibility()
    {
        _stockTickerVisible = !_stockTickerVisible;
        OnPropertyChanged(nameof(StockTickerVisible));
    }

    private void EditImage()
    {
        if (LastCapture == null) return;

        var editorWindow = new Views.ImageEditorWindow(LastCapture);
        editorWindow.Owner = Application.Current.MainWindow;
        
        if (editorWindow.ShowDialog() == true && editorWindow.ImageEdited && editorWindow.EditedImage != null)
        {
            LastCapture = editorWindow.EditedImage;
            StatusMessage = "Image edited";
        }
    }

    private void CreateStickyWindow()
    {
        if (LastCapture == null) return;

        var stickyWindow = new Views.StickyImageWindow(LastCapture);
        stickyWindow.Show();
        StatusMessage = "Sticky window created";
    }

    private void OnRecordingStateChanged(object? sender, RecordingState state)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            IsRecording = state == RecordingState.Recording || state == RecordingState.Paused;
            IsPaused = state == RecordingState.Paused;
        });
    }

    private void OnRecordingTimeUpdated(object? sender, TimeSpan elapsed)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            RecordingTime = elapsed.ToString(@"hh\:mm\:ss");
        });
    }

    private void OnRecordingCompleted(object? sender, string videoPath)
    {
        StatusMessage = $"Recording saved: {videoPath}";
        LastVideoPath = videoPath;
        IsImagePreview = false;
        IsVideoPreview = true;
        ShowPreview = true;
        
        // Load video in MediaElement
        Application.Current.Dispatcher.Invoke(() =>
        {
            var mainWindow = Application.Current.MainWindow as Views.MainWindow;
            if (mainWindow != null)
            {
                mainWindow.VideoPlayer.Source = new Uri(videoPath);
            }
        });
    }

    private void OnRecordingError(object? sender, string error)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            StatusMessage = error;
            MessageBox.Show(error, "Recording Error", MessageBoxButton.OK, MessageBoxImage.Error);
        });
    }
}
