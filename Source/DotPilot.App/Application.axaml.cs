using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using DotPilot.Abstractions.Services;
using DotPilot.App.Services;
using DotPilot.Presenters;
using DotPilot.Views;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.App;

internal sealed partial class Application : Avalonia.Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var services = new ServiceCollection();
        ServiceConfiguration.ConfigureServices(services);
        Services = services.BuildServiceProvider();

        var paths = Services.GetRequiredService<IPathService>();
        paths.EnsureHomeExists();

        var preferencesService = Services.GetRequiredService<IPreferencesService>();
        preferencesService.Load();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            TextEditorBaseView.ApplicationPreferences = preferencesService.Current;
            TextEditorBaseView.ShortcutManager = Services.GetRequiredService<IShortcutManager>();

            var presenter = Services.GetRequiredService<MainPresenter>();
            desktop.MainWindow = (Window)presenter.View;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
