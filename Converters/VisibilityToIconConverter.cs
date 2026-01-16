using System.Globalization;
using System.Windows.Data;

namespace ScreenCapture.Converters;

public class VisibilityToIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var isVisible = value is bool b && b;
        return isVisible ? "👁" : "👁‍🗨";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
