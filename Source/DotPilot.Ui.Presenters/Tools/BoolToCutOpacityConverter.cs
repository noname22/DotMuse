using System.Globalization;
using Avalonia.Data.Converters;

namespace DotPilot.Ui.Presenters.Tools;

public class BoolToCutOpacityConverter : IValueConverter
{
    public static readonly BoolToCutOpacityConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? 0.5 : 1.0;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
