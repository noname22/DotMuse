using System.ComponentModel;
using Avalonia.Controls;
using Dock.Avalonia.Controls;
using Dock.Model.Avalonia;
using Dock.Model.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Views;
using DotPilot.Core.Messaging;
using DotPilot.Ui.Models.Documents;
using DotPilot.Ui.Presenters.Presenters;
using DotPilot.Ui.Views.Documents;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Ui.Views.Dock;

public class DotPilotDockFactory : Factory, IDocumentDockService
{
    private readonly IServiceProvider _services;
    private readonly IDocumentService _documentService;
    private readonly IMessenger _messenger;
    private readonly IRecentSolutionsService _recentSolutionsService;
    private IRootDock? _rootDock;
    private IDocumentDock? _documentDock;

    private readonly Dictionary<string, Document> _documentWrappers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CodeEditorDocumentModel> _documentModels = new(StringComparer.OrdinalIgnoreCase);
    private WelcomeDocumentModel? _welcomeModel;
    private Document? _welcomeWrapper;

    public DotPilotDockFactory(
        IServiceProvider services,
        IDocumentService documentService,
        IMessenger messenger,
        IRecentSolutionsService recentSolutionsService)
    {
        _services = services;
        _documentService = documentService;
        _messenger = messenger;
        _recentSolutionsService = recentSolutionsService;
    }

    public IDocumentDock? DocumentDock => _documentDock;
    public object Layout => _rootDock!;
    public event EventHandler? ActiveDocumentChanged;

    public override IRootDock CreateLayout()
    {
        var solutionExplorerPresenter = _services.GetRequiredService<SolutionExplorerPresenter>();
        var errorListPresenter = _services.GetRequiredService<ErrorListPresenter>();
        var buildOutputPresenter = _services.GetRequiredService<BuildOutputPresenter>();
        var debugOutputPresenter = _services.GetRequiredService<DebugOutputPresenter>();
        var callStackPresenter = _services.GetRequiredService<CallStackPresenter>();
        var localsPresenter = _services.GetRequiredService<LocalsPresenter>();

        var solutionExplorer = new Tool
        {
            Id = solutionExplorerPresenter.View.Id,
            Title = solutionExplorerPresenter.View.Title,
            Content = solutionExplorerPresenter.View as Control,
            CanClose = true,
            CanPin = true,
            CanFloat = true
        };

        var errorList = new Tool
        {
            Id = errorListPresenter.View.Id,
            Title = errorListPresenter.View.Title,
            Content = errorListPresenter.View as Control,
            CanClose = true,
            CanPin = true,
            CanFloat = true
        };

        var buildOutput = new Tool
        {
            Id = buildOutputPresenter.View.Id,
            Title = buildOutputPresenter.View.Title,
            Content = buildOutputPresenter.View as Control,
            CanClose = true,
            CanPin = true,
            CanFloat = true
        };

        var debugOutput = new Tool
        {
            Id = debugOutputPresenter.View.Id,
            Title = debugOutputPresenter.View.Title,
            Content = debugOutputPresenter.View as Control,
            CanClose = true,
            CanPin = true,
            CanFloat = true
        };

        var callStack = new Tool
        {
            Id = callStackPresenter.View.Id,
            Title = callStackPresenter.View.Title,
            Content = callStackPresenter.View as Control,
            CanClose = true,
            CanPin = true,
            CanFloat = true
        };

        var locals = new Tool
        {
            Id = localsPresenter.View.Id,
            Title = localsPresenter.View.Title,
            Content = localsPresenter.View as Control,
            CanClose = true,
            CanPin = true,
            CanFloat = true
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
            ActiveDocumentChanged?.Invoke(this, EventArgs.Empty);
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
        _recentSolutionsService.RecentSolutionsChanged += (_, _) => RefreshWelcomeRecentSolutions(model);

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

    private Document WrapWelcomeModel(WelcomeDocumentModel model)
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

    private Document WrapCodeEditorModel(CodeEditorDocumentModel model)
    {
        var view = new CodeEditorDocumentView();

        if (view is IServiceConsumer consumer)
        {
            consumer.InjectServices(_services);
        }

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
            if (e.PropertyName == nameof(CodeEditorDocumentModel.Title))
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
        else if (parsed.Kind == DotPilotUriKind.Window && parsed.Path == "welcome")
        {
            if (_welcomeWrapper is not null)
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
