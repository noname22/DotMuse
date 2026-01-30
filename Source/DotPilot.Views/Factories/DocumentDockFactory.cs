using System.ComponentModel;
using Avalonia.Controls;
using Dock.Avalonia.Controls;
using Dock.Model.Avalonia;
using Dock.Model.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Messaging;
using DotPilot.Abstractions.Views;
using DotPilot.Abstractions.Views.Factories;
using DotPilot.Models;
using DotPilot.Services;

namespace DotPilot.Views.Factories;

public class DocumentDockFactory : Factory, IDocumentDockFactory
{
    private readonly ISolutionExplorerView _solutionExplorerView;
    private readonly IErrorListView _errorListView;
    private readonly IOutputView _buildOutputView;
    private readonly IOutputView _debugOutputView;
    private readonly ICallStackView _callStackView;
    private readonly ILocalsView _localsView;
    private readonly IDocumentService _documentService;
    private readonly IMessenger _messenger;
    private readonly IRecentSolutionsService _recentSolutionsService;
    private readonly ICodeEditorFactory _codeEditorFactory;
    private readonly WorkspaceManager _workspaceManager;
    private readonly IBreakpointService _breakpointService;
    private readonly IRoslynBackgroundWorkService _roslynBackgroundWorkService;
    private readonly IDebugService _debugService;
    private readonly IDiagnosticsService _diagnosticsService;
    private IRootDock? _rootDock;
    private IDocumentDock? _documentDock;

    private readonly Dictionary<string, Document> _documentWrappers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CodeEditorDocumentModel> _documentModels = new(StringComparer.OrdinalIgnoreCase);
    private WelcomeDocumentModel? _welcomeModel;
    private Document? _welcomeWrapper;

    public DocumentDockFactory(
        ISolutionExplorerView solutionExplorerView,
        IErrorListView errorListView,
        IOutputView buildOutputView,
        IOutputView debugOutputView,
        ICallStackView callStackView,
        ILocalsView localsView,
        IDocumentService documentService,
        IMessenger messenger,
        IRecentSolutionsService recentSolutionsService,
        ICodeEditorFactory codeEditorFactory,
        WorkspaceManager workspaceManager,
        IBreakpointService breakpointService,
        IRoslynBackgroundWorkService roslynBackgroundWorkService,
        IDebugService debugService,
        IDiagnosticsService diagnosticsService)
    {
        _solutionExplorerView = solutionExplorerView;
        _errorListView = errorListView;
        _buildOutputView = buildOutputView;
        _debugOutputView = debugOutputView;
        _callStackView = callStackView;
        _localsView = localsView;
        _documentService = documentService;
        _messenger = messenger;
        _recentSolutionsService = recentSolutionsService;
        _codeEditorFactory = codeEditorFactory;
        _workspaceManager = workspaceManager;
        _breakpointService = breakpointService;
        _roslynBackgroundWorkService = roslynBackgroundWorkService;
        _debugService = debugService;
        _diagnosticsService = diagnosticsService;
    }

    public IDocumentDock? DocumentDock => _documentDock;
    public object Layout => _rootDock!;

    public override IRootDock CreateLayout()
    {
        var solutionExplorer = new Tool
        {
            Id = _solutionExplorerView.Id,
            Title = _solutionExplorerView.Title,
            Content = _solutionExplorerView as Control,
            CanClose = _solutionExplorerView.CanClose,
            CanPin = _solutionExplorerView.CanPin,
            CanFloat = _solutionExplorerView.CanFloat
        };

        var errorList = new Tool
        {
            Id = _errorListView.Id,
            Title = _errorListView.Title,
            Content = _errorListView as Control,
            CanClose = _errorListView.CanClose,
            CanPin = _errorListView.CanPin,
            CanFloat = _errorListView.CanFloat
        };

        var buildOutput = new Tool
        {
            Id = _buildOutputView.Id,
            Title = _buildOutputView.Title,
            Content = _buildOutputView as Control,
            CanClose = _buildOutputView.CanClose,
            CanPin = _buildOutputView.CanPin,
            CanFloat = _buildOutputView.CanFloat
        };

        var debugOutput = new Tool
        {
            Id = _debugOutputView.Id,
            Title = _debugOutputView.Title,
            Content = _debugOutputView as Control,
            CanClose = _debugOutputView.CanClose,
            CanPin = _debugOutputView.CanPin,
            CanFloat = _debugOutputView.CanFloat
        };

        var callStack = new Tool
        {
            Id = _callStackView.Id,
            Title = _callStackView.Title,
            Content = _callStackView as Control,
            CanClose = _callStackView.CanClose,
            CanPin = _callStackView.CanPin,
            CanFloat = _callStackView.CanFloat
        };

        var locals = new Tool
        {
            Id = _localsView.Id,
            Title = _localsView.Title,
            Content = _localsView as Control,
            CanClose = _localsView.CanClose,
            CanPin = _localsView.CanPin,
            CanFloat = _localsView.CanFloat
        };

        _welcomeModel = CreateWelcomeModel();
        _welcomeWrapper = WrapWelcomeModel(_welcomeModel);

        _documentDock = new DocumentDock
        {
            Id = "DocumentDock",
            Title = "Documents",
            IsCollapsable = false,
            Proportion = 0.7,
            VisibleDockables = CreateList<IDockable>(_welcomeWrapper),
            ActiveDockable = _welcomeWrapper,
            CanCreateDocument = false
        };

        var rightToolDock = new ToolDock
        {
            Id = "RightToolDock",
            Title = "Right",
            Proportion = 0.25,
            VisibleDockables = CreateList<IDockable>(solutionExplorer),
            ActiveDockable = solutionExplorer,
            Alignment = Alignment.Right,
            GripMode = GripMode.Visible
        };

        var bottomToolDock = new ToolDock
        {
            Id = "BottomToolDock",
            Title = "Bottom",
            Proportion = 0.25,
            VisibleDockables = CreateList<IDockable>(errorList, buildOutput, debugOutput, callStack, locals),
            ActiveDockable = errorList,
            Alignment = Alignment.Bottom,
            GripMode = GripMode.Visible
        };

        var mainLayout = new ProportionalDock
        {
            Id = "MainLayout",
            Orientation = Orientation.Horizontal,
            VisibleDockables = CreateList<IDockable>(
                new ProportionalDock
                {
                    Id = "CenterLayout",
                    Orientation = Orientation.Vertical,
                    Proportion = 0.75,
                    VisibleDockables = CreateList<IDockable>(
                        _documentDock,
                        new ProportionalDockSplitter { Id = "BottomSplitter" },
                        bottomToolDock
                    )
                },
                new ProportionalDockSplitter { Id = "RightSplitter" },
                rightToolDock
            )
        };

        _rootDock = new RootDock
        {
            Id = "RootDock",
            Title = "Root",
            IsCollapsable = false,
            VisibleDockables = CreateList<IDockable>(mainLayout),
            ActiveDockable = mainLayout,
            DefaultDockable = mainLayout
        };

        return _rootDock;
    }

    public override void InitLayout(IDockable layout)
    {
        DockableLocator = new Dictionary<string, Func<IDockable?>>
        {
            ["RootDock"] = () => _rootDock,
            ["DocumentDock"] = () => _documentDock
        };

        HostWindowLocator = new Dictionary<string, Func<IHostWindow?>>
        {
            [nameof(IDockWindow)] = () => new HostWindow()
        };

        base.InitLayout(layout);

        if (_documentDock is INotifyPropertyChanged notifyPropertyChanged)
        {
            notifyPropertyChanged.PropertyChanged += OnDocumentDockPropertyChanged;
        }
    }

    private void OnDocumentDockPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IDocumentDock.ActiveDockable))
        {
            _messenger.Send(new ActiveDocumentChangedMessage());
        }
    }

    public override void RemoveDockable(IDockable dockable, bool collapse)
    {
        if (dockable is Document doc && doc.Content is CodeEditorDocumentView)
        {
            var model = doc.DataContext as CodeEditorDocumentModel;
            if (model is not null)
            {
                _ = _documentService.CloseDocumentAsync(model.FilePath);
                _documentModels.Remove(model.FilePath);
                _documentWrappers.Remove(model.FilePath);
            }
        }

        base.RemoveDockable(dockable, collapse);
    }

    private WelcomeDocumentModel CreateWelcomeModel()
    {
        var model = new WelcomeDocumentModel
        {
            OpenSolutionCommand = new RelayCommand(() => _messenger.Send(new OpenSolutionRequestedMessage())),
            OpenRecentSolutionCommand = new RelayCommand<string>(path =>
            {
                if (path is not null)
                    _messenger.Send(new OpenRecentSolutionMessage(path));
            })
        };

        RefreshWelcomeRecentSolutions(model);
        _messenger.Register<RecentSolutionsChangedMessage>(model, _ => RefreshWelcomeRecentSolutions(model));

        return model;
    }

    private void RefreshWelcomeRecentSolutions(WelcomeDocumentModel model)
    {
        model.RecentSolutions.Clear();
        foreach (var entry in _recentSolutionsService.RecentSolutions)
        {
            model.RecentSolutions.Add(entry);
        }
    }

    protected virtual Document WrapWelcomeModel(WelcomeDocumentModel model)
    {
        var view = new WelcomeDocumentView { DataContext = model };

        var doc = new Document
        {
            Id = model.Id,
            Title = model.Title,
            Content = view,
            DataContext = model,
            CanClose = true,
            CanFloat = false
        };

        return doc;
    }

    protected virtual Document WrapCodeEditorModel(CodeEditorDocumentModel model)
    {
        var view = new CodeEditorDocumentView(
            _codeEditorFactory,
            _workspaceManager,
            _messenger,
            _breakpointService,
            _roslynBackgroundWorkService,
            _debugService,
            _diagnosticsService);
        view.DataContext = model;

        var doc = new Document
        {
            Id = model.Id,
            Title = model.Title,
            Content = view,
            DataContext = model,
            CanClose = true,
            CanFloat = true
        };

        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(CodeEditorDocumentModel.IsDirty) or nameof(CodeEditorDocumentModel.FileName))
                model.Title = model.IsDirty ? $"{model.FileName}*" : model.FileName;
            else if (e.PropertyName == nameof(CodeEditorDocumentModel.Title))
                doc.Title = model.Title;
        };

        return doc;
    }

    public void OpenDocument(object model)
    {
        if (model is CodeEditorDocumentModel codeModel)
        {
            OpenCodeEditorDocument(codeModel);
        }
    }

    private void OpenCodeEditorDocument(CodeEditorDocumentModel model)
    {
        if (_documentDock is null) return;

        if (_documentWrappers.TryGetValue(model.FilePath, out var existing))
        {
            _documentDock.ActiveDockable = existing;
            return;
        }

        var wrapper = WrapCodeEditorModel(model);
        _documentWrappers[model.FilePath] = wrapper;
        _documentModels[model.FilePath] = model;

        AddDockable(_documentDock, wrapper);
        SetActiveDockable(wrapper);
        SetFocusedDockable(_documentDock, wrapper);
    }

    public void CloseDocument(string filePath)
    {
        if (_documentDock is null) return;

        if (_documentWrappers.TryGetValue(filePath, out var wrapper))
        {
            CloseDockable(wrapper);
        }
    }

    public void CloseAllDocuments()
    {
        if (_documentDock is null) return;

        var documents = _documentModels.Keys.ToList();
        foreach (var filePath in documents)
        {
            CloseDocument(filePath);
        }
    }

    public object? GetActiveDocumentModel()
    {
        if (_documentDock?.ActiveDockable is Document doc)
        {
            return doc.DataContext;
        }
        return null;
    }

    public object? GetDocumentModel(string filePath)
    {
        return _documentModels.GetValueOrDefault(filePath);
    }

    public IEnumerable<object> GetAllDocumentModels()
    {
        return _documentModels.Values;
    }

    public void ActivateDockable(string id)
    {
        if (_rootDock is null) return;

        var dockable = FindDockableById(_rootDock, id);
        if (dockable is not null)
        {
            SetActiveDockable(dockable);
            if (dockable.Owner is IDock owner)
            {
                SetFocusedDockable(owner, dockable);
            }
        }
    }

    private static IDockable? FindDockableById(IDockable dockable, string id)
    {
        if (dockable.Id == id)
        {
            return dockable;
        }

        if (dockable is IDock dock && dock.VisibleDockables is not null)
        {
            foreach (var child in dock.VisibleDockables)
            {
                var found = FindDockableById(child, id);
                if (found is not null)
                {
                    return found;
                }
            }
        }

        return null;
    }

    public IEnumerable<string> GetOpenWindowNames()
    {
        if (_documentDock?.VisibleDockables is null) yield break;
        foreach (var dockable in _documentDock.VisibleDockables)
        {
            if (dockable is Document doc && doc.DataContext is WelcomeDocumentModel)
                yield return "welcome";
        }
    }

    public void OpenWindow(string windowName)
    {
        if (windowName == "welcome")
        {
            if (_welcomeWrapper is not null && _documentDock?.VisibleDockables?.Contains(_welcomeWrapper) == true)
            {
                _documentDock!.ActiveDockable = _welcomeWrapper;
                return;
            }

            _welcomeModel ??= CreateWelcomeModel();
            _welcomeWrapper = WrapWelcomeModel(_welcomeModel);
            AddDockable(_documentDock!, _welcomeWrapper);
            SetActiveDockable(_welcomeWrapper);
        }
    }

    public void CloseWindow(string windowName)
    {
        if (windowName == "welcome" && _welcomeWrapper is not null)
        {
            CloseDockable(_welcomeWrapper);
            _welcomeWrapper = null;
        }
    }

    public (string? FilePath, string? WindowName) GetActiveItem()
    {
        var active = _documentDock?.ActiveDockable;
        if (active is Document doc)
        {
            return doc.DataContext switch
            {
                CodeEditorDocumentModel codeModel => (codeModel.FilePath, null),
                WelcomeDocumentModel => (null, "welcome"),
                _ => (null, null)
            };
        }
        return (null, null);
    }

    public void SetActiveItem(string uri, string solutionDirectory)
    {
        if (!DotPilotUri.TryParse(uri, out var parsed)) return;

        if (parsed.Kind == DotPilotUriKind.SolutionFile)
        {
            var absolutePath = Path.GetFullPath(Path.Combine(solutionDirectory, parsed.Path));
            if (_documentWrappers.TryGetValue(absolutePath, out var wrapper))
            {
                _documentDock!.ActiveDockable = wrapper;
            }
        }
        else if (parsed.Kind == DotPilotUriKind.Window && parsed.Path == "welcome" &&
            _welcomeWrapper is not null)
        {
            _documentDock!.ActiveDockable = _welcomeWrapper;
        }
    }

    private sealed class RelayCommand : System.Windows.Input.ICommand
    {
        private readonly Action _execute;

#pragma warning disable CS0067
        public event EventHandler? CanExecuteChanged;
#pragma warning restore CS0067

        public RelayCommand(Action execute) => _execute = execute;
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => _execute();
    }

    private sealed class RelayCommand<T> : System.Windows.Input.ICommand
    {
        private readonly Action<T?> _execute;

#pragma warning disable CS0067
        public event EventHandler? CanExecuteChanged;
#pragma warning restore CS0067

        public RelayCommand(Action<T?> execute) => _execute = execute;
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => _execute((T?)parameter);
    }
}
