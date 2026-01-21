using System.Collections.Concurrent;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Workspace;
using Microsoft.CodeAnalysis;
using Microsoft.Extensions.Logging;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;
using ModelDiagnosticSeverity = DotPilot.Core.Abstractions.Models.DiagnosticSeverity;

namespace DotPilot.LanguageServices;

public sealed class DiagnosticsService : IDiagnosticsService, IDisposable
{
    private readonly WorkspaceManager _workspaceManager;
    private readonly IBuildService _buildService;
    private readonly ILogger<DiagnosticsService> _logger;
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _pendingAnalysis = new();
    private readonly List<DiagnosticInfo> _liveDiagnostics = [];
    private readonly List<DiagnosticInfo> _buildDiagnostics = [];
    private readonly object _lock = new();
    private readonly TimeSpan _debounceDelay = TimeSpan.FromMilliseconds(500);
    private bool _isBuildActive;

    public bool IsBuildActive
    {
        get
        {
            lock (_lock)
            {
                return _isBuildActive;
            }
        }
    }

    public IReadOnlyList<DiagnosticInfo> CurrentDiagnostics
    {
        get
        {
            lock (_lock)
            {
                return _isBuildActive || _buildDiagnostics.Count > 0
                    ? [.. _buildDiagnostics]
                    : [.. _liveDiagnostics];
            }
        }
    }

    public event EventHandler<DiagnosticsChangedEventArgs>? DiagnosticsChanged;
    public event EventHandler<DiagnosticAddedEventArgs>? DiagnosticAdded;
    public event EventHandler<DiagnosticsClearedEventArgs>? DiagnosticsCleared;

    public DiagnosticsService(
        WorkspaceManager workspaceManager,
        IBuildService buildService,
        ILogger<DiagnosticsService> logger)
    {
        _workspaceManager = workspaceManager;
        _buildService = buildService;
        _logger = logger;

        _workspaceManager.DocumentChanged += OnDocumentChanged;
        _buildService.BuildStarted += OnBuildStarted;
        _buildService.DiagnosticReceived += OnDiagnosticReceived;
        _buildService.BuildCompleted += OnBuildCompleted;
    }

    private void OnDocumentChanged(object? sender, Workspace.DocumentChangedEventArgs e)
    {
        var document = _workspaceManager.CurrentSolution?.GetDocument(e.DocumentId);
        if (document?.FilePath is not null)
        {
            InvalidateDocument(document.FilePath);
        }
    }

    private void OnBuildStarted(object? sender, BuildStartedEventArgs e)
    {
        lock (_lock)
        {
            _isBuildActive = true;
            _buildDiagnostics.Clear();
            _liveDiagnostics.Clear();
        }

        DiagnosticsCleared?.Invoke(this, new DiagnosticsClearedEventArgs());
    }

    private void OnDiagnosticReceived(object? sender, DiagnosticReceivedEventArgs e)
    {
        var buildDiagnostic = e.Diagnostic with { Source = DiagnosticSource.Build };

        lock (_lock)
        {
            _buildDiagnostics.Add(buildDiagnostic);
        }

        DiagnosticAdded?.Invoke(this, new DiagnosticAddedEventArgs(buildDiagnostic));
    }

    private void OnBuildCompleted(object? sender, BuildCompletedEventArgs e)
    {
        lock (_lock)
        {
            _isBuildActive = false;
            _buildDiagnostics.Clear();
            _buildDiagnostics.AddRange(e.Result.Diagnostics.Select(d => d with { Source = DiagnosticSource.Build }));
        }

        DiagnosticsChanged?.Invoke(this, new DiagnosticsChangedEventArgs(CurrentDiagnostics));
    }

    public void InvalidateDocument(string filePath)
    {
        lock (_lock)
        {
            if (_isBuildActive)
            {
                return;
            }
        }

        if (_pendingAnalysis.TryRemove(filePath, out var existingCts))
        {
            existingCts.Cancel();
            existingCts.Dispose();
        }

        var cts = new CancellationTokenSource();
        _pendingAnalysis[filePath] = cts;

        _ = AnalyzeWithDebounceAsync(filePath, cts.Token);
    }

    private async Task AnalyzeWithDebounceAsync(string filePath, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(_debounceDelay, cancellationToken);

            lock (_lock)
            {
                if (_isBuildActive)
                {
                    return;
                }

                _buildDiagnostics.RemoveAll(d =>
                    string.Equals(d.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
            }

            var diagnostics = await GetDiagnosticsAsync(filePath, cancellationToken);

            lock (_lock)
            {
                if (_isBuildActive)
                {
                    return;
                }

                _liveDiagnostics.RemoveAll(d =>
                    string.Equals(d.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
                _liveDiagnostics.AddRange(diagnostics);
            }

            DiagnosticsChanged?.Invoke(this, new DiagnosticsChangedEventArgs(CurrentDiagnostics, filePath));
        }
        catch (OperationCanceledException)
        {
            // Expected when document changes again before analysis completes
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing document: {FilePath}", filePath);
        }
        finally
        {
            _pendingAnalysis.TryRemove(filePath, out _);
        }
    }

    public async Task<IReadOnlyList<DiagnosticInfo>> GetDiagnosticsAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        var document = _workspaceManager.GetDocument(filePath);
        if (document is null) return [];

        var semanticModel = await document.GetSemanticModelAsync(cancellationToken);
        if (semanticModel is null) return [];

        var roslynDiagnostics = semanticModel.GetDiagnostics(cancellationToken: cancellationToken);

        return roslynDiagnostics
            .Where(d => d.Location.IsInSource)
            .Select(MapDiagnostic)
            .ToList();
    }

    public async Task<IReadOnlyList<DiagnosticInfo>> GetAllDiagnosticsAsync(CancellationToken cancellationToken = default)
    {
        var solution = _workspaceManager.CurrentSolution;
        if (solution is null) return [];

        var allDiagnostics = new List<DiagnosticInfo>();

        foreach (var project in solution.Projects)
        {
            var compilation = await project.GetCompilationAsync(cancellationToken);
            if (compilation is null) continue;

            var projectDiagnostics = compilation.GetDiagnostics(cancellationToken)
                .Where(d => d.Location.IsInSource)
                .Select(MapDiagnostic);

            allDiagnostics.AddRange(projectDiagnostics);
        }

        lock (_lock)
        {
            _liveDiagnostics.Clear();
            _liveDiagnostics.AddRange(allDiagnostics);
        }

        DiagnosticsChanged?.Invoke(this, new DiagnosticsChangedEventArgs(allDiagnostics));

        return allDiagnostics;
    }

    public IReadOnlyList<DiagnosticInfo> GetDiagnosticsForFile(string filePath)
    {
        lock (_lock)
        {
            var source = _isBuildActive || _buildDiagnostics.Count > 0
                ? _buildDiagnostics
                : _liveDiagnostics;

            return source
                .Where(d => string.Equals(d.FilePath, filePath, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
    }

    private DiagnosticInfo MapDiagnostic(Diagnostic diagnostic)
    {
        var location = diagnostic.Location;
        var lineSpan = location.GetLineSpan();
        var startLine = lineSpan.StartLinePosition.Line + 1;
        var startColumn = lineSpan.StartLinePosition.Character + 1;
        var endLine = lineSpan.EndLinePosition.Line + 1;
        var endColumn = lineSpan.EndLinePosition.Character + 1;
        var filePath = location.SourceTree?.FilePath ?? string.Empty;
        var severity = MapSeverity(diagnostic.Severity);
        var originalLine = $"{filePath}({startLine},{startColumn}): {severity.ToString().ToLowerInvariant()} {diagnostic.Id}: {diagnostic.GetMessage()}";

        return new DiagnosticInfo(
            diagnostic.Id,
            diagnostic.GetMessage(),
            severity,
            filePath,
            startLine,
            startColumn,
            endLine,
            endColumn,
            null,
            originalLine,
            DiagnosticSource.LiveAnalysis);
    }

    private static ModelDiagnosticSeverity MapSeverity(RoslynDiagnosticSeverity severity)
    {
        return severity switch
        {
            RoslynDiagnosticSeverity.Error => ModelDiagnosticSeverity.Error,
            RoslynDiagnosticSeverity.Warning => ModelDiagnosticSeverity.Warning,
            RoslynDiagnosticSeverity.Info => ModelDiagnosticSeverity.Info,
            _ => ModelDiagnosticSeverity.Hidden
        };
    }

    public void Dispose()
    {
        _workspaceManager.DocumentChanged -= OnDocumentChanged;
        _buildService.BuildStarted -= OnBuildStarted;
        _buildService.DiagnosticReceived -= OnDiagnosticReceived;
        _buildService.BuildCompleted -= OnBuildCompleted;

        foreach (var cts in _pendingAnalysis.Values)
        {
            cts.Cancel();
            cts.Dispose();
        }
        _pendingAnalysis.Clear();
    }
}
