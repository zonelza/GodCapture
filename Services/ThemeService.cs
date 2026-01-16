using System.Windows;

namespace ScreenCapture.Services;

public class ThemeService
{
    private static ThemeService? _instance;
    public static ThemeService Instance => _instance ??= new ThemeService();

    public event EventHandler? ThemeChanged;

    private ThemeService() { }

    public void SetTheme(string theme)
    {
        var dict = new ResourceDictionary();
        
        switch (theme.ToLower())
        {
            case "dark":
                dict.Source = new Uri("pack://application:,,,/Styles/Colors.xaml", UriKind.Absolute);
                break;
            case "light":
                dict.Source = new Uri("pack://application:,,,/Styles/LightColors.xaml", UriKind.Absolute);
                break;
            default:
                dict.Source = new Uri("pack://application:,,,/Styles/Colors.xaml", UriKind.Absolute);
                break;
        }

        var oldDict = System.Windows.Application.Current.Resources.MergedDictionaries
            .FirstOrDefault(d => d.Source?.OriginalString?.Contains("/Styles/Colors.xaml") == true || 
                                 d.Source?.OriginalString?.Contains("/Styles/LightColors.xaml") == true);
        
        if (oldDict != null)
        {
            System.Windows.Application.Current.Resources.MergedDictionaries.Remove(oldDict);
        }

        System.Windows.Application.Current.Resources.MergedDictionaries.Insert(0, dict);
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }
}
