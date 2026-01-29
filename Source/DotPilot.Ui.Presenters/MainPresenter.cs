using System.ComponentModel;
using Avalonia.Input;
using Avalonia.Threading;
using AvaloniaEdit.Document;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions;
using DotPilot.Ui.Models;
using DotPilot.Ui.Models.Documents;
using DotPilot.Abstractions.Views;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Ui.Abstractions.Services;

namespace DotPilot.Ui.Presenters;

public class MainPresenter : IPresenter<IMainView, MainModel>
{
    private const double BaseFontSize = 14.0;

    private readonly ISolutionService _solutionService;
    private readonly IDocumentService _documentService;
    private readonly IBuildService _buildService;
    private readonly IDebugService _debugService;
    private readonly IBreakpointService _breakpointService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IRecentSolutionsService _recentSolutionsService;
    private readonly IWorkspaceStateService _workspaceStateService;
    private readonly INavigationHistoryService _navigationHistoryService;
    private readonly IMessenger _messenger;
    private readonly IDocumentDockService _dockService;
    private readonly IShortcutManager _shortcutManager;
    private readonly IPreferencesService _preferencesService;

    public IMainView View { get; }
    public MainModel Model { get; }
    IView IPresenter.View => View;

    private CodeEditorDocumentModel? _trackedDocument;
    private bool _isNavigating;

    public MainPresenter(
        IViewFactory viewFactory,
        ISolutionService solutionService,
        IDocumentService documentService,
        IBuildService buildService,
        IDebugService debugService,
        IBreakpointService breakpointService,
        IFileDialogService fileDialogService,
        IRecentSolutionsService recentSolutionsService,
        IWorkspaceStateService workspaceStateService,
        INavigationHistoryService navigationHistoryService,
        IMessenger messenger,
        IDocumentDockService dockService,
        IShortcutManager shortcutManager,
        IPreferencesService preferencesService)
    {
        _solutionService = solutionService;
        _documentService = documentService;
        _buildService = buildService;
        _debugService = debugService;
        _breakpointService = breakpointService;
        _fileDialogService = fileDialogService;
        _recentSolutionsService = recentSolutionsService;
        _workspaceStateService = workspaceStateService;
        _navigationHistoryService = navigationHistoryService;
        _messenger = messenger;
        _dockService = dockService;
        _shortcutManager = shortcutManager;
        _preferencesService = preferencesService;

        Model = new MainModel();
        View = viewFactory.Create<IMainView>();
        View.DataContext = Model;

        Model.Layout = _dockService.Layout;

        SubscribeToEvents();
        RegisterMessages();
        InitializeRecentSolutions();

        View.WindowOpened += OnWindowOpened;
        View.WindowClosing += OnWindowClosing;

        // Subscribe to view events
        View.OpenSolutionRequested += async (_, _) => await OpenSolutionAsync();
        View.OpenRecentSolutionRequested += async (_, filePath) => await OpenRecentSolutionAsync(filePath);
        View.SaveRequested += async (_, _) => await SaveAsync();
        View.SaveAllRequested += async (_, _) => await SaveAllAsync();
        View.CloseSolutionRequested += async (_, _) => await CloseSolutionAsync();
        View.ExitRequested += (_, _) => Exit();

        View.BuildSolutionRequested += async (_, _) => await BuildSolutionAsync();
        View.RebuildSolutionRequested += async (_, _) => await RebuildSolutionAsync();
        View.CleanSolutionRequested += async (_, _) => await CleanSolutionAsync();
        View.PublishSolutionRequested += async (_, _) => await PublishSolutionAsync();
        View.BuildProjectRequested += async (_, _) => await BuildProjectAsync();
        View.CancelBuildRequested += (_, _) => CancelBuild();

        View.StartDebuggingRequested += async (_, _) => await StartDebuggingAsync();
        View.StopDebuggingRequested += async (_, _) => await StopDebuggingAsync();
        View.PauseRequested += async (_, _) => await PauseAsync();
        View.ContinueRequested += async (_, _) => await ContinueAsync();
        View.StepOverRequested += async (_, _) => await StepOverAsync();
        View.StepIntoRequested += async (_, _) => await StepIntoAsync();
        View.StepOutRequested += async (_, _) => await StepOutAsync();
        View.ToggleBreakpointRequested += (_, _) => ToggleBreakpoint();

        View.ShowSolutionExplorerRequested += (_, _) => ShowSolutionExplorer();
        View.ShowErrorListRequested += (_, _) => ShowErrorList();
        View.ShowBuildOutputRequested += (_, _) => ShowBuildOutput();
        View.ShowDebugOutputRequested += (_, _) => ShowDebugOutput();
        View.ToggleThemeRequested += (_, _) => ToggleTheme();
        View.SetZoomRequested += (_, level) => SetZoom(level);

        View.NavigateBackRequested += async (_, _) => await NavigateBackAsync();
        View.NavigateForwardRequested += async (_, _) => await NavigateForwardAsync();
        View.KeyDown += OnViewKeyDown;

        SubscribeToShortcutManagerEvents();
    }

    private void SubscribeToShortcutManagerEvents()
    {
        _shortcutManager.BuildSolutionRequested += async (_, _) => await BuildSolutionAsync();
        _shortcutManager.BuildProjectRequested += async (_, _) => await BuildProjectAsync();
        _shortcutManager.StartDebuggingRequested += async (_, _) => await StartDebuggingAsync();
        _shortcutManager.StopDebuggingRequested += async (_, _) => await StopDebuggingAsync();
        _shortcutManager.StepOverRequested += async (_, _) => await StepOverAsync();
        _shortcutManager.StepIntoRequested += async (_, _) => await StepIntoAsync();
        _shortcutManager.StepOutRequested += async (_, _) => await StepOutAsync();
        _shortcutManager.SaveRequested += async (_, _) => await SaveAsync();
        _shortcutManager.SaveAllRequested += async (_, _) => await SaveAllAsync();
        _shortcutManager.ShowSolutionExplorerRequested += (_, _) => ShowSolutionExplorer();
        _shortcutManager.ShowErrorListRequested += (_, _) => ShowErrorList();
        _shortcutManager.ShowBuildOutputRequested += (_, _) => ShowBuildOutput();
        _shortcutManager.ZoomRequested += OnShortcutZoomRequested;
        _shortcutManager.ChordStateChanged += OnChordStateChanged;
        _shortcutManager.NavigateBackRequested += async (_, _) => await NavigateBackAsync();
        _shortcutManager.NavigateForwardRequested += async (_, _) => await NavigateForwardAsync();
    }

    private void OnViewKeyDown(object? sender, MainViewKeyEventArgs e)
    {
        if (_shortcutManager.ProcessKeyDown((Key)e.Key, (KeyModifiers)e.Modifiers, ShortcutContext.Global))
        {
            e.Handled = true;
        }
    }

    private void OnShortcutZoomRequested(object? sender, ZoomEventArgs e)
    {
        var newZoom = Math.Clamp(Model.ZoomLevel + e.Delta, 25, 250);
        SetZoom(newZoom);
    }

    private void OnChordStateChanged(object? sender, ChordStateChangedEventArgs e)
    {
        Model.ChordStatusText = e.State.IsWaitingForNextKey
            ? $"({e.State.PendingChord}) was pressed. Waiting for second key of chord..."
            : null;
    }

    private async void OnWindowOpened(object? sender, EventArgs e)
    {
        if (_preferencesService.LastLoadError is { } error)
        {
            await View.ShowFatalErrorAsync(error);
            Environment.Exit(1);
        }

        View.UpdateMenuGestures(_preferencesService.Current.KeyboardShortcuts);
        View.UpdateToolbarTooltips(_preferencesService.Current.KeyboardShortcuts);
    }

    private async void OnWindowClosing(object? sender, EventArgs e)
    {
        await _workspaceStateService.StopTrackingAsync();
    }

    private void InitializeRecentSolutions()
    {
        RefreshRecentSolutions();
        _messenger.Register<RecentSolutionsChangedMessage>(this, OnRecentSolutionsChanged, ThreadOption.UIThread);
    }

    private void OnRecentSolutionsChanged(RecentSolutionsChangedMessage _)
    {
        RefreshRecentSolutions();
    }

    private void RefreshRecentSolutions()
    {
        Model.RecentSolutions.Clear();
        foreach (var entry in _recentSolutionsService.RecentSolutions)
        {
            Model.RecentSolutions.Add(entry);
        }
    }

    private void SubscribeToEvents()
    {
        _messenger.Register<SolutionLoadedMessage>(this, OnSolutionOpened, ThreadOption.UIThread);
        _messenger.Register<SolutionClosedMessage>(this, OnSolutionClosed, ThreadOption.UIThread);
        _messenger.Register<BuildStartedMessage>(this, OnBuildStarted, ThreadOption.UIThread);
        _messenger.Register<BuildCompletedMessage>(this, OnBuildCompleted, ThreadOption.UIThread);
        _messenger.Register<DebugStateChangedMessage>(this, OnDebugStateChanged, ThreadOption.UIThread);
        _messenger.Register<ActiveDocumentChangedMessage>(this, OnActiveDocumentChanged, ThreadOption.UIThread);
        _messenger.Register<ToolDownloadProgressMessage>(this, OnToolDownloadProgress, ThreadOption.UIThread);

        Model.PropertyChanged += OnModelPropertyChanged;
    }

    private void OnModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Model.ZoomLevel))
        {
            ApplyZoomToAllDocuments();
        }
    }

    public IEnumerable<DocumentState> GetDocumentStates()
        => GetAllDocumentModels().Select(vm => new DocumentState(
            vm.FilePath,
            vm.CaretLine,
            vm.CaretColumn,
            vm.ScrollLine,
            vm.ScrollColumn));

    public IEnumerable<string> GetOpenWindows()
        => _dockService.GetOpenWindowNames();

    public ActiveItemState GetActiveItem()
    {
        var (filePath, windowName) = _dockService.GetActiveItem();
        return new ActiveItemState(filePath, windowName);
    }

    private void OnToolDownloadProgress(ToolDownloadProgressMessage msg)
    {
        if (msg.Message is not null)
        {
            Model.StatusText = msg.Message;
        }
    }

    private void RegisterMessages()
    {
        _messenger.Register<DocumentOpenedMessage>(this, OnDocumentOpenRequested);
        _messenger.Register<NavigateToLocationMessage>(this, OnNavigateToLocation);
        _messenger.Register<StatusBarUpdateMessage>(this, msg => Model.StatusText = msg.Text);
        _messenger.Register<OpenSolutionRequestedMessage>(this, OnOpenSolutionRequested);
        _messenger.Register<OpenRecentSolutionMessage>(this, OnOpenRecentSolutionRequested);
        _messenger.Register<ZoomRequestedMessage>(this, OnZoomRequested);
        _messenger.Register<CloseWindowRequestedMessage>(this, _ => View.Close());
    }

    private async void OnOpenRecentSolutionRequested(OpenRecentSolutionMessage message)
    {
        await OpenRecentSolutionAsync(message.FilePath);
    }

    private void OnSolutionOpened(SolutionLoadedMessage msg)
    {
        Model.Title = $"DotPilot - {msg.Solution.Name}";
        View.SetTitle(Model.Title);
        Model.StatusText = $"Opened {msg.Solution.Name}";
        Model.CanBuild = true;
        Model.CanBuildProject = _trackedDocument is not null;
        Model.AvailableConfigurations = msg.Solution.BuildTypes;
        Model.AvailablePlatforms = msg.Solution.Platforms;
        Model.SelectedConfiguration = Model.AvailableConfigurations.FirstOrDefault();
        Model.SelectedPlatform = Model.AvailablePlatforms.FirstOrDefault();
    }

    private void OnSolutionClosed(SolutionClosedMessage msg)
    {
        Model.Title = "DotPilot";
        View.SetTitle(Model.Title);
        Model.StatusText = "Ready";
        Model.CanBuild = false;
        Model.CanBuildProject = false;
        Model.AvailableConfigurations = [];
        Model.AvailablePlatforms = [];
        Model.SelectedConfiguration = null;
        Model.SelectedPlatform = null;
    }

    private void OnBuildStarted(BuildStartedMessage msg)
    {
        Model.IsBuildInProgress = true;
        Model.StatusText = msg.Command switch
        {
            "build --no-incremental" => "Rebuilding...",
            "clean" => "Cleaning...",
            "publish --no-build" => "Publishing...",
            _ => "Building..."
        };
    }

    private void OnBuildCompleted(BuildCompletedMessage msg)
    {
        Model.IsBuildInProgress = false;
        var operation = msg.Command switch
        {
            "build --no-incremental" => "Rebuild",
            "clean" => "Clean",
            "publish --no-build" => "Publish",
            _ => "Build"
        };
        Model.StatusText = msg.Result.Success
            ? $"{operation} succeeded ({msg.Result.Duration.TotalSeconds:F1}s)"
            : $"{operation} failed with {msg.Result.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error)} error(s)";
    }

    private void OnDebugStateChanged(DebugStateChangedMessage msg)
    {
        Model.DebugState = msg.NewState;
        UpdateCanExecute();
    }

    private void UpdateCanExecute()
    {
        Model.CanStop = Model.DebugState is DebugState.Running or DebugState.Paused;
        Model.CanStep = Model.DebugState == DebugState.Paused;
    }

    private void OnActiveDocumentChanged(ActiveDocumentChangedMessage _)
    {
        UpdateTrackedDocument();
    }

    private CodeEditorDocumentModel? GetActiveDocumentModel()
        => _dockService.GetActiveDocumentModel() as CodeEditorDocumentModel;

    private CodeEditorDocumentModel? GetDocumentModel(string filePath)
        => _dockService.GetDocumentModel(filePath) as CodeEditorDocumentModel;

    private IEnumerable<CodeEditorDocumentModel> GetAllDocumentModels()
        => _dockService.GetAllDocumentModels().OfType<CodeEditorDocumentModel>();

    private void UpdateTrackedDocument()
    {
        if (!_isNavigating && _trackedDocument?.FilePath is not null)
        {
            var entry = new NavigationHistoryEntry(_trackedDocument.FilePath, _trackedDocument.CaretLine, _trackedDocument.CaretColumn);
            _navigationHistoryService.RecordNavigation(entry);
        }

        if (_trackedDocument is not null)
        {
            _trackedDocument.PropertyChanged -= OnTrackedDocumentPropertyChanged;
        }

        _trackedDocument = GetActiveDocumentModel();

        if (_trackedDocument is not null)
        {
            _trackedDocument.PropertyChanged += OnTrackedDocumentPropertyChanged;
            Model.CursorLine = _trackedDocument.CaretLine;
            Model.CursorColumn = _trackedDocument.CaretColumn;
            Model.ShowCursorPosition = true;
        }
        else
        {
            Model.ShowCursorPosition = false;
        }

        Model.CanBuildProject = _trackedDocument is not null;
    }

    private void OnTrackedDocumentPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CodeEditorDocumentModel.CaretLine))
        {
            Model.CursorLine = _trackedDocument!.CaretLine;
        }
        else if (e.PropertyName == nameof(CodeEditorDocumentModel.CaretColumn))
        {
            Model.CursorColumn = _trackedDocument!.CaretColumn;
        }
    }

    private async void OnDocumentOpenRequested(DocumentOpenedMessage message)
    {
        var current = GetCurrentNavigationEntry();
        if (current is not null)
        {
            _navigationHistoryService.RecordNavigation(current);
        }
        _isNavigating = true;
        try
        {
            await OpenDocumentAsync(message.FilePath);
        }
        finally
        {
            _isNavigating = false;
        }
    }

    private async void OnNavigateToLocation(NavigateToLocationMessage message)
    {
        var current = GetCurrentNavigationEntry();
        if (current is not null)
        {
            _navigationHistoryService.RecordNavigation(current);
        }
        _isNavigating = true;
        try
        {
            await NavigateToLocationAsync(message.Location);
        }
        finally
        {
            _isNavigating = false;
        }
    }

    private NavigationHistoryEntry? GetCurrentNavigationEntry()
    {
        var activeDoc = GetActiveDocumentModel();
        if (activeDoc?.FilePath is null) return null;
        return new NavigationHistoryEntry(activeDoc.FilePath, activeDoc.CaretLine, activeDoc.CaretColumn);
    }

    private async void OnOpenSolutionRequested(OpenSolutionRequestedMessage message)
    {
        await OpenSolutionAsync();
    }

    private void OnZoomRequested(ZoomRequestedMessage message)
    {
        var newZoom = Model.ZoomLevel + message.Delta;
        Model.ZoomLevel = Math.Clamp(newZoom, 25, 250);
    }

    private async Task NavigateToLocationAsync(Location location)
    {
        await OpenDocumentAsync(location.FilePath, location);
    }

    public async Task<CodeEditorDocumentModel?> OpenDocumentAsync(string filePath, Location? location = null)
    {
        var existing = GetDocumentModel(filePath);
        if (existing is not null)
        {
            _dockService.OpenDocument(existing);
            if (location is not null)
            {
                existing.NavigateTo = new TextLocation(location.StartLine, location.StartColumn);
            }
            return existing;
        }

        await _documentService.OpenDocumentAsync(filePath);
        var content = await File.ReadAllTextAsync(filePath);
        var model = new CodeEditorDocumentModel(filePath, content);
        model.FontSize = BaseFontSize * Model.ZoomLevel / 100.0;
        if (location is not null)
        {
            model.NavigateTo = new TextLocation(location.StartLine, location.StartColumn);
        }

        _dockService.OpenDocument(model);
        return model;
    }

    public async Task OpenSolutionAsync()
    {
        var filePath = await _fileDialogService.OpenSolutionFileAsync();
        if (filePath is null)
            return;

        await OpenSolutionByPathAsync(filePath);
    }

    public async Task OpenRecentSolutionAsync(string filePath)
    {
        if (!File.Exists(filePath))
        {
            Model.StatusText = $"Solution not found: {filePath}";
            _recentSolutionsService.Remove(filePath);
            return;
        }

        await OpenSolutionByPathAsync(filePath);
    }

    private async Task OpenSolutionByPathAsync(string filePath)
    {
        Model.StatusText = "Opening solution...";
        await Task.Run(() => _solutionService.OpenSolutionAsync(filePath));
        _recentSolutionsService.AddRecent(filePath);

        var state = await _workspaceStateService.LoadStateAsync(filePath);

        if ((state.OpenDocuments.Count > 0 || state.OpenWindows.Count > 0) &&
            !state.OpenWindows.Contains("welcome"))
        {
            _dockService.CloseWindow("welcome");
        }

        foreach (var docState in state.OpenDocuments)
        {
            var vm = await OpenDocumentAsync(docState.FilePath);
            if (vm is not null)
            {
                vm.CaretLine = docState.CaretLine;
                vm.CaretColumn = docState.CaretColumn;
                vm.ScrollLine = docState.ScrollLine;
                vm.ScrollColumn = docState.ScrollColumn;
            }
        }

        foreach (var windowName in state.OpenWindows)
            _dockService.OpenWindow(windowName);

        var solutionDir = Path.GetDirectoryName(Path.GetFullPath(filePath))!;
        if (state.ActiveItem is not null)
            _dockService.SetActiveItem(state.ActiveItem, solutionDir);

        _workspaceStateService.StartTracking(filePath, GetDocumentStates, GetOpenWindows, GetActiveItem);
    }

    public async Task CloseSolutionAsync()
    {
        await _workspaceStateService.StopTrackingAsync();
        await _solutionService.CloseSolutionAsync();
        _dockService.CloseAllDocuments();
    }

    public async Task SaveAsync()
    {
        if (_documentService.ActiveDocument is null) return;

        var filePath = _documentService.ActiveDocument.FilePath;
        var model = GetActiveDocumentModel();
        if (model is null) return;

        await _documentService.SaveDocumentAsync(filePath, model.Document.Text);
        model.IsDirty = false;
        Model.StatusText = $"Saved {_documentService.ActiveDocument.Name}";
    }

    public async Task SaveAllAsync()
    {
        await SaveAllDirtyDocumentsAsync();
        Model.StatusText = "All files saved";
    }

    public async Task BuildSolutionAsync()
    {
        if (!Model.CanBuild) return;
        await SaveAllDirtyDocumentsAsync();
        await _buildService.BuildSolutionAsync(Model.SelectedConfiguration, Model.SelectedPlatform);
    }

    public async Task RebuildSolutionAsync()
    {
        if (!Model.CanBuild) return;
        await SaveAllDirtyDocumentsAsync();
        await _buildService.RebuildSolutionAsync(Model.SelectedConfiguration, Model.SelectedPlatform);
    }

    private async Task SaveAllDirtyDocumentsAsync()
    {
        var dirtyDocuments = GetAllDocumentModels().Where(d => d.IsDirty).ToList();

        await _documentService.SaveAllDocumentsAsync(
            filePath => GetDocumentModel(filePath)?.Document.Text,
            filePath => GetDocumentModel(filePath)?.IsDirty ?? false);

        foreach (var doc in dirtyDocuments)
        {
            doc.IsDirty = false;
        }
    }

    public async Task CleanSolutionAsync()
    {
        if (!Model.CanBuild) return;
        await _buildService.CleanSolutionAsync(Model.SelectedConfiguration, Model.SelectedPlatform);
    }

    public async Task PublishSolutionAsync()
    {
        if (!Model.CanBuild) return;
        await SaveAllDirtyDocumentsAsync();
        await _buildService.PublishSolutionAsync(Model.SelectedConfiguration, Model.SelectedPlatform);
    }

    public async Task BuildProjectAsync()
    {
        if (!Model.CanBuildProject) return;
        var filePath = _trackedDocument?.FilePath;
        if (filePath is null) return;

        var project = FindProjectContainingFile(filePath);
        if (project is null) return;

        await SaveAllDirtyDocumentsAsync();
        await _buildService.BuildProjectAsync(project.FilePath, Model.SelectedConfiguration, Model.SelectedPlatform);
    }

    private ProjectInfo? FindProjectContainingFile(string filePath)
    {
        if (_solutionService.CurrentSolution is null) return null;

        foreach (var project in _solutionService.CurrentSolution.Projects)
        {
            if (project.Documents.Any(d => string.Equals(d.FilePath, filePath, StringComparison.OrdinalIgnoreCase)))
                return project;
        }

        foreach (var folder in _solutionService.CurrentSolution.Folders)
        {
            var found = FindProjectContainingFileInFolder(folder, filePath);
            if (found is not null) return found;
        }

        return null;
    }

    private static ProjectInfo? FindProjectContainingFileInFolder(SolutionFolder folder, string filePath)
    {
        foreach (var project in folder.Projects)
        {
            if (project.Documents.Any(d => string.Equals(d.FilePath, filePath, StringComparison.OrdinalIgnoreCase)))
                return project;
        }

        foreach (var subFolder in folder.SubFolders)
        {
            var found = FindProjectContainingFileInFolder(subFolder, filePath);
            if (found is not null) return found;
        }

        return null;
    }

    public void CancelBuild()
    {
        if (!Model.IsBuildInProgress) return;
        _buildService.CancelBuild();
        Model.StatusText = "Build cancelled";
    }

    public async Task StartDebuggingAsync()
    {
        if (!Model.CanBuild) return;

        if (_debugService.State == DebugState.Running)
        {
            await PauseAsync();
            return;
        }

        if (_debugService.State == DebugState.Paused)
        {
            await ContinueAsync();
            return;
        }

        if (_solutionService.CurrentSolution is null)
        {
            Model.StatusText = "No solution loaded";
            return;
        }

        var project = _solutionService.CurrentSolution.Projects
            .FirstOrDefault(p => p.Kind is ProjectKind.Console or ProjectKind.WinExe or ProjectKind.WebApplication);

        if (project is null)
        {
            Model.StatusText = "No runnable project found";
            return;
        }

        var outputPath = Path.Combine(
            Path.GetDirectoryName(project.FilePath)!,
            "bin", Model.SelectedConfiguration ?? "Debug", "net10.0",
            $"{project.Name}.dll");

        var config = new DebugConfiguration(
            Name: project.Name,
            Program: outputPath,
            WorkingDirectory: Path.GetDirectoryName(project.FilePath)!,
            Arguments: [],
            EnvironmentVariables: new Dictionary<string, string>());

        try
        {
            await _debugService.StartDebuggingAsync(config);
        }
        catch (Exception ex)
        {
            _messenger.Send(new StatusBarUpdateMessage(ex.Message, StatusBarSeverity.Error));
        }
    }

    public async Task StopDebuggingAsync()
    {
        if (!Model.CanStop) return;
        try
        {
            await _debugService.StopDebuggingAsync();
        }
        catch (Exception ex)
        {
            _messenger.Send(new StatusBarUpdateMessage(ex.Message, StatusBarSeverity.Error));
        }
    }

    public async Task PauseAsync()
    {
        try
        {
            await _debugService.PauseAsync();
        }
        catch (Exception ex)
        {
            _messenger.Send(new StatusBarUpdateMessage(ex.Message, StatusBarSeverity.Error));
        }
    }

    public async Task ContinueAsync()
    {
        try
        {
            await _debugService.ContinueAsync();
        }
        catch (Exception ex)
        {
            _messenger.Send(new StatusBarUpdateMessage(ex.Message, StatusBarSeverity.Error));
        }
    }

    public async Task StepOverAsync()
    {
        if (!Model.CanStep) return;
        try
        {
            await _debugService.StepOverAsync();
        }
        catch (Exception ex)
        {
            _messenger.Send(new StatusBarUpdateMessage(ex.Message, StatusBarSeverity.Error));
        }
    }

    public async Task StepIntoAsync()
    {
        if (!Model.CanStep) return;
        try
        {
            await _debugService.StepIntoAsync();
        }
        catch (Exception ex)
        {
            _messenger.Send(new StatusBarUpdateMessage(ex.Message, StatusBarSeverity.Error));
        }
    }

    public async Task StepOutAsync()
    {
        if (!Model.CanStep) return;
        try
        {
            await _debugService.StepOutAsync();
        }
        catch (Exception ex)
        {
            _messenger.Send(new StatusBarUpdateMessage(ex.Message, StatusBarSeverity.Error));
        }
    }

    public void ToggleBreakpoint()
    {
        if (_trackedDocument is null) return;
        _breakpointService.ToggleBreakpoint(_trackedDocument.FilePath, _trackedDocument.CaretLine);
    }

    public void ToggleTheme()
    {
        Model.IsDarkTheme = !Model.IsDarkTheme;
    }

    public void ShowSolutionExplorer()
    {
        _dockService.ActivateDockable("SolutionExplorer");
    }

    public void ShowErrorList()
    {
        _dockService.ActivateDockable("ErrorList");
    }

    public void ShowBuildOutput()
    {
        _dockService.ActivateDockable("BuildOutput");
    }

    public void ShowDebugOutput()
    {
        _dockService.ActivateDockable("DebugOutput");
    }

    public void Exit()
    {
        _messenger.Send(new CloseWindowRequestedMessage());
    }

    private void ApplyZoomToAllDocuments()
    {
        var fontSize = BaseFontSize * Model.ZoomLevel / 100.0;
        foreach (var doc in GetAllDocumentModels())
        {
            doc.FontSize = fontSize;
        }
    }

    public void SetZoom(int level)
    {
        Model.ZoomLevel = level;
    }

    public async Task NavigateBackAsync()
    {
        var current = GetCurrentNavigationEntry();
        if (current is null) return;

        var target = _navigationHistoryService.GoBack(current);
        if (target is not null)
        {
            _isNavigating = true;
            try
            {
                await NavigateToEntryAsync(target);
            }
            finally
            {
                _isNavigating = false;
            }
        }
    }

    public bool CanNavigateBack() => _navigationHistoryService.CanGoBack;

    public async Task NavigateForwardAsync()
    {
        var current = GetCurrentNavigationEntry();
        if (current is null) return;

        var target = _navigationHistoryService.GoForward(current);
        if (target is not null)
        {
            _isNavigating = true;
            try
            {
                await NavigateToEntryAsync(target);
            }
            finally
            {
                _isNavigating = false;
            }
        }
    }

    public bool CanNavigateForward() => _navigationHistoryService.CanGoForward;

    private async Task NavigateToEntryAsync(NavigationHistoryEntry entry)
    {
        var location = new Location(entry.FilePath, entry.Line, entry.Column, entry.Line, entry.Column);
        await NavigateToLocationAsync(location);
    }

    public void UpdateChordStatus(string? text)
    {
        Model.ChordStatusText = text;
    }
}
