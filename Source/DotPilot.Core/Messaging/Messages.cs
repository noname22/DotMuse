using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;

namespace DotPilot.Core.Messaging;

// Build messages
public sealed record BuildStartedMessage(string TargetPath, string Command);
public sealed record BuildOutputMessage(string Message, bool IsError);
public sealed record BuildCompletedMessage(BuildResult Result, string Command);

// Debug messages
public sealed record DebugStateChangedMessage(DebugState OldState, DebugState NewState);
public sealed record DebugStoppedMessage(StopReason Reason, int ThreadId, string? Description);
public sealed record DebugOutputMessage(string Output, OutputCategory Category);

// Diagnostics messages
public sealed record DiagnosticsChangedMessage(IReadOnlyList<DiagnosticInfo> Diagnostics, string? FilePath);
public sealed record DiagnosticAddedMessage(DiagnosticInfo Diagnostic);
public sealed record DiagnosticsClearedMessage(string? FilePath);

// Solution messages
public sealed record SolutionLoadingMessage;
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

// Breakpoint messages
public sealed record BreakpointChangedMessage(Breakpoint Breakpoint, BreakpointChangeKind ChangeKind);

// Document dock messages
public sealed record ActiveDocumentChangedMessage;

// Recent solutions messages
public sealed record RecentSolutionsChangedMessage;

// Tool download messages
public sealed record ToolDownloadProgressMessage(string ToolName, DownloadPhase Phase, int ProgressPercentage, string? Message);
