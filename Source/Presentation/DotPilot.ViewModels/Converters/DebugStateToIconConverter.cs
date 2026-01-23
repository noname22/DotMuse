using System.Globalization;
using Avalonia.Data.Converters;
using DotPilot.Core.Abstractions.Services;
using Material.Icons;

namespace DotPilot.ViewModels.Converters;

public class DebugStateToIconConverter : IValueConverter
{
    public static readonly DebugStateToIconConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not DebugState state)
            return MaterialIconKind.Play;

        return state switch
        {
            DebugState.Running or DebugState.Starting => MaterialIconKind.Pause,
            DebugState.Paused => MaterialIconKind.PlayPause,
            _ => MaterialIconKind.Play
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
