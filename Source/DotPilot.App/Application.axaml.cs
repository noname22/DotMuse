using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using DotPilot.App.Services;
using DotPilot.Abstractions.Services;
using DotPilot.Ui.Abstractions.Services;
using DotPilot.Ui.Views.Editor;
using DotPilot.Ui.Presenters;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.App;

public partial class Application : Avalonia.Application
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

        var paths = Services.GetRequiredService<IPaths>();
        paths.EnsureHomeExists();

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
