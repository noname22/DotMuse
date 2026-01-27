using System;
using Avalonia.Logging;

namespace DotPilot.App.Desktop;

internal sealed class FilteredLogSink : ILogSink
{
    private readonly ILogSink _inner;

    public FilteredLogSink(ILogSink inner)
    {
        _inner = inner;
    }

    public bool IsEnabled(LogEventLevel level, string area)
        => _inner.IsEnabled(level, area);

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate)
    {
        if (ShouldFilter(messageTemplate, source))
            return;
        _inner.Log(level, area, source, messageTemplate);
    }

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues)
    {
        if (ShouldFilter(messageTemplate, source) || ShouldFilterValues(propertyValues))
            return;
        _inner.Log(level, area, source, messageTemplate, propertyValues);
    }

    private static bool ShouldFilter(string messageTemplate, object? source)
    {
        // Filter by message content
        if (messageTemplate.Contains("[IME]", StringComparison.Ordinal))
            return true;

        // Filter by source type (IBus IME-related classes)
        if (source is not null)
        {
            var typeName = source.GetType().Name;
            if (typeName.Contains("IBus", StringComparison.OrdinalIgnoreCase) ||
                typeName.Contains("Ime", StringComparison.OrdinalIgnoreCase) ||
                typeName.Contains("TextInputMethod", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static bool ShouldFilterValues(object?[] propertyValues)
    {
        foreach (var value in propertyValues)
        {
            if (value is string str && str.Contains("[IME]", StringComparison.Ordinal))
                return true;
            if (value is Exception ex && ex.Message.Contains("[IME]", StringComparison.Ordinal))
                return true;
        }
        return false;
    }
}
