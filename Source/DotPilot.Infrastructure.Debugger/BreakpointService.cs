using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;

namespace DotPilot.Infrastructure.Debugger;

public sealed class BreakpointService : IBreakpointService
{
    private readonly List<Breakpoint> _breakpoints = [];
    private int _nextId = 1;
    private readonly object _lock = new();

    public IReadOnlyList<Breakpoint> Breakpoints
    {
        get
        {
            lock (_lock)
            {
                return [.. _breakpoints];
            }
        }
    }

    public event EventHandler<BreakpointChangedEventArgs>? BreakpointChanged;

    public Breakpoint AddBreakpoint(string filePath, int line, string? condition = null)
    {
        lock (_lock)
        {
            var existing = _breakpoints.FirstOrDefault(b => b.FilePath == filePath && b.Line == line);
            if (existing is not null)
            {
                return existing;
            }

            var breakpoint = new Breakpoint(
                _nextId++,
                filePath,
                line,
                Column: null,
                condition);

            _breakpoints.Add(breakpoint);

            BreakpointChanged?.Invoke(this, new BreakpointChangedEventArgs(breakpoint, BreakpointChangeKind.Added));

            return breakpoint;
        }
    }

    public void RemoveBreakpoint(int breakpointId)
    {
        lock (_lock)
        {
            var breakpoint = _breakpoints.FirstOrDefault(b => b.Id == breakpointId);
            if (breakpoint is null) return;

            _breakpoints.Remove(breakpoint);

            BreakpointChanged?.Invoke(this, new BreakpointChangedEventArgs(breakpoint, BreakpointChangeKind.Removed));
        }
    }

    public void RemoveBreakpoint(string filePath, int line)
    {
        lock (_lock)
        {
            var breakpoint = _breakpoints.FirstOrDefault(b => b.FilePath == filePath && b.Line == line);
            if (breakpoint is null) return;

            _breakpoints.Remove(breakpoint);

            BreakpointChanged?.Invoke(this, new BreakpointChangedEventArgs(breakpoint, BreakpointChangeKind.Removed));
        }
    }

    public void ToggleBreakpoint(string filePath, int line)
    {
        lock (_lock)
        {
            var existing = _breakpoints.FirstOrDefault(b => b.FilePath == filePath && b.Line == line);
            if (existing is not null)
            {
                RemoveBreakpoint(existing.Id);
            }
            else
            {
                AddBreakpoint(filePath, line);
            }
        }
    }

    public void EnableBreakpoint(int breakpointId, bool enabled)
    {
        lock (_lock)
        {
            var index = _breakpoints.FindIndex(b => b.Id == breakpointId);
            if (index < 0) return;

            var oldBreakpoint = _breakpoints[index];
            var newBreakpoint = oldBreakpoint with { IsEnabled = enabled };
            _breakpoints[index] = newBreakpoint;

            BreakpointChanged?.Invoke(this, new BreakpointChangedEventArgs(newBreakpoint, BreakpointChangeKind.Modified));
        }
    }

    public void ClearAllBreakpoints()
    {
        lock (_lock)
        {
            var breakpointsCopy = _breakpoints.ToList();
            _breakpoints.Clear();

            foreach (var breakpoint in breakpointsCopy)
            {
                BreakpointChanged?.Invoke(this, new BreakpointChangedEventArgs(breakpoint, BreakpointChangeKind.Removed));
            }
        }
    }

    public IReadOnlyList<Breakpoint> GetBreakpointsForFile(string filePath)
    {
        lock (_lock)
        {
            return _breakpoints
                .Where(b => string.Equals(b.FilePath, filePath, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
    }

    public void MarkBreakpointVerified(int breakpointId, bool verified)
    {
        lock (_lock)
        {
            var index = _breakpoints.FindIndex(b => b.Id == breakpointId);
            if (index < 0) return;

            var oldBreakpoint = _breakpoints[index];
            var newBreakpoint = oldBreakpoint with { IsVerified = verified };
            _breakpoints[index] = newBreakpoint;

            BreakpointChanged?.Invoke(this, new BreakpointChangedEventArgs(newBreakpoint, BreakpointChangeKind.Verified));
        }
    }
}
