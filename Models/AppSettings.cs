using System.IO;
using System.Text.Json;

namespace ScreenCapture.Models;

public class AppSettings
{
    public string SavePath { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
    public string VideoSavePath { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
    public string ImageFormat { get; set; } = "PNG";
    public int VideoFrameRate { get; set; } = 30;
    public int VideoBitrate { get; set; } = 8000;
    public string VideoQuality { get; set; } = "Medium"; // High, Medium, Low
    public string VideoFormat { get; set; } = "MP4"; // MP4, MKV, AVI, GIF
    public bool IncludeCursor { get; set; } = true;
    public bool RecordAudio { get; set; } = false;
    public bool MinimizeToTray { get; set; } = true;
    public bool StartMinimized { get; set; } = false;
    
    public string StockSymbols { get; set; } = "sh601166,AAPL,MSFT";
    public bool ShowStockTicker { get; set; } = false;
    public bool WindowAlwaysOnTop { get; set; } = false;

    public string ScreenshotHotkey { get; set; } = "Ctrl+Shift+S";
    public string RecordHotkey { get; set; } = "Ctrl+Shift+R";
    public string StopRecordHotkey { get; set; } = "Ctrl+Shift+X";

    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ScreenCapture",
        "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch { }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            var directory = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch { }
    }
}
