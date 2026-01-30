using System.ComponentModel;
using DotPilot.Abstractions.Messaging;
using DotPilot.Models;
using DotPilot.Abstractions.Views;

namespace DotPilot.Presenters;

public class ErrorListPresenter
{
    private readonly IMessenger _messenger;
    private readonly AppModel _appModel;
    private readonly ErrorListModel _model;

    public ErrorListPresenter(
        IErrorListView view,
        IMessenger messenger,
        AppModel appModel,
        ErrorListModel model)
    {
        _messenger = messenger;
        _appModel = appModel;

        _model = model;
        view.DataContext = _model;
        view.Title = "Error List";
        view.Id = "ErrorList";

        view.DiagnosticDoubleClicked += OnDiagnosticDoubleClicked;
        _model.PropertyChanged += OnModelPropertyChanged;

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
        if (e.PropertyName is nameof(ErrorListModel.ShowErrors) or nameof(ErrorListModel.ShowWarnings) or nameof(ErrorListModel.ShowMessages))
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
        _model.Diagnostics.Clear();
        _model.ErrorCount = 0;
        _model.WarningCount = 0;
        _model.MessageCount = 0;
        SyncCountsToAppModel();
    }

    private void AddDiagnostic(DiagnosticInfo diagnostic)
    {
        if (!diagnostic.Visible) return;

        var item = new DiagnosticItemModel(diagnostic);
        item.IsVisible = GetVisibility(item.Severity);

        var insertIndex = FindInsertionIndex(item);
        _model.Diagnostics.Insert(insertIndex, item);

        UpdateCount(diagnostic.Severity, 1);
        SyncCountsToAppModel();
    }

    private int FindInsertionIndex(DiagnosticItemModel item)
    {
        var insertIndex = 0;
        for (var i = 0; i < _model.Diagnostics.Count; i++)
        {
            var existing = _model.Diagnostics[i];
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

        _model.Diagnostics.Clear();
        foreach (var d in sorted)
            _model.Diagnostics.Add(new DiagnosticItemModel(d));

        _model.ErrorCount = visible.Count(d => d.Severity == DiagnosticSeverity.Error);
        _model.WarningCount = visible.Count(d => d.Severity == DiagnosticSeverity.Warning);
        _model.MessageCount = visible.Count(d => d.Severity is DiagnosticSeverity.Info or DiagnosticSeverity.Hidden);

        SyncCountsToAppModel();
        ApplyFilter();
    }

    private void SyncCountsToAppModel()
    {
        if (_appModel.Workspace is not null)
        {
            _appModel.Workspace.Build.ErrorCount = _model.ErrorCount;
            _appModel.Workspace.Build.WarningCount = _model.WarningCount;
        }
    }

    private void ApplyFilter()
    {
        foreach (var item in _model.Diagnostics)
            item.IsVisible = GetVisibility(item.Severity);
    }

    private bool GetVisibility(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Error => _model.ShowErrors,
        DiagnosticSeverity.Warning => _model.ShowWarnings,
        _ => _model.ShowMessages
    };

    private void UpdateCount(DiagnosticSeverity severity, int delta)
    {
        switch (severity)
        {
            case DiagnosticSeverity.Error: _model.ErrorCount += delta; break;
            case DiagnosticSeverity.Warning: _model.WarningCount += delta; break;
            default: _model.MessageCount += delta; break;
        }
    }
}
