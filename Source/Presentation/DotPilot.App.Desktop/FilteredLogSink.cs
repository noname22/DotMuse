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
        if (ShouldFilter(messageTemplate))
            return;
        _inner.Log(level, area, source, messageTemplate);
    }

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues)
    {
        if (ShouldFilter(messageTemplate))
            return;
        _inner.Log(level, area, source, messageTemplate, propertyValues);
    }

    private static bool ShouldFilter(string messageTemplate)
        => messageTemplate.Contains("[IME]", StringComparison.Ordinal);
}
