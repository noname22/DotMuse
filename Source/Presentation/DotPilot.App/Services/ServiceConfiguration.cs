using DotPilot.Build;
using DotPilot.Core.Abstractions.Mvp;
using DotPilot.Core.Abstractions.Mvp.Models;
using DotPilot.Core.Abstractions.Mvp.Views;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Core.Services;
using DotPilot.Debugger;
using DotPilot.Editor;
using DotPilot.LanguageServices;
using DotPilot.LanguageServices.Queue;
using DotPilot.ViewModels;
using DotPilot.ViewModels.Dock;
using DotPilot.ViewModels.Presenters;
using DotPilot.ViewModels.Tools;
using DotPilot.Views;
using DotPilot.Views.Documents;
using DotPilot.Views.Mvp;
using DotPilot.Views.Tools;
using DotPilot.Workspace;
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
        ConfigureViewModels(services);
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
        services.AddSingleton<IMessenger>(_ => Messenger.Default);
        services.AddSingleton<IPreferencesService, PreferencesService>();
        services.AddSingleton<IRecentSolutionsService, RecentSolutionsService>();
        services.AddSingleton<IWorkspaceStateService, WorkspaceStateService>();
        services.AddSingleton<IShortcutManager, ShortcutManager>();
        services.AddSingleton<INavigationHistoryService, NavigationHistoryService>();
        services.AddSingleton<IFileDialogService, FileDialogService>();
        services.AddSingleton<IFileSystemService, FileSystemService>();
        services.AddSingleton<AppModel>();
    }

    private static void ConfigureInfrastructureServices(IServiceCollection services)
    {
        services.AddSingleton<WorkspaceManager>();
        services.AddSingleton<ISolutionService>(sp => sp.GetRequiredService<SolutionService>());
        services.AddSingleton<SolutionService>();
        services.AddSingleton<IDocumentService, DocumentService>();
        services.AddSingleton<IBuildService, BuildService>();
        services.AddSingleton<IDiagnosticsService, DiagnosticsService>();
        services.AddSingleton<ICompletionService, CompletionService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IToolDownloadService, ToolDownloadService>();
        services.AddSingleton<IDebugService, DebugService>();
        services.AddSingleton<IBreakpointService, BreakpointService>();

        // Roslyn background work service
        services.AddSingleton<IRoslynBackgroundWorkService, RoslynBackgroundWorkService>();

        // Editor factory
        services.AddSingleton<ICodeEditorFactory, CodeEditorFactory>();
    }

    private static void ConfigureViewModels(IServiceCollection services)
    {
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<DotPilotDockFactory>();

        services.AddTransient<SolutionExplorerToolViewModel>();
        services.AddTransient<ErrorListToolViewModel>();
        services.AddTransient<BuildOutputToolViewModel>();
        services.AddTransient<DebugOutputToolViewModel>();
        services.AddTransient<DebugToolViewModel>();
        services.AddTransient<CallStackToolViewModel>();
        services.AddTransient<LocalsToolViewModel>();
        services.AddTransient<WelcomeDocumentViewModel>();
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
        services.AddTransient<IMainView, MainWindow>();
        services.AddTransient<IOutputView, OutputView>();
        services.AddTransient<ISolutionExplorerView, SolutionExplorerView>();
    }

    private static void ConfigureMvpPresenters(IServiceCollection services)
    {
        services.AddTransient<CallStackPresenter>();
        services.AddTransient<ErrorListPresenter>();
        services.AddTransient<LocalsPresenter>();
        services.AddTransient<BuildOutputPresenter>();
        services.AddTransient<DebugOutputPresenter>();
        services.AddTransient<MainPresenter>();
        services.AddTransient<SolutionExplorerPresenter>();
    }
}
