using System.Windows;
using Microsoft.Win32;
using ScreenCapture.Models;
using ScreenCapture.Services;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace ScreenCapture.Views;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;

    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        _settings = settings;
        LoadSettings();
    }

    private void LoadSettings()
    {
        ScreenshotPathBox.Text = _settings.SavePath;
        VideoPathBox.Text = _settings.VideoSavePath;
        
        foreach (System.Windows.Controls.ComboBoxItem item in ImageFormatCombo.Items)
        {
            if (item.Content.ToString() == _settings.ImageFormat)
            {
                ImageFormatCombo.SelectedItem = item;
                break;
            }
        }

        foreach (System.Windows.Controls.ComboBoxItem item in FrameRateCombo.Items)
        {
            if (item.Content.ToString() == _settings.VideoFrameRate.ToString())
            {
                FrameRateCombo.SelectedItem = item;
                break;
            }
        }

        IncludeCursorCheck.IsChecked = _settings.IncludeCursor;
        MinimizeToTrayCheck.IsChecked = _settings.MinimizeToTray;
        StartMinimizedCheck.IsChecked = _settings.StartMinimized;
        EnableStockTickerCheck.IsChecked = _settings.EnableStockTicker;
        
        foreach (System.Windows.Controls.ComboBoxItem item in ThemeCombo.Items)
        {
            if (item.Content.ToString() == _settings.Theme)
            {
                ThemeCombo.SelectedItem = item;
                break;
            }
        }
        
        foreach (System.Windows.Controls.ComboBoxItem item in LanguageCombo.Items)
        {
            if (item.Tag?.ToString() == _settings.Language)
            {
                LanguageCombo.SelectedItem = item;
                break;
            }
        }
        
        StockSymbolsBox.Text = _settings.StockSymbols;
        
        // Load hotkeys
        ScreenshotHotkeyBox.Text = _settings.ScreenshotHotkey;
        RegionHotkeyBox.Text = _settings.RegionHotkey;
        WindowHotkeyBox.Text = _settings.WindowHotkey;
        RecordHotkeyBox.Text = _settings.RecordHotkey;
        StopRecordHotkeyBox.Text = _settings.StopRecordHotkey;
    }

    private void BrowseScreenshotPath_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select Screenshots Folder",
            SelectedPath = _settings.SavePath
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            ScreenshotPathBox.Text = dialog.SelectedPath;
        }
    }

    private void BrowseVideoPath_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select Videos Folder",
            SelectedPath = _settings.VideoSavePath
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            VideoPathBox.Text = dialog.SelectedPath;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _settings.SavePath = ScreenshotPathBox.Text;
        _settings.VideoSavePath = VideoPathBox.Text;
        
        if (ImageFormatCombo.SelectedItem is System.Windows.Controls.ComboBoxItem imageItem)
        {
            _settings.ImageFormat = imageItem.Content.ToString() ?? "PNG";
        }

        if (FrameRateCombo.SelectedItem is System.Windows.Controls.ComboBoxItem fpsItem)
        {
            if (int.TryParse(fpsItem.Content.ToString(), out var fps))
            {
                _settings.VideoFrameRate = fps;
            }
        }

        _settings.IncludeCursor = IncludeCursorCheck.IsChecked ?? true;
        _settings.MinimizeToTray = MinimizeToTrayCheck.IsChecked ?? true;
        _settings.StartMinimized = StartMinimizedCheck.IsChecked ?? false;
        _settings.EnableStockTicker = EnableStockTickerCheck.IsChecked ?? false;
        
        if (ThemeCombo.SelectedItem is System.Windows.Controls.ComboBoxItem themeItem)
        {
            _settings.Theme = themeItem.Content.ToString() ?? "Dark";
        }
        
        if (LanguageCombo.SelectedItem is System.Windows.Controls.ComboBoxItem langItem)
        {
            var newLanguage = langItem.Tag?.ToString() ?? "zh-CN";
            if (newLanguage != _settings.Language)
            {
                _settings.Language = newLanguage;
                LocalizationService.Instance.SetLanguage(newLanguage);
            }
        }
        
        _settings.StockSymbols = StockSymbolsBox.Text;
        
        // Save hotkeys
        _settings.ScreenshotHotkey = ScreenshotHotkeyBox.Text ?? "Ctrl+Shift+S";
        _settings.RegionHotkey = RegionHotkeyBox.Text ?? "Ctrl+Shift+D";
        _settings.WindowHotkey = WindowHotkeyBox.Text ?? "Ctrl+Shift+F";
        _settings.RecordHotkey = RecordHotkeyBox.Text ?? "Ctrl+Shift+R";
        _settings.StopRecordHotkey = StopRecordHotkeyBox.Text ?? "Ctrl+Shift+X";

        _settings.Save();
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
