namespace DotPilot.Core.Abstractions.Models;

public sealed record BuildResult(
    bool Success,
    IReadOnlyList<DiagnosticInfo> Diagnostics,
    TimeSpan Duration,
    string Output);
