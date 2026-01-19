using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using DotPilot.Core.Abstractions.Services;
using DotPilot.ViewModels.Dock;

namespace DotPilot.ViewModels.Tools;

public partial class DebugOutputToolViewModel : ToolViewModelBase
{
    public ObservableCollection<string> Lines { get; } = [];

    public DebugOutputToolViewModel(IDebugService debugService)
    {
        debugService.Output += OnDebugOutput;
    }

    [RelayCommand]
    private void Clear()
    {
        Lines.Clear();
    }

    private void OnDebugOutput(object? sender, DebugOutputEventArgs e)
    {
        Dispatcher.UIThread.Post(() => Lines.Add(e.Output));
    }
}
