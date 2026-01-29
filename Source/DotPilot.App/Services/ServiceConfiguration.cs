using System.IO.Abstractions;
using DotPilot.Infrastructure.Build;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Threading;
using DotPilot.Ui.Models;
using DotPilot.Abstractions.Views;
using DotPilot.Abstractions.Services;
using DotPilot.Core;
using DotPilot.Core.Messaging;
using DotPilot.Core.Services;
using DotPilot.Infrastructure.Debugger;
using DotPilot.Ui.Abstractions.Services;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Views.Editor;
using DotPilot.Infrastructure.LanguageServices;
using DotPilot.Ui.Presenters;
using DotPilot.Ui.Views;
using DotPilot.Ui.Views.Dock;
using DotPilot.Ui.Views.Documents;
using DotPilot.Ui.Views.Factories;
using DotPilot.Ui.Views.Threading;
using DotPilot.Ui.Views.Tools;
using DotPilot.Infrastructure.Workspace;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DotPilot.App.Services;

public static class ServiceConfiguration
{
    public static void ConfigureServices(IServiceCollection services)
    {
        ConfigureLogging(services);
        ConfigureCoreServices(services);
        ConfigureInfrastructureServices(services);
        ConfigureDockServices(services);
        ConfigureMvpInfrastructure(services);
        ConfigureMvpViews(services);
        ConfigureMvpPresenters(services);
    }

    private static void ConfigureLogging(IServiceCollection services)
    {
        services.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Debug);
            builder.AddDebug();
        });
    }

    private static void ConfigureCoreServices(IServiceCollection services)
    {
        services.AddSingleton<IDispatcher>(AvaloniaDispatcher.Instance);
        services.AddSingleton<IMessenger>(sp => new Messenger(sp.GetRequiredService<IDispatcher>()));
        services.AddSingleton<IPreferencesService, PreferencesService>();
        services.AddSingleton<IRecentSolutionsService, RecentSolutionsService>();
        services.AddSingleton<IWorkspaceStateService, WorkspaceStateService>();
        services.AddSingleton<IShortcutManager, ShortcutManager>();
        services.AddSingleton<INavigationHistoryService, NavigationHistoryService>();
        services.AddSingleton<IFileDialogService, FileDialogService>();
        services.AddSingleton<IFileSystem, FileSystem>();
        services.AddSingleton<IPaths, Paths>();
        services.AddSingleton<AppModel>();
    }

    private static void ConfigureInfrastructureServices(IServiceCollection services)
    {
        services.AddSingleton<WorkspaceManager>();
        services.AddSingleton<IWorkspaceManager>(sp => sp.GetRequiredService<WorkspaceManager>());
        services.AddSingleton<ISolutionService>(sp => sp.GetRequiredService<SolutionService>());
        services.AddSingleton<SolutionService>();
        services.AddSingleton<IDocumentService, DocumentService>();
        services.AddSingleton<IProcessRunner, ProcessRunner>();
        services.AddSingleton<IBuildService, BuildService>();
        services.AddSingleton<IDiagnosticsService, DiagnosticsService>();
        services.AddSingleton<ICompletionService, CompletionService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IToolDownloadService, ToolDownloadService>();
        services.AddSingleton<IDapClientFactory, DapClientFactory>();
        services.AddSingleton<IDebugService, DebugService>();
        services.AddSingleton<IBreakpointService, BreakpointService>();

        // Roslyn background work service
        services.AddSingleton<IRoslynBackgroundWorkService, RoslynBackgroundWorkService>();

        // Editor factory
        services.AddSingleton<ICodeEditorFactory, CodeEditorFactory>();
    }

    private static void ConfigureDockServices(IServiceCollection services)
    {
        services.AddSingleton<DotPilotDockFactory>(sp =>
        {
            var factory = new DotPilotDockFactory(
                sp,
                sp.GetRequiredService<IDocumentService>(),
                sp.GetRequiredService<IMessenger>(),
                sp.GetRequiredService<IRecentSolutionsService>());
            var layout = factory.CreateLayout();
            factory.InitLayout(layout);
            return factory;
        });
        services.AddSingleton<IDocumentDockService>(sp => sp.GetRequiredService<DotPilotDockFactory>());
    }

    private static void ConfigureMvpInfrastructure(IServiceCollection services)
    {
        services.AddSingleton<IViewFactory, AvaloniaViewFactory>();
        services.AddSingleton<IPresenterFactory, PresenterFactory>();
        services.AddSingleton<IDockView, AvaloniaDockView>();
    }

    private static void ConfigureMvpViews(IServiceCollection services)
    {
        services.AddTransient<ICallStackView, CallStackView>();
        services.AddTransient<IEditorView, EditorView>();
        services.AddTransient<IErrorListView, ErrorListView>();
        services.AddTransient<ILocalsView, LocalsView>();
        services.AddTransient<IMainView, MainView>();
        services.AddTransient<IOutputView, OutputView>();
        services.AddTransient<ISolutionExplorerView, SolutionExplorerView>();
    }

    private static void ConfigureMvpPresenters(IServiceCollection services)
    {
        // Tool presenters are singletons because the dock needs the same instance
        services.AddSingleton<CallStackPresenter>();
        services.AddSingleton<ErrorListPresenter>();
        services.AddSingleton<LocalsPresenter>();
        services.AddSingleton<BuildOutputPresenter>();
        services.AddSingleton<DebugOutputPresenter>();
        services.AddSingleton<SolutionExplorerPresenter>();
        services.AddSingleton<MainPresenter>();
    }
}
