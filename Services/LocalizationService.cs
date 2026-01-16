using System.Windows;

namespace ScreenCapture.Services;

public class LocalizationService
{
    private static LocalizationService? _instance;
    public static LocalizationService Instance => _instance ??= new LocalizationService();

    public event EventHandler? LanguageChanged;

    private LocalizationService() { }

    public void SetLanguage(string languageCode)
    {
        var dict = new ResourceDictionary();
        
        switch (languageCode)
        {
            case "zh-CN":
                dict.Source = new Uri("pack://application:,,,/Resources/Strings.zh-CN.xaml", UriKind.Absolute);
                break;
            case "zh-TW":
                dict.Source = new Uri("pack://application:,,,/Resources/Strings.zh-TW.xaml", UriKind.Absolute);
                break;
            case "en-US":
                dict.Source = new Uri("pack://application:,,,/Resources/Strings.en-US.xaml", UriKind.Absolute);
                break;
            default:
                dict.Source = new Uri("pack://application:,,,/Resources/Strings.zh-CN.xaml", UriKind.Absolute);
                break;
        }

        var oldDict = System.Windows.Application.Current.Resources.MergedDictionaries
            .FirstOrDefault(d => d.Source?.OriginalString?.Contains("/Resources/Strings.") == true);
        
        if (oldDict != null)
        {
            System.Windows.Application.Current.Resources.MergedDictionaries.Remove(oldDict);
        }

        System.Windows.Application.Current.Resources.MergedDictionaries.Add(dict);
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public string GetString(string key)
    {
        if (System.Windows.Application.Current.Resources.Contains(key))
        {
            return System.Windows.Application.Current.Resources[key]?.ToString() ?? key;
        }
        return key;
    }
}
