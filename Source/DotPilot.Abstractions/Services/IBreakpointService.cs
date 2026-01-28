using DotPilot.Abstractions.Models;

namespace DotPilot.Abstractions.Services;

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
}

public enum BreakpointChangeKind
{
    Added,
    Removed,
    Modified,
    Verified
}
