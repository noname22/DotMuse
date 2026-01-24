using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Core.Messaging;

public sealed record SolutionLoadedMessage(SolutionInfo Solution);

public sealed record SolutionClosedMessage;

public sealed record DocumentOpenedMessage(string FilePath);

public sealed record DocumentClosedMessage(string FilePath);

public sealed record DocumentActivatedMessage(string FilePath);

public sealed record DocumentContentChangedMessage(string FilePath, string Content);

public sealed record BuildRequestedMessage(BuildRequestKind Kind, string? ProjectPath = null);

public enum BuildRequestKind
{
    Build,
    Rebuild,
    Clean
}

public sealed record NavigateToLocationMessage(Location Location);

public sealed record DiagnosticsUpdatedMessage(IReadOnlyList<DiagnosticInfo> Diagnostics, string? FilePath = null);

public sealed record DebugBreakpointHitMessage(Breakpoint Breakpoint, int ThreadId);

public sealed record StatusBarUpdateMessage(string Text, StatusBarSeverity Severity = StatusBarSeverity.Info);

public enum StatusBarSeverity
{
    Info,
    Warning,
    Error
}

public sealed record OpenSolutionRequestedMessage;

public sealed record OpenRecentSolutionMessage(string FilePath);

public sealed record ZoomRequestedMessage(int Delta);

public sealed record CloseWindowRequestedMessage;
