using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using DotPilot.App.Services;
using DotPilot.Core;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Editor;
using DotPilot.Presenters;
using DotPilot.Presenters.Presenters;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.App;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        Paths.EnsureHomeExists();

        var services = new ServiceCollection();
        ServiceConfiguration.ConfigureServices(services);
        Services = services.BuildServiceProvider();
        ServiceLocator.Services = Services;

        var preferencesService = Services.GetRequiredService<IPreferencesService>();
        preferencesService.Load();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            TextEditorBase.ApplicationPreferences = preferencesService.Current;
            TextEditorBase.ShortcutManager = Services.GetRequiredService<IShortcutManager>();

            var presenter = Services.GetRequiredService<MainPresenter>();
            desktop.MainWindow = (Window)presenter.View;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
