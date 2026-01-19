using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using DotPilot.ViewModels.Dock;

namespace DotPilot.ViewModels.Tools;

public abstract partial class OutputToolViewModelBase : ToolViewModelBase
{
    public ObservableCollection<string> Lines { get; } = [];

    [RelayCommand]
    private void Clear()
    {
        Lines.Clear();
    }
}
