using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Core.Abstractions.Services;

public interface IBreakpointService
{
    IReadOnlyList<Breakpoint> Breakpoints { get; }

    Breakpoint AddBreakpoint(string filePath, int line, string? condition = null);
    void RemoveBreakpoint(int breakpointId);
    void RemoveBreakpoint(string filePath, int line);
    void ToggleBreakpoint(string filePath, int line);
    void EnableBreakpoint(int breakpointId, bool enabled);
    void ClearAllBreakpoints();

    IReadOnlyList<Breakpoint> GetBreakpointsForFile(string filePath);

    event EventHandler<BreakpointChangedEventArgs>? BreakpointChanged;
}

public sealed class BreakpointChangedEventArgs(Breakpoint breakpoint, BreakpointChangeKind changeKind) : EventArgs
{
    public Breakpoint Breakpoint { get; } = breakpoint;
    public BreakpointChangeKind ChangeKind { get; } = changeKind;
}

public enum BreakpointChangeKind
{
    Added,
    Removed,
    Modified,
    Verified
}
