using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Core.Abstractions.Services;

public interface IDiagnosticsService
{
    IReadOnlyList<DiagnosticInfo> CurrentDiagnostics { get; }
    bool IsBuildActive { get; }

    Task<IReadOnlyList<DiagnosticInfo>> GetDiagnosticsAsync(string filePath, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DiagnosticInfo>> GetAllDiagnosticsAsync(CancellationToken cancellationToken = default);
    IReadOnlyList<DiagnosticInfo> GetDiagnosticsForFile(string filePath);
    void InvalidateDocument(string filePath);

    event EventHandler<DiagnosticsChangedEventArgs>? DiagnosticsChanged;
    event EventHandler<DiagnosticAddedEventArgs>? DiagnosticAdded;
    event EventHandler<DiagnosticsClearedEventArgs>? DiagnosticsCleared;
}

public sealed class DiagnosticsChangedEventArgs(IReadOnlyList<DiagnosticInfo> diagnostics, string? filePath = null) : EventArgs
{
    public IReadOnlyList<DiagnosticInfo> Diagnostics { get; } = diagnostics;
    public string? FilePath { get; } = filePath;
}

public sealed class DiagnosticAddedEventArgs(DiagnosticInfo diagnostic) : EventArgs
{
    public DiagnosticInfo Diagnostic { get; } = diagnostic;
}

public sealed class DiagnosticsClearedEventArgs(string? filePath = null) : EventArgs
{
    public string? FilePath { get; } = filePath;
}
