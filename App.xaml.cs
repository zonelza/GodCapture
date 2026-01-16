using System.Windows;
using ScreenCapture.Models;
using ScreenCapture.Services;
using Application = System.Windows.Application;
using StartupEventArgs = System.Windows.StartupEventArgs;
using ExitEventArgs = System.Windows.ExitEventArgs;

namespace ScreenCapture;

public partial class App : Application
{
    private HotkeyService? _hotkeyService;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _hotkeyService = new HotkeyService();
        
        var settings = AppSettings.Load();
        LocalizationService.Instance.SetLanguage(settings.Language);
        ThemeService.Instance.SetTheme(settings.Theme);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hotkeyService?.Dispose();
        base.OnExit(e);
    }

    public static void ApplyTheme(string theme)
    {
        var app = Current;
        var resources = app.Resources.MergedDictionaries;
        
        // Find and remove existing color dictionary
        ResourceDictionary? toRemove = null;
        foreach (var dict in resources)
        {
            if (dict.Source != null && 
                (dict.Source.OriginalString.Contains("Colors.xaml") || 
                 dict.Source.OriginalString.Contains("LightColors.xaml")))
            {
                toRemove = dict;
                break;
            }
        }
        
        if (toRemove != null)
        {
            resources.Remove(toRemove);
        }
        
        // Add new color dictionary at the beginning
        var newColorsUri = theme == "Light" 
            ? new System.Uri("Styles/LightColors.xaml", System.UriKind.Relative)
            : new System.Uri("Styles/Colors.xaml", System.UriKind.Relative);
        
        resources.Insert(0, new ResourceDictionary { Source = newColorsUri });
        
        // Force refresh all windows
        foreach (Window window in app.Windows)
        {
            // Temporarily change and restore to force visual refresh
            var currentBg = window.Background;
            window.Background = null;
            window.Background = currentBg;
            window.UpdateLayout();
        }
    }
}
