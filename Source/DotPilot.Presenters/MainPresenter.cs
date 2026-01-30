using System.ComponentModel;
using Avalonia.Input;
using Avalonia.Threading;
using AvaloniaEdit.Document;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Views;
using DotPilot.Abstractions.Views.Factories;
using DotPilot.Abstractions.Messaging;
using DotPilot.Models;

namespace DotPilot.Presenters;

public class MainPresenter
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
    private readonly IDocumentDockFactory _dockService;
    private readonly IShortcutManager _shortcutManager;
    private readonly IPreferencesService _preferencesService;
    private readonly IMainView _view;
    private readonly MainModel _model;

    private CodeEditorDocumentModel? _trackedDocument;
    private bool _isNavigating;

    public MainPresenter(
        IMainView view,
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
        IDocumentDockFactory dockService,
        IShortcutManager shortcutManager,
        IPreferencesService preferencesService,
        MainModel model)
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

        _model = model;
        _view = view;
        _view.DataContext = _model;

        _model.Layout = _dockService.Layout;

        SubscribeToEvents();
        RegisterMessages();
        InitializeRecentSolutions();

        _view.WindowOpened += OnWindowOpened;
        _view.WindowClosing += OnWindowClosing;

        // Subscribe to view events
        _view.OpenSolutionRequested += async (_, _) => await OpenSolutionAsync();
        _view.OpenRecentSolutionRequested += async (_, filePath) => await OpenRecentSolutionAsync(filePath);
        _view.SaveRequested += async (_, _) => await SaveAsync();
        _view.SaveAllRequested += async (_, _) => await SaveAllAsync();
        _view.CloseSolutionRequested += async (_, _) => await CloseSolutionAsync();
        _view.ExitRequested += (_, _) => Exit();

        _view.BuildSolutionRequested += async (_, _) => await BuildSolutionAsync();
        _view.RebuildSolutionRequested += async (_, _) => await RebuildSolutionAsync();
        _view.CleanSolutionRequested += async (_, _) => await CleanSolutionAsync();
        _view.PublishSolutionRequested += async (_, _) => await PublishSolutionAsync();
        _view.BuildProjectRequested += async (_, _) => await BuildProjectAsync();
        _view.CancelBuildRequested += (_, _) => CancelBuild();

        _view.StartDebuggingRequested += async (_, _) => await StartDebuggingAsync();
        _view.StopDebuggingRequested += async (_, _) => await StopDebuggingAsync();
        _view.PauseRequested += async (_, _) => await PauseAsync();
        _view.ContinueRequested += async (_, _) => await ContinueAsync();
        _view.StepOverRequested += async (_, _) => await StepOverAsync();
        _view.StepIntoRequested += async (_, _) => await StepIntoAsync();
        _view.StepOutRequested += async (_, _) => await StepOutAsync();
        _view.ToggleBreakpointRequested += (_, _) => ToggleBreakpoint();

        _view.ShowSolutionExplorerRequested += (_, _) => ShowSolutionExplorer();
        _view.ShowErrorListRequested += (_, _) => ShowErrorList();
        _view.ShowBuildOutputRequested += (_, _) => ShowBuildOutput();
        _view.ShowDebugOutputRequested += (_, _) => ShowDebugOutput();
        _view.ToggleThemeRequested += (_, _) => ToggleTheme();
        _view.SetZoomRequested += (_, level) => SetZoom(level);

        _view.NavigateBackRequested += async (_, _) => await NavigateBackAsync();
        _view.NavigateForwardRequested += async (_, _) => await NavigateForwardAsync();
        _view.KeyDown += OnViewKeyDown;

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

    private void OnViewKeyDown(object? sender, KeyEventArgs e)
    {
        if (_shortcutManager.ProcessKeyDown(e.Key, e.KeyModifiers, ShortcutContext.Global))
        {
            e.Handled = true;
        }
    }

    private void OnShortcutZoomRequested(object? sender, ZoomEventArgs e)
    {
        var newZoom = Math.Clamp(_model.ZoomLevel + e.Delta, 25, 250);
        SetZoom(newZoom);
    }

    private void OnChordStateChanged(object? sender, ChordStateChangedEventArgs e)
    {
        _model.ChordStatusText = e.State.IsWaitingForNextKey
            ? $"({e.State.PendingChord}) was pressed. Waiting for second key of chord..."
            : null;
    }

    private async void OnWindowOpened(object? sender, EventArgs e)
    {
        if (_preferencesService.LastLoadError is { } error)
        {
            await _view.ShowFatalErrorAsync(error);
            Environment.Exit(1);
        }

        _view.UpdateMenuGestures(_preferencesService.Current.KeyboardShortcuts);
        _view.UpdateToolbarTooltips(_preferencesService.Current.KeyboardShortcuts);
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
        _model.RecentSolutions.Clear();
        foreach (var entry in _recentSolutionsService.RecentSolutions)
        {
            _model.RecentSolutions.Add(entry);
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

        _model.PropertyChanged += OnModelPropertyChanged;
    }

    private void OnModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainModel.ZoomLevel))
        {
            ApplyZoomToAllDocuments();
        }
        else if (e.PropertyName == nameof(MainModel.CanBuild))
        {
            UpdateCanBuildProject();
        }
    }

    private void UpdateCanBuildProject() => _model.CanBuildProject = _trackedDocument is not null && _model.CanBuild;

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
            _model.StatusText = msg.Message;
        }
    }

    private void RegisterMessages()
    {
        _messenger.Register<DocumentOpenedMessage>(this, OnDocumentOpenRequested);
        _messenger.Register<NavigateToLocationMessage>(this, OnNavigateToLocation);
        _messenger.Register<StatusBarUpdateMessage>(this, msg => _model.StatusText = msg.Text);
        _messenger.Register<OpenSolutionRequestedMessage>(this, OnOpenSolutionRequested);
        _messenger.Register<OpenRecentSolutionMessage>(this, OnOpenRecentSolutionRequested);
        _messenger.Register<ZoomRequestedMessage>(this, OnZoomRequested);
        _messenger.Register<CloseWindowRequestedMessage>(this, _ => _view.Close());
    }

    private async void OnOpenRecentSolutionRequested(OpenRecentSolutionMessage message)
    {
        await OpenRecentSolutionAsync(message.FilePath);
    }

    private void OnSolutionOpened(SolutionLoadedMessage msg)
    {
        _model.Title = $"DotPilot - {msg.Solution.Name}";
        _view.SetTitle(_model.Title);
        _model.StatusText = $"Opened {msg.Solution.Name}";
        _model.CanBuild = true;
        UpdateCanBuildProject();
        _model.AvailableConfigurations = msg.Solution.BuildTypes;
        _model.AvailablePlatforms = msg.Solution.Platforms;
        _model.SelectedConfiguration = _model.AvailableConfigurations.FirstOrDefault();
        _model.SelectedPlatform = _model.AvailablePlatforms.FirstOrDefault();
    }

    private void OnSolutionClosed(SolutionClosedMessage msg)
    {
        _model.Title = "DotPilot";
        _view.SetTitle(_model.Title);
        _model.StatusText = "Ready";
        _model.CanBuild = false;
        UpdateCanBuildProject();
        _model.AvailableConfigurations = [];
        _model.AvailablePlatforms = [];
        _model.SelectedConfiguration = null;
        _model.SelectedPlatform = null;
    }

    private void OnBuildStarted(BuildStartedMessage msg)
    {
        _model.IsBuildInProgress = true;
        _model.StatusText = msg.Command switch
        {
            "build --no-incremental" => "Rebuilding...",
            "clean" => "Cleaning...",
            "publish --no-build" => "Publishing...",
            _ => "Building..."
        };
    }

    private void OnBuildCompleted(BuildCompletedMessage msg)
    {
        _model.IsBuildInProgress = false;
        var operation = msg.Command switch
        {
            "build --no-incremental" => "Rebuild",
            "clean" => "Clean",
            "publish --no-build" => "Publish",
            _ => "Build"
        };
        _model.StatusText = msg.Result.Success
            ? $"{operation} succeeded ({msg.Result.Duration.TotalSeconds:F1}s)"
            : $"{operation} failed with {msg.Result.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error)} error(s)";
    }

    private void OnDebugStateChanged(DebugStateChangedMessage msg)
    {
        _model.DebugState = msg.NewState;
        UpdateCanExecute();
    }

    private void UpdateCanExecute()
    {
        _model.CanStop = _model.DebugState is DebugState.Running or DebugState.Paused;
        _model.CanStep = _model.DebugState == DebugState.Paused;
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
            _model.CursorLine = _trackedDocument.CaretLine;
            _model.CursorColumn = _trackedDocument.CaretColumn;
            _model.ShowCursorPosition = true;
        }
        else
        {
            _model.ShowCursorPosition = false;
        }

        UpdateCanBuildProject();
    }

    private void OnTrackedDocumentPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CodeEditorDocumentModel.CaretLine))
        {
            _model.CursorLine = _trackedDocument!.CaretLine;
        }
        else if (e.PropertyName == nameof(CodeEditorDocumentModel.CaretColumn))
        {
            _model.CursorColumn = _trackedDocument!.CaretColumn;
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
        var newZoom = _model.ZoomLevel + message.Delta;
        _model.ZoomLevel = Math.Clamp(newZoom, 25, 250);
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
        model.FontSize = BaseFontSize * _model.ZoomLevel / 100.0;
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
            _model.StatusText = $"Solution not found: {filePath}";
            _recentSolutionsService.Remove(filePath);
            return;
        }

        await OpenSolutionByPathAsync(filePath);
    }

    private async Task OpenSolutionByPathAsync(string filePath)
    {
        _model.StatusText = "Opening solution...";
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
        _model.StatusText = $"Saved {_documentService.ActiveDocument.Name}";
    }

    public async Task SaveAllAsync()
    {
        await SaveAllDirtyDocumentsAsync();
        _model.StatusText = "All files saved";
    }

    public async Task BuildSolutionAsync()
    {
        if (!_model.CanBuild) return;
        await SaveAllDirtyDocumentsAsync();
        await _buildService.BuildSolutionAsync(_model.SelectedConfiguration, _model.SelectedPlatform);
    }

    public async Task RebuildSolutionAsync()
    {
        if (!_model.CanBuild) return;
        await SaveAllDirtyDocumentsAsync();
        await _buildService.RebuildSolutionAsync(_model.SelectedConfiguration, _model.SelectedPlatform);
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
        if (!_model.CanBuild) return;
        await _buildService.CleanSolutionAsync(_model.SelectedConfiguration, _model.SelectedPlatform);
    }

    public async Task PublishSolutionAsync()
    {
        if (!_model.CanBuild) return;
        await SaveAllDirtyDocumentsAsync();
        await _buildService.PublishSolutionAsync(_model.SelectedConfiguration, _model.SelectedPlatform);
    }

    public async Task BuildProjectAsync()
    {
        if (!_model.CanBuildProject) return;
        var filePath = _trackedDocument?.FilePath;
        if (filePath is null) return;

        var project = FindProjectContainingFile(filePath);
        if (project is null) return;

        await SaveAllDirtyDocumentsAsync();
        await _buildService.BuildProjectAsync(project.FilePath, _model.SelectedConfiguration, _model.SelectedPlatform);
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
        if (!_model.IsBuildInProgress) return;
        _buildService.CancelBuild();
        _model.StatusText = "Build cancelled";
    }

    public async Task StartDebuggingAsync()
    {
        if (!_model.CanBuild) return;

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
            _model.StatusText = "No solution loaded";
            return;
        }

        var project = _solutionService.CurrentSolution.Projects
            .FirstOrDefault(p => p.Kind is ProjectKind.Console or ProjectKind.WinExe or ProjectKind.WebApplication);

        if (project is null)
        {
            _model.StatusText = "No runnable project found";
            return;
        }

        var outputPath = Path.Combine(
            Path.GetDirectoryName(project.FilePath)!,
            "bin", _model.SelectedConfiguration ?? "Debug", "net10.0",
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
        if (!_model.CanStop) return;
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
        if (!_model.CanStep) return;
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
        if (!_model.CanStep) return;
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
        if (!_model.CanStep) return;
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

    private void ToggleTheme() => _model.IsDarkTheme = !_model.IsDarkTheme;

    private void ShowSolutionExplorer() => _dockService.ActivateDockable("SolutionExplorer");

    private void ShowErrorList() => _dockService.ActivateDockable("ErrorList");

    private void ShowBuildOutput() => _dockService.ActivateDockable("BuildOutput");

    private void ShowDebugOutput() => _dockService.ActivateDockable("DebugOutput");

    private void Exit() => _messenger.Send(new CloseWindowRequestedMessage());

    private void ApplyZoomToAllDocuments()
    {
        var fontSize = BaseFontSize * _model.ZoomLevel / 100.0;
        foreach (var doc in GetAllDocumentModels())
        {
            doc.FontSize = fontSize;
        }
    }

    private void SetZoom(int level) => _model.ZoomLevel = level;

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

    private async Task NavigateToEntryAsync(NavigationHistoryEntry entry)
    {
        var location = new Location(entry.FilePath, entry.Line, entry.Column, entry.Line, entry.Column);
        await NavigateToLocationAsync(location);
    }
}
