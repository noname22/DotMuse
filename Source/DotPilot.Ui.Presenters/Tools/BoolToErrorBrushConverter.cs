using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace DotPilot.Ui.Presenters.Tools;

public class BoolToErrorBrushConverter : IValueConverter
{
    public static readonly BoolToErrorBrushConverter Instance = new();

    private static readonly IBrush NormalBrush = new SolidColorBrush(Color.Parse("#007ACC"));
    private static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#F14C4C"));

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is true ? ErrorBrush : NormalBrush;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
