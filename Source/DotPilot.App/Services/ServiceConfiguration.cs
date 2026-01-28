using Avalonia.Controls;
using DotPilot.Infrastructure.Build;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Threading;
using DotPilot.Ui.Models;
using DotPilot.Abstractions.Views;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Core.Services;
using DotPilot.Infrastructure.Debugger;
using DotPilot.Ui.Abstractions.Services;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Views.Editor;
using DotPilot.Infrastructure.LanguageServices;
using DotPilot.Infrastructure.LanguageServices.Queue;
using DotPilot.Ui.Presenters;
using DotPilot.Ui.Presenters.Dock;
using DotPilot.Ui.Presenters.Presenters;
using DotPilot.Ui.Presenters.Services;
using DotPilot.Ui.Views;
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
        services.AddSingleton<IDispatcher>(AvaloniaDispatcher.Instance);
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
        services.AddSingleton<DocumentViewFactory>(CreateDocumentView);
        services.AddSingleton<DotPilotDockFactory>();
        services.AddTransient<WelcomeDocumentViewModel>();
    }

    private static Control? CreateDocumentView(object viewModel)
    {
        Control? view = viewModel switch
        {
            CodeEditorDocumentViewModel => new CodeEditorDocumentView(),
            WelcomeDocumentViewModel => new WelcomeDocumentView(),
            _ => null
        };

        if (view is not null)
        {
            view.DataContext = viewModel;
        }

        return view;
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
