using System.ComponentModel;
using Avalonia.Threading;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Mvp;
using DotPilot.Core.Abstractions.Mvp.Models;
using DotPilot.Core.Abstractions.Mvp.Views;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Core.Messaging;

namespace DotPilot.ViewModels.Presenters;

public class ErrorListPresenter : IPresenter<IErrorListView, ErrorListModel>
{
    private readonly IDiagnosticsService _diagnosticsService;
    private readonly IMessenger _messenger;
    private readonly AppModel _appModel;

    public IErrorListView View { get; }
    public ErrorListModel Model { get; }
    IView IPresenter.View => View;

    public ErrorListPresenter(
        IViewFactory viewFactory,
        IDiagnosticsService diagnosticsService,
        IMessenger messenger,
        AppModel appModel)
    {
        _diagnosticsService = diagnosticsService;
        _messenger = messenger;
        _appModel = appModel;

        Model = new ErrorListModel();
        View = viewFactory.Create<IErrorListView>();
        View.DataContext = Model;
        View.Title = "Error List";
        View.Id = "ErrorList";

        View.DiagnosticDoubleClicked += OnDiagnosticDoubleClicked;
        Model.PropertyChanged += OnModelPropertyChanged;

        _diagnosticsService.DiagnosticsChanged += OnDiagnosticsChanged;
        _diagnosticsService.DiagnosticAdded += OnDiagnosticAdded;
        _diagnosticsService.DiagnosticsCleared += OnDiagnosticsCleared;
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

    private void OnDiagnosticsChanged(object? sender, DiagnosticsChangedEventArgs e)
    {
        Dispatcher.UIThread.Post(() => UpdateDiagnostics(e.Diagnostics));
    }

    private void OnDiagnosticAdded(object? sender, DiagnosticAddedEventArgs e)
    {
        Dispatcher.UIThread.Post(() => AddDiagnostic(e.Diagnostic));
    }

    private void OnDiagnosticsCleared(object? sender, DiagnosticsClearedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Model.Diagnostics.Clear();
            Model.ErrorCount = 0;
            Model.WarningCount = 0;
            Model.MessageCount = 0;
            SyncCountsToAppModel();
        });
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
