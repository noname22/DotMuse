namespace DotPilot.Models;

public enum DebugState
{
    Idle,
    Starting,
    Running,
    Paused,
    Stopping
}

public enum StopReason
{
    Step,
    Breakpoint,
    Exception,
    Pause,
    Entry
}

public enum OutputCategory
{
    Console,
    Stdout,
    Stderr,
    Telemetry
}
