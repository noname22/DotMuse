using Avalonia.Threading;

namespace DotPilot.Ui.Views.Threading;

public sealed class AvaloniaDispatcher : DotPilot.Abstractions.Threading.IDispatcher
{
    public static AvaloniaDispatcher Instance { get; } = new();

    private AvaloniaDispatcher() { }

    public void Post(Action action) => Dispatcher.UIThread.Post(action);
}
