using System;
using Avalonia;
using Avalonia.Logging;
using DotPilot.App;
using Microsoft.Build.Locator;

namespace DotPilot.App.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        MSBuildLocator.RegisterDefaults();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        var app = AppBuilder.Configure<Application>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

        // Wrap the default logger to filter out IME errors on Linux
        if (OperatingSystem.IsLinux() && Logger.Sink is not null)
        {
            Logger.Sink = new FilteredLogSink(Logger.Sink);
        }

        return app;
    }
}
