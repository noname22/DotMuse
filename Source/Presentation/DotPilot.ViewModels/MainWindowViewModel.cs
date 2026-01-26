using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia.Threading;
using AvaloniaEdit.Document;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dock.Model.Controls;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.ViewModels.Dock;

namespace DotPilot.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private const double BaseFontSize = 14.0;

    private readonly ISolutionService _solutionService;
    private readonly IDocumentService _documentService;
    private readonly IBuildService _buildService;
    private readonly IDebugService _debugService;
    private readonly IBreakpointService _breakpointService;
    private readonly IToolDownloadService _toolDownloadService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IRecentSolutionsService _recentSolutionsService;
    private readonly IWorkspaceStateService _workspaceStateService;
    private readonly INavigationHistoryService _navigationHistoryService;
    private readonly IShortcutManager _shortcutManager;
    private readonly IMessenger _messenger;
    private readonly DotPilotDockFactory _dockFactory;

    public ObservableCollection<RecentSolutionEntry> RecentSolutions { get; } = [];

    [ObservableProperty]
    private IRootDock? _layout;

    [ObservableProperty]
    private string _title = "DotPilot";

    [ObservableProperty]
    private string _statusText = "Ready";

    [ObservableProperty]
    private bool _isDarkTheme = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelBuildCommand))]
    private bool _isBuildInProgress;

    [ObservableProperty]
    private DebugState _debugState = DebugState.Idle;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StopDebuggingCommand))]
    private bool _canStop;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StepOverCommand))]
    [NotifyCanExecuteChangedFor(nameof(StepIntoCommand))]
    [NotifyCanExecuteChangedFor(nameof(StepOutCommand))]
    private bool _canStep;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BuildSolutionCommand))]
    [NotifyCanExecuteChangedFor(nameof(RebuildSolutionCommand))]
    [NotifyCanExecuteChangedFor(nameof(CleanSolutionCommand))]
    [NotifyCanExecuteChangedFor(nameof(PublishSolutionCommand))]
    [NotifyCanExecuteChangedFor(nameof(StartDebuggingCommand))]
    private bool _canBuild;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BuildProjectCommand))]
    private bool _canBuildProject;

    private CodeEditorDocumentViewModel? _trackedDocument;
    private bool _isNavigating;

    [ObservableProperty]
    private int _cursorLine = 1;

    [ObservableProperty]
    private int _cursorColumn = 1;

    [ObservableProperty]
    private bool _showCursorPosition;

    [ObservableProperty]
    private int _zoomLevel = 100;

    [ObservableProperty]
    private IReadOnlyList<string> _availableConfigurations = [];

    [ObservableProperty]
    private IReadOnlyList<string> _availablePlatforms = [];

    [ObservableProperty]
    private string? _chordStatusText;

    [ObservableProperty]
    private string? _selectedConfiguration;

    [ObservableProperty]
    private string? _selectedPlatform;

    public MainWindowViewModel(
        ISolutionService solutionService,
        IDocumentService documentService,
        IBuildService buildService,
        IDebugService debugService,
        IBreakpointService breakpointService,
        IToolDownloadService toolDownloadService,
        IFileDialogService fileDialogService,
        IRecentSolutionsService recentSolutionsService,
        IWorkspaceStateService workspaceStateService,
        INavigationHistoryService navigationHistoryService,
        IShortcutManager shortcutManager,
        IMessenger messenger,
        DotPilotDockFactory dockFactory)
    {
        _solutionService = solutionService;
        _documentService = documentService;
        _buildService = buildService;
        _debugService = debugService;
        _breakpointService = breakpointService;
        _toolDownloadService = toolDownloadService;
        _fileDialogService = fileDialogService;
        _recentSolutionsService = recentSolutionsService;
        _workspaceStateService = workspaceStateService;
        _navigationHistoryService = navigationHistoryService;
        _shortcutManager = shortcutManager;
        _messenger = messenger;
        _dockFactory = dockFactory;

        Layout = _dockFactory.CreateLayout();
        _dockFactory.InitLayout(Layout);

        SubscribeToEvents();
        RegisterMessages();
        InitializeRecentSolutions();
    }

    private void InitializeRecentSolutions()
    {
        RefreshRecentSolutions();
        _recentSolutionsService.RecentSolutionsChanged += OnRecentSolutionsChanged;
    }

    private void OnRecentSolutionsChanged(object? sender, EventArgs e)
    {
        RefreshRecentSolutions();
    }

    private void RefreshRecentSolutions()
    {
        RecentSolutions.Clear();
        foreach (var entry in _recentSolutionsService.RecentSolutions)
        {
            RecentSolutions.Add(entry);
        }
    }

    private void SubscribeToEvents()
    {
        _solutionService.SolutionOpened += OnSolutionOpened;
        _solutionService.SolutionClosed += OnSolutionClosed;
        _buildService.BuildStarted += OnBuildStarted;
        _buildService.BuildCompleted += OnBuildCompleted;
        _debugService.StateChanged += OnDebugStateChanged;
        _toolDownloadService.DownloadProgress += OnToolDownloadProgress;
        ((INotifyPropertyChanged)_dockFactory.DocumentDock!).PropertyChanged += OnDocumentDockPropertyChanged;
        _shortcutManager.NavigateBackRequested += OnNavigateBackRequested;
        _shortcutManager.NavigateForwardRequested += OnNavigateForwardRequested;
    }

    private IEnumerable<DocumentState> GetDocumentStates()
        => _dockFactory.GetAllDocumentViewModels().Select(vm => new DocumentState(
            vm.FilePath,
            vm.CaretLine,
            vm.CaretColumn,
            vm.ScrollLine,
            vm.ScrollColumn));

    private IEnumerable<string> GetOpenWindows()
        => _dockFactory.GetOpenWindowNames();

    private ActiveItemState GetActiveItem()
    {
        var (filePath, windowName) = _dockFactory.GetActiveItem();
        return new ActiveItemState(filePath, windowName);
    }

    private void OnToolDownloadProgress(object? sender, ToolDownloadProgressEventArgs e)
    {
        if (e.Message is not null)
        {
            StatusText = e.Message;
        }
    }

    private void RegisterMessages()
    {
        _messenger.Register<DocumentOpenedMessage>(this, OnDocumentOpenRequested);
        _messenger.Register<NavigateToLocationMessage>(this, OnNavigateToLocation);
        _messenger.Register<StatusBarUpdateMessage>(this, msg => StatusText = msg.Text);
        _messenger.Register<OpenSolutionRequestedMessage>(this, OnOpenSolutionRequested);
        _messenger.Register<OpenRecentSolutionMessage>(this, OnOpenRecentSolutionRequested);
        _messenger.Register<ZoomRequestedMessage>(this, OnZoomRequested);
    }

    private async void OnOpenRecentSolutionRequested(OpenRecentSolutionMessage message)
    {
        await OpenRecentSolutionAsync(message.FilePath);
    }

    private void OnSolutionOpened(object? sender, SolutionOpenedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Title = $"DotPilot - {e.Solution.Name}";
            StatusText = $"Opened {e.Solution.Name}";
            CanBuild = true;
            CanBuildProject = _trackedDocument is not null;
            AvailableConfigurations = e.Solution.BuildTypes;
            AvailablePlatforms = e.Solution.Platforms;
            SelectedConfiguration = AvailableConfigurations.FirstOrDefault();
            SelectedPlatform = AvailablePlatforms.FirstOrDefault();
        });
    }

    private void OnSolutionClosed(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Title = "DotPilot";
            StatusText = "Ready";
            CanBuild = false;
            CanBuildProject = false;
            AvailableConfigurations = [];
            AvailablePlatforms = [];
            SelectedConfiguration = null;
            SelectedPlatform = null;
        });
    }

    private void OnBuildStarted(object? sender, BuildStartedEventArgs e)
    {
        IsBuildInProgress = true;
        StatusText = e.Command switch
        {
            "build --no-incremental" => "Rebuilding...",
            "clean" => "Cleaning...",
            "publish --no-build" => "Publishing...",
            _ => "Building..."
        };
    }

    private void OnBuildCompleted(object? sender, BuildCompletedEventArgs e)
    {
        IsBuildInProgress = false;
        var operation = e.Command switch
        {
            "build --no-incremental" => "Rebuild",
            "clean" => "Clean",
            "publish --no-build" => "Publish",
            _ => "Build"
        };
        StatusText = e.Result.Success
            ? $"{operation} succeeded ({e.Result.Duration.TotalSeconds:F1}s)"
            : $"{operation} failed with {e.Result.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error)} error(s)";
    }

    private void OnDebugStateChanged(object? sender, DebugStateChangedEventArgs e)
    {
        DebugState = e.NewState;
        UpdateCanExecute();
    }

    private void UpdateCanExecute()
    {
        CanStop = DebugState is DebugState.Running or DebugState.Paused;
        CanStep = DebugState == DebugState.Paused;
    }

    private void OnDocumentDockPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IDocumentDock.ActiveDockable))
        {
            UpdateTrackedDocument();
        }
    }

    private void UpdateTrackedDocument()
    {
        // Record navigation history before switching documents (but not if we're already navigating from another entry point)
        if (!_isNavigating && _trackedDocument?.FilePath is not null)
        {
            var entry = new NavigationHistoryEntry(_trackedDocument.FilePath, _trackedDocument.CaretLine, _trackedDocument.CaretColumn);
            _navigationHistoryService.RecordNavigation(entry);
            RefreshNavigationCommands();
        }

        if (_trackedDocument is not null)
        {
            _trackedDocument.PropertyChanged -= OnTrackedDocumentPropertyChanged;
        }

        _trackedDocument = _dockFactory.GetActiveDocumentViewModel();

        if (_trackedDocument is not null)
        {
            _trackedDocument.PropertyChanged += OnTrackedDocumentPropertyChanged;
            CursorLine = _trackedDocument.CaretLine;
            CursorColumn = _trackedDocument.CaretColumn;
            ShowCursorPosition = true;
        }
        else
        {
            ShowCursorPosition = false;
        }

        CanBuildProject = CanBuild && _trackedDocument is not null;
    }

    private void OnTrackedDocumentPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CodeEditorDocumentViewModel.CaretLine))
        {
            CursorLine = _trackedDocument!.CaretLine;
        }
        else if (e.PropertyName == nameof(CodeEditorDocumentViewModel.CaretColumn))
        {
            CursorColumn = _trackedDocument!.CaretColumn;
        }
    }

    private async void OnDocumentOpenRequested(DocumentOpenedMessage message)
    {
        var current = GetCurrentNavigationEntry();
        if (current is not null)
        {
            _navigationHistoryService.RecordNavigation(current);
            RefreshNavigationCommands();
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
            RefreshNavigationCommands();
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
        var activeDoc = _dockFactory.GetActiveDocumentViewModel();
        if (activeDoc?.FilePath is null) return null;
        return new NavigationHistoryEntry(activeDoc.FilePath, activeDoc.CaretLine, activeDoc.CaretColumn);
    }

    private void OnNavigateBackRequested(object? sender, EventArgs e)
    {
        if (NavigateBackCommand.CanExecute(null))
            NavigateBackCommand.Execute(null);
    }

    private void OnNavigateForwardRequested(object? sender, EventArgs e)
    {
        if (NavigateForwardCommand.CanExecute(null))
            NavigateForwardCommand.Execute(null);
    }

    private async void OnOpenSolutionRequested(OpenSolutionRequestedMessage message)
    {
        await OpenSolutionAsync();
    }

    private void OnZoomRequested(ZoomRequestedMessage message)
    {
        var newZoom = ZoomLevel + message.Delta;
        ZoomLevel = Math.Clamp(newZoom, 25, 250);
    }

    private async Task NavigateToLocationAsync(Location location)
    {
        await OpenDocumentAsync(location.FilePath, location);
    }

    private async Task<CodeEditorDocumentViewModel?> OpenDocumentAsync(string filePath, Location? location = null)
    {
        var existing = _dockFactory.GetDocumentViewModel(filePath);
        if (existing is not null)
        {
            _dockFactory.OpenDocument(existing);
            if (location is not null)
            {
                existing.NavigateTo = new TextLocation(location.StartLine, location.StartColumn);
            }
            return existing;
        }

        await _documentService.OpenDocumentAsync(filePath);
        var content = await File.ReadAllTextAsync(filePath);
        var viewModel = new CodeEditorDocumentViewModel(filePath, content);
        viewModel.FontSize = BaseFontSize * ZoomLevel / 100.0;
        if (location is not null)
        {
            viewModel.NavigateTo = new TextLocation(location.StartLine, location.StartColumn);
        }

        _dockFactory.OpenDocument(viewModel);
        return viewModel;
    }

    [RelayCommand]
    private async Task OpenSolutionAsync()
    {
        var filePath = await _fileDialogService.OpenSolutionFileAsync();
        if (filePath is null)
            return;

        await OpenSolutionByPathAsync(filePath);
    }

    [RelayCommand]
    private async Task OpenRecentSolutionAsync(string filePath)
    {
        if (!File.Exists(filePath))
        {
            StatusText = $"Solution not found: {filePath}";
            _recentSolutionsService.Remove(filePath);
            return;
        }

        await OpenSolutionByPathAsync(filePath);
    }

    private async Task OpenSolutionByPathAsync(string filePath)
    {
        StatusText = "Opening solution...";
        await Task.Run(() => _solutionService.OpenSolutionAsync(filePath));
        _recentSolutionsService.AddRecent(filePath);

        var state = await _workspaceStateService.LoadStateAsync(filePath);

        // Close welcome if user had closed it (state exists but welcome not in saved windows)
        if (state.OpenDocuments.Count > 0 || state.OpenWindows.Count > 0)
        {
            if (!state.OpenWindows.Contains("welcome"))
                _dockFactory.CloseWindow("welcome");
        }

        // Restore documents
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

        // Restore windows
        foreach (var windowName in state.OpenWindows)
            _dockFactory.OpenWindow(windowName);

        // Restore active item
        var solutionDir = Path.GetDirectoryName(Path.GetFullPath(filePath))!;
        if (state.ActiveItem is not null)
            _dockFactory.SetActiveItem(state.ActiveItem, solutionDir);

        _workspaceStateService.StartTracking(filePath, GetDocumentStates, GetOpenWindows, GetActiveItem);
    }

    [RelayCommand]
    private async Task CloseSolutionAsync()
    {
        await _workspaceStateService.StopTrackingAsync();
        await _solutionService.CloseSolutionAsync();
        _dockFactory.CloseAllDocuments();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (_documentService.ActiveDocument is null) return;

        var filePath = _documentService.ActiveDocument.FilePath;
        var viewModel = _dockFactory.GetActiveDocumentViewModel();
        if (viewModel is null) return;

        await _documentService.SaveDocumentAsync(filePath, viewModel.Document.Text);
        viewModel.IsDirty = false;
        StatusText = $"Saved {_documentService.ActiveDocument.Name}";
    }

    [RelayCommand]
    private async Task SaveAllAsync()
    {
        await SaveAllDirtyDocumentsAsync();
        StatusText = "All files saved";
    }

    [RelayCommand(CanExecute = nameof(CanBuild))]
    private async Task BuildSolutionAsync()
    {
        await SaveAllDirtyDocumentsAsync();
        await _buildService.BuildSolutionAsync(SelectedConfiguration, SelectedPlatform);
    }

    [RelayCommand(CanExecute = nameof(CanBuild))]
    private async Task RebuildSolutionAsync()
    {
        await SaveAllDirtyDocumentsAsync();
        await _buildService.RebuildSolutionAsync(SelectedConfiguration, SelectedPlatform);
    }

    private async Task SaveAllDirtyDocumentsAsync()
    {
        var dirtyDocuments = _dockFactory.GetAllDocumentViewModels().Where(d => d.IsDirty).ToList();

        await _documentService.SaveAllDocumentsAsync(
            filePath => _dockFactory.GetDocumentViewModel(filePath)?.Document.Text,
            filePath => _dockFactory.GetDocumentViewModel(filePath)?.IsDirty ?? false);

        foreach (var doc in dirtyDocuments)
        {
            doc.IsDirty = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanBuild))]
    private async Task CleanSolutionAsync()
    {
        await _buildService.CleanSolutionAsync(SelectedConfiguration, SelectedPlatform);
    }

    [RelayCommand(CanExecute = nameof(CanBuild))]
    private async Task PublishSolutionAsync()
    {
        await SaveAllDirtyDocumentsAsync();
        await _buildService.PublishSolutionAsync(SelectedConfiguration, SelectedPlatform);
    }

    [RelayCommand(CanExecute = nameof(CanBuildProject))]
    private async Task BuildProjectAsync()
    {
        var filePath = _trackedDocument?.FilePath;
        if (filePath is null) return;

        var project = FindProjectContainingFile(filePath);
        if (project is null) return;

        await SaveAllDirtyDocumentsAsync();
        await _buildService.BuildProjectAsync(project.FilePath, SelectedConfiguration, SelectedPlatform);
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

    [RelayCommand(CanExecute = nameof(IsBuildInProgress))]
    private void CancelBuild()
    {
        _buildService.CancelBuild();
        StatusText = "Build cancelled";
    }

    [RelayCommand(CanExecute = nameof(CanBuild))]
    private async Task StartDebuggingAsync()
    {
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
            StatusText = "No solution loaded";
            return;
        }

        var project = _solutionService.CurrentSolution.Projects
            .FirstOrDefault(p => p.Kind is ProjectKind.Console or ProjectKind.WinExe or ProjectKind.WebApplication);

        if (project is null)
        {
            StatusText = "No runnable project found";
            return;
        }

        var outputPath = Path.Combine(
            Path.GetDirectoryName(project.FilePath)!,
            "bin", SelectedConfiguration ?? "Debug", "net10.0",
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

    [RelayCommand(CanExecute = nameof(CanStop))]
    private async Task StopDebuggingAsync()
    {
        try
        {
            await _debugService.StopDebuggingAsync();
        }
        catch (Exception ex)
        {
            _messenger.Send(new StatusBarUpdateMessage(ex.Message, StatusBarSeverity.Error));
        }
    }

    [RelayCommand]
    private async Task PauseAsync()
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

    [RelayCommand]
    private async Task ContinueAsync()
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

    [RelayCommand(CanExecute = nameof(CanStep))]
    private async Task StepOverAsync()
    {
        try
        {
            await _debugService.StepOverAsync();
        }
        catch (Exception ex)
        {
            _messenger.Send(new StatusBarUpdateMessage(ex.Message, StatusBarSeverity.Error));
        }
    }

    [RelayCommand(CanExecute = nameof(CanStep))]
    private async Task StepIntoAsync()
    {
        try
        {
            await _debugService.StepIntoAsync();
        }
        catch (Exception ex)
        {
            _messenger.Send(new StatusBarUpdateMessage(ex.Message, StatusBarSeverity.Error));
        }
    }

    [RelayCommand(CanExecute = nameof(CanStep))]
    private async Task StepOutAsync()
    {
        try
        {
            await _debugService.StepOutAsync();
        }
        catch (Exception ex)
        {
            _messenger.Send(new StatusBarUpdateMessage(ex.Message, StatusBarSeverity.Error));
        }
    }

    [RelayCommand]
    private void ToggleBreakpoint()
    {
        if (_trackedDocument is null) return;
        _breakpointService.ToggleBreakpoint(_trackedDocument.FilePath, _trackedDocument.CaretLine);
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        IsDarkTheme = !IsDarkTheme;
    }

    [RelayCommand]
    private void ShowSolutionExplorer()
    {
        _dockFactory.ActivateDockable("SolutionExplorer");
    }

    [RelayCommand]
    private void ShowErrorList()
    {
        _dockFactory.ActivateDockable("ErrorList");
    }

    [RelayCommand]
    private void ShowBuildOutput()
    {
        _dockFactory.ActivateDockable("BuildOutput");
    }

    [RelayCommand]
    private void ShowDebugOutput()
    {
        _dockFactory.ActivateDockable("DebugOutput");
    }

    [RelayCommand]
    private void Exit()
    {
        _messenger.Send(new CloseWindowRequestedMessage());
    }

    partial void OnZoomLevelChanged(int value)
    {
        ApplyZoomToAllDocuments();
    }

    private void ApplyZoomToAllDocuments()
    {
        var fontSize = BaseFontSize * ZoomLevel / 100.0;
        foreach (var doc in _dockFactory.GetAllDocumentViewModels())
        {
            doc.FontSize = fontSize;
        }
    }

    [RelayCommand]
    private void SetZoom(string level)
    {
        if (int.TryParse(level, out var zoomLevel))
        {
            ZoomLevel = zoomLevel;
        }
    }

    [RelayCommand(CanExecute = nameof(CanNavigateBack))]
    private async Task NavigateBackAsync()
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
        RefreshNavigationCommands();
    }

    private bool CanNavigateBack() => _navigationHistoryService.CanGoBack;

    [RelayCommand(CanExecute = nameof(CanNavigateForward))]
    private async Task NavigateForwardAsync()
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
        RefreshNavigationCommands();
    }

    private bool CanNavigateForward() => _navigationHistoryService.CanGoForward;

    private async Task NavigateToEntryAsync(NavigationHistoryEntry entry)
    {
        var location = new Location(entry.FilePath, entry.Line, entry.Column, entry.Line, entry.Column);
        await NavigateToLocationAsync(location);
    }

    private void RefreshNavigationCommands()
    {
        NavigateBackCommand.NotifyCanExecuteChanged();
        NavigateForwardCommand.NotifyCanExecuteChanged();
    }
}
