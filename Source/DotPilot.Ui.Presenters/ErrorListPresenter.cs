using System.ComponentModel;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions;
using DotPilot.Ui.Models;
using DotPilot.Abstractions.Views;
using DotPilot.Ui.Abstractions.Models;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Core.Messaging;

namespace DotPilot.Ui.Presenters;

public class ErrorListPresenter : IPresenter<IErrorListView, ErrorListModel>
{
    private readonly IMessenger _messenger;
    private readonly AppModel _appModel;

    public IErrorListView View { get; }
    public ErrorListModel Model { get; }
    IView IPresenter.View => View;

    public ErrorListPresenter(
        IViewFactory viewFactory,
        IMessenger messenger,
        AppModel appModel)
    {
        _messenger = messenger;
        _appModel = appModel;

        Model = new ErrorListModel();
        View = viewFactory.Create<IErrorListView>();
        View.DataContext = Model;
        View.Title = "Error List";
        View.Id = "ErrorList";

        View.DiagnosticDoubleClicked += OnDiagnosticDoubleClicked;
        Model.PropertyChanged += OnModelPropertyChanged;

        messenger.Register<DiagnosticsChangedMessage>(this, OnDiagnosticsChanged, ThreadOption.UIThread);
        messenger.Register<DiagnosticAddedMessage>(this, OnDiagnosticAdded, ThreadOption.UIThread);
        messenger.Register<DiagnosticsClearedMessage>(this, OnDiagnosticsCleared, ThreadOption.UIThread);
    }

    private void OnDiagnosticDoubleClicked(object? sender, DiagnosticItemModel item)
    {
        var location = new Location(
            item.FilePath,
            item.StartLine,
            item.StartColumn,
            item.EndLine,
            item.EndColumn);
        _messenger.Send(new NavigateToLocationMessage(location));
    }

    private void OnModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(Model.ShowErrors) or nameof(Model.ShowWarnings) or nameof(Model.ShowMessages))
        {
            ApplyFilter();
        }
    }

    private void OnDiagnosticsChanged(DiagnosticsChangedMessage msg)
    {
        UpdateDiagnostics(msg.Diagnostics);
    }

    private void OnDiagnosticAdded(DiagnosticAddedMessage msg)
    {
        AddDiagnostic(msg.Diagnostic);
    }

    private void OnDiagnosticsCleared(DiagnosticsClearedMessage msg)
    {
        Model.Diagnostics.Clear();
        Model.ErrorCount = 0;
        Model.WarningCount = 0;
        Model.MessageCount = 0;
        SyncCountsToAppModel();
    }

    private void AddDiagnostic(DiagnosticInfo diagnostic)
    {
        if (!diagnostic.Visible) return;

        var item = new DiagnosticItemModel(diagnostic);
        item.IsVisible = GetVisibility(item.Severity);

        var insertIndex = FindInsertionIndex(item);
        Model.Diagnostics.Insert(insertIndex, item);

        UpdateCount(diagnostic.Severity, 1);
        SyncCountsToAppModel();
    }

    private int FindInsertionIndex(DiagnosticItemModel item)
    {
        var insertIndex = 0;
        for (var i = 0; i < Model.Diagnostics.Count; i++)
        {
            var existing = Model.Diagnostics[i];
            if (existing.Severity > item.Severity)
            {
                insertIndex = i + 1;
            }
            else if (existing.Severity == item.Severity)
            {
                var fileCompare = string.Compare(existing.FilePath, item.FilePath, StringComparison.Ordinal);
                if (fileCompare < 0 ||
                    (fileCompare == 0 && existing.StartLine < item.StartLine) ||
                    (fileCompare == 0 && existing.StartLine == item.StartLine && existing.StartColumn <= item.StartColumn))
                {
                    insertIndex = i + 1;
                }
                else break;
            }
            else break;
        }
        return insertIndex;
    }

    private void UpdateDiagnostics(IReadOnlyList<DiagnosticInfo> diagnostics)
    {
        var visible = diagnostics.Where(d => d.Visible).ToList();

        var sorted = visible
            .OrderByDescending(d => d.Severity)
            .ThenBy(d => d.FilePath)
            .ThenBy(d => d.StartLine)
            .ThenBy(d => d.StartColumn);

        Model.Diagnostics.Clear();
        foreach (var d in sorted)
            Model.Diagnostics.Add(new DiagnosticItemModel(d));

        Model.ErrorCount = visible.Count(d => d.Severity == DiagnosticSeverity.Error);
        Model.WarningCount = visible.Count(d => d.Severity == DiagnosticSeverity.Warning);
        Model.MessageCount = visible.Count(d => d.Severity is DiagnosticSeverity.Info or DiagnosticSeverity.Hidden);

        SyncCountsToAppModel();
        ApplyFilter();
    }

    private void SyncCountsToAppModel()
    {
        if (_appModel.Workspace is not null)
        {
            _appModel.Workspace.Build.ErrorCount = Model.ErrorCount;
            _appModel.Workspace.Build.WarningCount = Model.WarningCount;
        }
    }

    private void ApplyFilter()
    {
        foreach (var item in Model.Diagnostics)
            item.IsVisible = GetVisibility(item.Severity);
    }

    private bool GetVisibility(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Error => Model.ShowErrors,
        DiagnosticSeverity.Warning => Model.ShowWarnings,
        _ => Model.ShowMessages
    };

    private void UpdateCount(DiagnosticSeverity severity, int delta)
    {
        switch (severity)
        {
            case DiagnosticSeverity.Error: Model.ErrorCount += delta; break;
            case DiagnosticSeverity.Warning: Model.WarningCount += delta; break;
            default: Model.MessageCount += delta; break;
        }
    }
}
