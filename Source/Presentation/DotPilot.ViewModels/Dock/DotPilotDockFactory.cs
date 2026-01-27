using Avalonia.Controls;
using Dock.Avalonia.Controls;
using Dock.Model.Avalonia;
using Dock.Model.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;
using DotPilot.Core.Abstractions;
using DotPilot.Core.Abstractions.Services;
using DotPilot.ViewModels.Presenters;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.ViewModels.Dock;

/// <summary>
/// Factory delegate for creating document views. This allows the dock factory
/// to create views without directly referencing the Views assembly.
/// </summary>
public delegate Control? DocumentViewFactory(object viewModel);

public class DotPilotDockFactory : Factory
{
    private readonly IServiceProvider _services;
    private readonly IDocumentService _documentService;
    private readonly DocumentViewFactory _viewFactory;
    private IRootDock? _rootDock;
    private IDocumentDock? _documentDock;

    public DotPilotDockFactory(IServiceProvider services, IDocumentService documentService, DocumentViewFactory viewFactory)
    {
        _services = services;
        _documentService = documentService;
        _viewFactory = viewFactory;
    }

    public IDocumentDock? DocumentDock => _documentDock;

    public override IRootDock CreateLayout()
    {
        // Get presenters (they create and configure their views)
        var solutionExplorerPresenter = _services.GetRequiredService<SolutionExplorerPresenter>();
        var errorListPresenter = _services.GetRequiredService<ErrorListPresenter>();
        var buildOutputPresenter = _services.GetRequiredService<BuildOutputPresenter>();
        var debugOutputPresenter = _services.GetRequiredService<DebugOutputPresenter>();
        var callStackPresenter = _services.GetRequiredService<CallStackPresenter>();
        var localsPresenter = _services.GetRequiredService<LocalsPresenter>();

        // Create thin dock wrappers with presenter views as content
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

        var welcomeDocument = _services.GetRequiredService<WelcomeDocumentViewModel>();
        welcomeDocument.Id = "Welcome";
        welcomeDocument.Title = "Welcome";
        welcomeDocument.Content = _viewFactory(welcomeDocument);

        _documentDock = new DocumentDock
        {
            Id = "DocumentDock",
            Title = "Documents",
            IsCollapsable = false,
            Proportion = 0.7,
            VisibleDockables = CreateList<IDockable>(welcomeDocument),
            ActiveDockable = welcomeDocument,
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
    }

    public override void RemoveDockable(IDockable dockable, bool collapse)
    {
        if (dockable is CodeEditorDocumentViewModel doc)
        {
            _ = _documentService.CloseDocumentAsync(doc.FilePath);
        }

        base.RemoveDockable(dockable, collapse);
    }

    public void OpenDocument(CodeEditorDocumentViewModel document)
    {
        if (_documentDock is null) return;

        var existing = _documentDock.VisibleDockables?
            .OfType<CodeEditorDocumentViewModel>()
            .FirstOrDefault(d => d.FilePath == document.FilePath);

        if (existing is not null)
        {
            _documentDock.ActiveDockable = existing;
            return;
        }

        // Set the view as Content for Dock.Model.Avalonia
        document.Content = _viewFactory(document);

        AddDockable(_documentDock, document);
        SetActiveDockable(document);
        SetFocusedDockable(_documentDock, document);
    }

    public CodeEditorDocumentViewModel? GetActiveDocumentViewModel()
    {
        return _documentDock?.ActiveDockable as CodeEditorDocumentViewModel;
    }

    public CodeEditorDocumentViewModel? GetDocumentViewModel(string filePath)
    {
        return _documentDock?.VisibleDockables?
            .OfType<CodeEditorDocumentViewModel>()
            .FirstOrDefault(d => d.FilePath == filePath);
    }

    public IEnumerable<CodeEditorDocumentViewModel> GetAllDocumentViewModels()
    {
        return _documentDock?.VisibleDockables?
            .OfType<CodeEditorDocumentViewModel>() ?? [];
    }

    public void CloseDocument(string filePath)
    {
        if (_documentDock is null) return;

        var document = _documentDock.VisibleDockables?
            .OfType<CodeEditorDocumentViewModel>()
            .FirstOrDefault(d => d.FilePath == filePath);

        if (document is not null)
        {
            CloseDockable(document);
        }
    }

    public void CloseAllDocuments()
    {
        if (_documentDock is null) return;

        var documents = _documentDock.VisibleDockables?
            .OfType<CodeEditorDocumentViewModel>()
            .ToList() ?? [];

        foreach (var doc in documents)
        {
            CloseDockable(doc);
        }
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
            if (dockable is WelcomeDocumentViewModel)
                yield return "welcome";
        }
    }

    public void OpenWindow(string windowName)
    {
        if (windowName == "welcome")
        {
            var existing = _documentDock?.VisibleDockables?.OfType<WelcomeDocumentViewModel>().FirstOrDefault();
            if (existing is not null)
            {
                _documentDock!.ActiveDockable = existing;
                return;
            }

            var welcome = _services.GetRequiredService<WelcomeDocumentViewModel>();
            welcome.Id = "Welcome";
            welcome.Title = "Welcome";
            welcome.Content = _viewFactory(welcome);
            AddDockable(_documentDock!, welcome);
            SetActiveDockable(welcome);
        }
    }

    public void CloseWindow(string windowName)
    {
        if (windowName == "welcome")
        {
            var toClose = _documentDock?.VisibleDockables?.OfType<WelcomeDocumentViewModel>().FirstOrDefault();
            if (toClose is not null)
                CloseDockable(toClose);
        }
    }

    public (string? FilePath, string? WindowName) GetActiveItem()
    {
        var active = _documentDock?.ActiveDockable;
        return active switch
        {
            CodeEditorDocumentViewModel doc => (doc.FilePath, null),
            WelcomeDocumentViewModel => (null, "welcome"),
            _ => (null, null)
        };
    }

    public void SetActiveItem(string uri, string solutionDirectory)
    {
        if (!DotPilotUri.TryParse(uri, out var parsed)) return;

        if (parsed.Kind == DotPilotUriKind.SolutionFile)
        {
            var absolutePath = Path.GetFullPath(Path.Combine(solutionDirectory, parsed.Path));
            var doc = GetDocumentViewModel(absolutePath);
            if (doc is not null)
                _documentDock!.ActiveDockable = doc;
        }
        else if (parsed.Kind == DotPilotUriKind.Window && parsed.Path == "welcome")
        {
            var welcome = _documentDock?.VisibleDockables?.OfType<WelcomeDocumentViewModel>().FirstOrDefault();
            if (welcome is not null)
                _documentDock!.ActiveDockable = welcome;
        }
    }
}
