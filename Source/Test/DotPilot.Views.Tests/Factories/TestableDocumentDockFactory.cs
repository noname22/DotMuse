using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Dock.Model.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Messaging;
using DotPilot.Abstractions.Views;
using DotPilot.Models;
using DotPilot.Services;
using DotPilot.Views.Factories;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace DotPilot.Views.Tests.Factories;

[SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Mock objects don't need disposal")]
public class TestableDocumentDockFactory : DocumentDockFactory
{
    private readonly IDocumentDock _testDocumentDock;
    private readonly IRootDock _testRootDock;

    public TestableDocumentDockFactory(
        IDocumentService documentService,
        IMessenger messenger,
        IRecentSolutionsService recentSolutionsService)
        : base(
            CreateMockView<ISolutionExplorerView>(),
            CreateMockView<IErrorListView>(),
            CreateMockView<IOutputView>(),
            CreateMockView<IOutputView>(),
            CreateMockView<ICallStackView>(),
            CreateMockView<ILocalsView>(),
            documentService,
            messenger,
            recentSolutionsService,
            CreateMock<ICodeEditorFactory>(),
            new WorkspaceManager(NullLogger<WorkspaceManager>.Instance),
            CreateMock<IBreakpointService>(),
            CreateMock<IRoslynBackgroundWorkService>(),
            CreateMock<IDebugService>(),
            CreateMock<IDiagnosticsService>())
    {
        _testDocumentDock = new DocumentDock
        {
            Id = "DocumentDock",
            Title = "Documents",
            IsCollapsable = false,
            VisibleDockables = CreateList<IDockable>(),
            CanCreateDocument = false
        };

        _testRootDock = new RootDock
        {
            Id = "RootDock",
            Title = "Root",
            IsCollapsable = false,
            VisibleDockables = CreateList<IDockable>(_testDocumentDock),
            ActiveDockable = _testDocumentDock,
            DefaultDockable = _testDocumentDock
        };

        SetParentFields();
    }

    private void SetParentFields()
    {
        var baseType = typeof(DocumentDockFactory);
        var rootDockField = baseType.GetField("_rootDock", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var documentDockField = baseType.GetField("_documentDock", BindingFlags.NonPublic | BindingFlags.Instance)!;

        rootDockField.SetValue(this, _testRootDock);
        documentDockField.SetValue(this, _testDocumentDock);
    }

    private static T CreateMock<T>() where T : class => new Mock<T>().Object;

    private static T CreateMockView<T>() where T : class, IDockableView
    {
        var mock = new Mock<T>();
        mock.Setup(v => v.Id).Returns(typeof(T).Name);
        mock.Setup(v => v.Title).Returns(typeof(T).Name);
        mock.Setup(v => v.CanClose).Returns(true);
        mock.Setup(v => v.CanFloat).Returns(true);
        mock.Setup(v => v.CanPin).Returns(true);
        return mock.Object;
    }

    public override IRootDock CreateLayout()
    {
        return _testRootDock;
    }

    public new IDocumentDock? DocumentDock => _testDocumentDock;

    protected override Document WrapCodeEditorModel(CodeEditorDocumentModel model)
    {
        var doc = new Document
        {
            Id = model.Id,
            Title = model.Title,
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

    protected override Document WrapWelcomeModel(WelcomeDocumentModel model)
    {
        var doc = new Document
        {
            Id = model.Id,
            Title = model.Title,
            DataContext = model,
            CanClose = true,
            CanFloat = false
        };

        return doc;
    }

    public void Initialize()
    {
        InitLayout(_testRootDock);
    }

    public override void RemoveDockable(IDockable dockable, bool collapse)
    {
        if (dockable is Document doc && doc.DataContext is CodeEditorDocumentModel model)
        {
            OnCodeEditorDocumentRemoved(model);
        }

        base.RemoveDockable(dockable, collapse);
    }

    protected virtual void OnCodeEditorDocumentRemoved(CodeEditorDocumentModel model)
    {
        var baseType = typeof(DocumentDockFactory);
        var documentServiceField = baseType.GetField("_documentService", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var documentModelsField = baseType.GetField("_documentModels", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var documentWrappersField = baseType.GetField("_documentWrappers", BindingFlags.NonPublic | BindingFlags.Instance)!;

        var documentService = (IDocumentService)documentServiceField.GetValue(this)!;
        var documentModels = (Dictionary<string, CodeEditorDocumentModel>)documentModelsField.GetValue(this)!;
        var documentWrappers = (Dictionary<string, Document>)documentWrappersField.GetValue(this)!;

        _ = documentService.CloseDocumentAsync(model.FilePath);
        documentModels.Remove(model.FilePath);
        documentWrappers.Remove(model.FilePath);
    }
}
