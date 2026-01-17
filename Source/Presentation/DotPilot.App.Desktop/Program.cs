using System;
using Avalonia;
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
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
