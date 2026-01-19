using Avalonia.Threading;
using DotPilot.Core.Abstractions.Services;

namespace DotPilot.ViewModels.Tools;

public class DebugOutputToolViewModel : OutputToolViewModelBase
{
    public DebugOutputToolViewModel(IDebugService debugService)
    {
        debugService.Output += OnDebugOutput;
    }

    private void OnDebugOutput(object? sender, DebugOutputEventArgs e)
    {
        Dispatcher.UIThread.Post(() => Lines.Add(e.Output));
    }
}
