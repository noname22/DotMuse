using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Views;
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

            // Resolve MainPresenter to wire up event handlers, then get view
            _ = Services.GetRequiredService<MainPresenter>();
            var mainView = Services.GetRequiredService<IMainView>();
            desktop.MainWindow = (Window)mainView;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
