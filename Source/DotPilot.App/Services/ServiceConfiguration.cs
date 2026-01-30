using System.IO.Abstractions;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Messaging;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Threading;
using DotPilot.Abstractions.Views;
using DotPilot.Services.Debugging;
using DotPilot.Services;
using DotPilot.Models;
using DotPilot.Presenters;
using DotPilot.Abstractions.Views.Factories;
using DotPilot.Views;
using DotPilot.Views.Factories;
using DotPilot.Views.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DotPilot.App.Services;

internal static class ServiceConfiguration
{
    public static void ConfigureServices(IServiceCollection services)
    {
        ConfigureLogging(services);
        ConfigureCoreServices(services);
        ConfigureInfrastructureServices(services);
        ConfigureDockServices(services);
        ConfigureMvpInfrastructure(services);
        ConfigureMvpModels(services);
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
        services.AddSingleton<IPathService, PathService>();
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
        services.AddSingleton<DocumentDockFactory>(sp =>
        {
            // Get views directly from DI
            var solutionExplorerView = sp.GetRequiredService<ISolutionExplorerView>();
            var errorListView = sp.GetRequiredService<IErrorListView>();
            var buildOutputView = sp.GetRequiredKeyedService<IOutputView>("BuildOutput");
            var debugOutputView = sp.GetRequiredKeyedService<IOutputView>("DebugOutput");
            var callStackView = sp.GetRequiredService<ICallStackView>();
            var localsView = sp.GetRequiredService<ILocalsView>();

            // Ensure presenters are resolved to wire up event handlers
            _ = sp.GetRequiredService<SolutionExplorerPresenter>();
            _ = sp.GetRequiredService<ErrorListPresenter>();
            _ = sp.GetRequiredService<BuildOutputPresenter>();
            _ = sp.GetRequiredService<DebugOutputPresenter>();
            _ = sp.GetRequiredService<CallStackPresenter>();
            _ = sp.GetRequiredService<LocalsPresenter>();

            var factory = new DocumentDockFactory(
                solutionExplorerView,
                errorListView,
                buildOutputView,
                debugOutputView,
                callStackView,
                localsView,
                sp.GetRequiredService<IDocumentService>(),
                sp.GetRequiredService<IMessenger>(),
                sp.GetRequiredService<IRecentSolutionsService>(),
                sp.GetRequiredService<ICodeEditorFactory>(),
                sp.GetRequiredService<WorkspaceManager>(),
                sp.GetRequiredService<IBreakpointService>(),
                sp.GetRequiredService<IRoslynBackgroundWorkService>(),
                sp.GetRequiredService<IDebugService>(),
                sp.GetRequiredService<IDiagnosticsService>());
            var layout = factory.CreateLayout();
            factory.InitLayout(layout);
            return factory;
        });
        services.AddSingleton<IDocumentDockFactory>(sp => sp.GetRequiredService<DocumentDockFactory>());
    }

    private static void ConfigureMvpInfrastructure(IServiceCollection services)
    {
        services.AddSingleton<IDockView, AvaloniaDockView>();
    }

    private static void ConfigureMvpModels(IServiceCollection services)
    {
        services.AddTransient<OutputModel>();
        services.AddTransient<MainModel>();
        services.AddTransient<SolutionExplorerModel>();
        services.AddTransient<CallStackModel>();
        services.AddTransient<LocalsModel>();
        services.AddTransient<ErrorListModel>();
    }

    private static void ConfigureMvpViews(IServiceCollection services)
    {
        // Static tool views are singletons
        services.AddSingleton<ICallStackView, CallStackView>();
        services.AddSingleton<IErrorListView, ErrorListView>();
        services.AddSingleton<ILocalsView, LocalsView>();
        services.AddSingleton<IMainView, MainView>();
        services.AddSingleton<ISolutionExplorerView, SolutionExplorerView>();

        // Two instances of OutputView with different keys
        services.AddKeyedSingleton<IOutputView, OutputView>("BuildOutput");
        services.AddKeyedSingleton<IOutputView, OutputView>("DebugOutput");

        // EditorView stays transient (created per document)
        services.AddTransient<IEditorView, EditorView>();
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
