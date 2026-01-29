using System.Reflection;
using Dock.Model.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Ui.Models.Documents;
using DotPilot.Ui.Views.Dock;

namespace DotPilot.Ui.Views.Tests.Dock;

public class TestableDotPilotDockFactory : DotPilotDockFactory
{
    private readonly IDocumentDock _testDocumentDock;
    private readonly IRootDock _testRootDock;

    public TestableDotPilotDockFactory(
        IDocumentService documentService,
        IMessenger messenger,
        IRecentSolutionsService recentSolutionsService)
        : base(CreateMinimalServiceProvider(), documentService, messenger, recentSolutionsService)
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
        var baseType = typeof(DotPilotDockFactory);
        var rootDockField = baseType.GetField("_rootDock", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var documentDockField = baseType.GetField("_documentDock", BindingFlags.NonPublic | BindingFlags.Instance)!;

        rootDockField.SetValue(this, _testRootDock);
        documentDockField.SetValue(this, _testDocumentDock);
    }

    private static IServiceProvider CreateMinimalServiceProvider()
    {
        return new MinimalServiceProvider();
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
            if (e.PropertyName == nameof(CodeEditorDocumentModel.Title))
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
        var baseType = typeof(DotPilotDockFactory);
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

    private sealed class MinimalServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType)
        {
            return null;
        }
    }
}
