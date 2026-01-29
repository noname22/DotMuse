using DotPilot.Abstractions.Services;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;
using Microsoft.Extensions.Logging;

namespace DotPilot.Infrastructure.Workspace;

public sealed class WorkspaceManager : IWorkspaceManager, IDisposable
{
    private readonly ILogger<WorkspaceManager> _logger;
    private MSBuildWorkspace? _workspace;
    private Solution? _solution;
    private readonly SemaphoreSlim _workspaceLock = new(1, 1);

    public MSBuildWorkspace? Workspace => _workspace;
    public Solution? CurrentSolution => _solution;

    public event EventHandler<WorkspaceChangedEventArgs>? WorkspaceChanged;
    public event EventHandler<DocumentChangedEventArgs>? DocumentChanged;

    public WorkspaceManager(ILogger<WorkspaceManager> logger)
    {
        _logger = logger;
    }

    public async Task<Solution> OpenSolutionAsync(string solutionPath, CancellationToken cancellationToken = default)
    {
        await _workspaceLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _workspace?.Dispose();
            _workspace = MSBuildWorkspace.Create();
            _workspace.WorkspaceFailed += OnWorkspaceFailed;
        }
        finally
        {
            _workspaceLock.Release();
        }

        _logger.LogInformation("Opening solution: {SolutionPath}", solutionPath);

        _solution = await _workspace.OpenSolutionAsync(solutionPath, cancellationToken: cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Solution opened with {ProjectCount} projects", _solution.ProjectIds.Count);

        WorkspaceChanged?.Invoke(this, new WorkspaceChangedEventArgs(WorkspaceChangeKind.SolutionOpened));

        return _solution;
    }

    public async Task CloseSolutionAsync(CancellationToken cancellationToken = default)
    {
        await _workspaceLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _solution = null;
            _workspace?.Dispose();
            _workspace = null;
        }
        finally
        {
            _workspaceLock.Release();
        }

        WorkspaceChanged?.Invoke(this, new WorkspaceChangedEventArgs(WorkspaceChangeKind.SolutionClosed));
    }

    public async Task UpdateDocumentAsync(
        DocumentId documentId,
        IReadOnlyList<Microsoft.CodeAnalysis.Text.TextChange> changes,
        CancellationToken cancellationToken = default)
    {
        if (_workspace is null || _solution is null || changes.Count == 0) return;

        await _workspaceLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var document = _solution.GetDocument(documentId);
            if (document is null) return;

            var oldText = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
            var newText = oldText.WithChanges(changes);

            _solution = _solution.WithDocumentText(documentId, newText);
        }
        finally
        {
            _workspaceLock.Release();
        }

        DocumentChanged?.Invoke(this, new DocumentChangedEventArgs(documentId));
    }

    public async Task UpdateDocumentAsync(
        DocumentId documentId,
        string text,
        CancellationToken cancellationToken = default)
    {
        if (_workspace is null || _solution is null) return;

        await _workspaceLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var document = _solution.GetDocument(documentId);
            if (document is null) return;

            var oldText = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
            var change = new Microsoft.CodeAnalysis.Text.TextChange(
                new Microsoft.CodeAnalysis.Text.TextSpan(0, oldText.Length),
                text);
            var newText = oldText.WithChanges(change);

            _solution = _solution.WithDocumentText(documentId, newText);
        }
        finally
        {
            _workspaceLock.Release();
        }

        DocumentChanged?.Invoke(this, new DocumentChangedEventArgs(documentId));
    }

    public Document? GetDocument(string filePath)
    {
        if (_solution is null) return null;

        return _solution.Projects
            .SelectMany(p => p.Documents)
            .FirstOrDefault(d => string.Equals(d.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
    }

    public DocumentId? GetDocumentId(string filePath)
    {
        return GetDocument(filePath)?.Id;
    }

    public Project? GetProject(string filePath)
    {
        if (_solution is null) return null;

        return _solution.Projects
            .FirstOrDefault(p => string.Equals(p.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
    }

    private void OnWorkspaceFailed(object? sender, WorkspaceDiagnosticEventArgs e)
    {
        if (e.Diagnostic.Kind == WorkspaceDiagnosticKind.Failure)
        {
            _logger.LogError("Workspace failure: {Message}", e.Diagnostic.Message);
        }
        else
        {
            _logger.LogWarning("Workspace warning: {Message}", e.Diagnostic.Message);
        }
    }

    public void Dispose()
    {
        _workspace?.Dispose();
        _workspaceLock.Dispose();
    }
}

public sealed class WorkspaceChangedEventArgs(WorkspaceChangeKind kind) : EventArgs
{
    public WorkspaceChangeKind Kind { get; } = kind;
}

public sealed class DocumentChangedEventArgs(DocumentId documentId) : EventArgs
{
    public DocumentId DocumentId { get; } = documentId;
}

public enum WorkspaceChangeKind
{
    SolutionOpened,
    SolutionClosed,
    ProjectAdded,
    ProjectRemoved,
    DocumentAdded,
    DocumentRemoved,
    DocumentChanged
}
