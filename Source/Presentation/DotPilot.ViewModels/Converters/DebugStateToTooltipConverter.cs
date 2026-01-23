using System.Globalization;
using Avalonia.Data.Converters;
using DotPilot.Core.Abstractions.Services;

namespace DotPilot.ViewModels.Converters;

public class DebugStateToTooltipConverter : IValueConverter
{
    public static readonly DebugStateToTooltipConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not DebugState state)
            return "Start Debugging (F5)";

        return state switch
        {
            DebugState.Running or DebugState.Starting => "Pause",
            DebugState.Paused => "Continue (F5)",
            _ => "Start Debugging (F5)"
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
