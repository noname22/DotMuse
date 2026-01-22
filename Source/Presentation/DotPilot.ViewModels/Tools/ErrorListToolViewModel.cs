using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.ViewModels.Dock;

namespace DotPilot.ViewModels.Tools;

public partial class ErrorListToolViewModel : ToolViewModelBase
{
    private readonly IMessenger _messenger;

    [ObservableProperty]
    private ObservableCollection<DiagnosticItemViewModel> _diagnostics = [];

    [ObservableProperty]
    private bool _showErrors = true;

    [ObservableProperty]
    private bool _showWarnings = true;

    [ObservableProperty]
    private bool _showMessages = true;

    [ObservableProperty]
    private int _errorCount;

    [ObservableProperty]
    private int _warningCount;

    [ObservableProperty]
    private int _messageCount;

    public ErrorListToolViewModel(
        IDiagnosticsService diagnosticsService,
        IMessenger messenger)
    {
        _messenger = messenger;

        diagnosticsService.DiagnosticsChanged += OnDiagnosticsChanged;
        diagnosticsService.DiagnosticAdded += OnDiagnosticAdded;
        diagnosticsService.DiagnosticsCleared += OnDiagnosticsCleared;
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
            Diagnostics.Clear();
            ErrorCount = 0;
            WarningCount = 0;
            MessageCount = 0;
        });
    }

    private void AddDiagnostic(DiagnosticInfo diagnostic)
    {
        if (!diagnostic.Visible) return;

        var vm = new DiagnosticItemViewModel(diagnostic);
        vm.IsVisible = diagnostic.Severity switch
        {
            DiagnosticSeverity.Error => ShowErrors,
            DiagnosticSeverity.Warning => ShowWarnings,
            _ => ShowMessages
        };

        // Find correct insertion index to maintain sort order (severity desc, then file, line, column asc)
        var insertIndex = 0;
        for (var i = 0; i < Diagnostics.Count; i++)
        {
            var existing = Diagnostics[i];
            if (existing.Severity > vm.Severity)
            {
                insertIndex = i + 1;
            }
            else if (existing.Severity == vm.Severity)
            {
                var fileCompare = string.Compare(existing.FilePath, vm.FilePath, StringComparison.Ordinal);
                if (fileCompare < 0 ||
                    (fileCompare == 0 && existing.StartLine < vm.StartLine) ||
                    (fileCompare == 0 && existing.StartLine == vm.StartLine && existing.StartColumn <= vm.StartColumn))
                {
                    insertIndex = i + 1;
                }
                else
                {
                    break;
                }
            }
            else
            {
                break;
            }
        }
        Diagnostics.Insert(insertIndex, vm);

        switch (diagnostic.Severity)
        {
            case DiagnosticSeverity.Error:
                ErrorCount++;
                break;
            case DiagnosticSeverity.Warning:
                WarningCount++;
                break;
            default:
                MessageCount++;
                break;
        }
    }

    private void UpdateDiagnostics(IReadOnlyList<DiagnosticInfo> diagnostics)
    {
        var visibleDiagnostics = diagnostics.Where(d => d.Visible).ToList();

        var sorted = visibleDiagnostics
            .OrderByDescending(d => d.Severity)
            .ThenBy(d => d.FilePath)
            .ThenBy(d => d.StartLine)
            .ThenBy(d => d.StartColumn);

        Diagnostics = new ObservableCollection<DiagnosticItemViewModel>(
            sorted.Select(d => new DiagnosticItemViewModel(d)));

        ErrorCount = visibleDiagnostics.Count(d => d.Severity == DiagnosticSeverity.Error);
        WarningCount = visibleDiagnostics.Count(d => d.Severity == DiagnosticSeverity.Warning);
        MessageCount = visibleDiagnostics.Count(d => d.Severity is DiagnosticSeverity.Info or DiagnosticSeverity.Hidden);

        ApplyFilter();
    }

    partial void OnShowErrorsChanged(bool value) => ApplyFilter();
    partial void OnShowWarningsChanged(bool value) => ApplyFilter();
    partial void OnShowMessagesChanged(bool value) => ApplyFilter();

    private void ApplyFilter()
    {
        foreach (var diag in Diagnostics)
        {
            diag.IsVisible = diag.Severity switch
            {
                DiagnosticSeverity.Error => ShowErrors,
                DiagnosticSeverity.Warning => ShowWarnings,
                _ => ShowMessages
            };
        }
    }

    [RelayCommand]
    private void NavigateToDiagnostic(DiagnosticItemViewModel? item)
    {
        if (item is null) return;

        var location = new Location(
            item.FilePath,
            item.StartLine,
            item.StartColumn,
            item.EndLine,
            item.EndColumn);

        _messenger.Send(new NavigateToLocationMessage(location));
    }
}

public partial class DiagnosticItemViewModel : ObservableObject
{
    public string Id { get; }
    public string Message { get; }
    public DiagnosticSeverity Severity { get; }
    public string FilePath { get; }
    public string FileName { get; }
    public int StartLine { get; }
    public int StartColumn { get; }
    public int EndLine { get; }
    public int EndColumn { get; }
    public string? ProjectName { get; }
    public string OriginalLine { get; }
    public long SequenceNumber { get; }

    public string SeverityColor => Severity switch
    {
        DiagnosticSeverity.Error => "#F14C4C",
        DiagnosticSeverity.Warning => "#CCA700",
        _ => "#3794FF"
    };

    public Material.Icons.MaterialIconKind SeverityIcon => Severity switch
    {
        DiagnosticSeverity.Error => Material.Icons.MaterialIconKind.AlertCircle,
        DiagnosticSeverity.Warning => Material.Icons.MaterialIconKind.Alert,
        _ => Material.Icons.MaterialIconKind.Information
    };

    [ObservableProperty]
    private bool _isVisible = true;

    public DiagnosticItemViewModel(DiagnosticInfo diagnostic)
    {
        Id = diagnostic.Id;
        Message = diagnostic.Message;
        Severity = diagnostic.Severity;
        FilePath = diagnostic.FilePath;
        FileName = Path.GetFileName(diagnostic.FilePath);
        StartLine = diagnostic.StartLine;
        StartColumn = diagnostic.StartColumn;
        EndLine = diagnostic.EndLine;
        EndColumn = diagnostic.EndColumn;
        ProjectName = diagnostic.ProjectName;
        OriginalLine = diagnostic.OriginalLine ?? $"{FilePath}({StartLine},{StartColumn}): {Severity.ToString().ToLowerInvariant()} {Id}: {Message}";
        SequenceNumber = diagnostic.SequenceNumber;
    }
}
