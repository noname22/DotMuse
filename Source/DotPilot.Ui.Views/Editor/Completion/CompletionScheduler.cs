using Avalonia.Threading;

namespace DotPilot.Ui.Views.Editor.Completion;

/// <summary>
/// Handles debounced scheduling of completion requests.
/// </summary>
public sealed class CompletionScheduler : IDisposable
{
    private DispatcherTimer? _debounceTimer;
    private Action? _pendingAction;
    private bool _disposed;

    /// <summary>
    /// Schedules an action to be executed after the specified debounce delay.
    /// If called again before the delay expires, the timer resets.
    /// </summary>
    public void Schedule(Action action, int debounceMs)
    {
        if (_disposed) return;

        _pendingAction = action;

        if (_debounceTimer is null)
        {
            _debounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(debounceMs) };
            _debounceTimer.Tick += OnDebounceTimerTick;
            _debounceTimer.Start();
        }
        else
        {
            _debounceTimer.Stop();
            _debounceTimer.Interval = TimeSpan.FromMilliseconds(debounceMs);
            _debounceTimer.Start();
        }
    }

    /// <summary>
    /// Cancels any pending scheduled action.
    /// </summary>
    public void Cancel()
    {
        _debounceTimer?.Stop();
        _pendingAction = null;
    }

    private void OnDebounceTimerTick(object? sender, EventArgs e)
    {
        _debounceTimer?.Stop();

        var action = _pendingAction;
        _pendingAction = null;
        action?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _debounceTimer?.Stop();
        _pendingAction = null;
    }
}
