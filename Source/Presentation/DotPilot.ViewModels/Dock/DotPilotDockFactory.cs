using Dock.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.Mvvm;
using Dock.Model.Mvvm.Controls;
using DotPilot.Core.Abstractions;
using DotPilot.Core.Abstractions.Services;
using DotPilot.ViewModels.Tools;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.ViewModels.Dock;

public class DotPilotDockFactory : Factory
{
    private readonly IServiceProvider _services;
    private readonly IDocumentService _documentService;
    private IRootDock? _rootDock;
    private IDocumentDock? _documentDock;

    public DotPilotDockFactory(IServiceProvider services, IDocumentService documentService)
    {
        _services = services;
        _documentService = documentService;
    }

    public IDocumentDock? DocumentDock => _documentDock;

    public override IRootDock CreateLayout()
    {
        var solutionExplorer = _services.GetRequiredService<SolutionExplorerToolViewModel>();
        solutionExplorer.Id = "SolutionExplorer";
        solutionExplorer.Title = "Solution Explorer";

        var errorList = _services.GetRequiredService<ErrorListToolViewModel>();
        errorList.Id = "ErrorList";
        errorList.Title = "Error List";

        var buildOutput = _services.GetRequiredService<BuildOutputToolViewModel>();
        buildOutput.Id = "BuildOutput";
        buildOutput.Title = "Build Output";

        var debugOutput = _services.GetRequiredService<DebugOutputToolViewModel>();
        debugOutput.Id = "DebugOutput";
        debugOutput.Title = "Debug Output";

        var callStack = _services.GetRequiredService<CallStackToolViewModel>();
        callStack.Id = "CallStack";
        callStack.Title = "Call Stack";

        var locals = _services.GetRequiredService<LocalsToolViewModel>();
        locals.Id = "Locals";
        locals.Title = "Locals";

        var welcomeDocument = _services.GetRequiredService<WelcomeDocumentViewModel>();
        welcomeDocument.Id = "Welcome";
        welcomeDocument.Title = "Welcome";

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
        ContextLocator = new Dictionary<string, Func<object?>>
        {
            ["SolutionExplorer"] = () => _services.GetService<SolutionExplorerToolViewModel>(),
            ["ErrorList"] = () => _services.GetService<ErrorListToolViewModel>(),
            ["BuildOutput"] = () => _services.GetService<BuildOutputToolViewModel>(),
            ["DebugOutput"] = () => _services.GetService<DebugOutputToolViewModel>(),
            ["CallStack"] = () => _services.GetService<CallStackToolViewModel>(),
            ["Locals"] = () => _services.GetService<LocalsToolViewModel>()
        };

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
