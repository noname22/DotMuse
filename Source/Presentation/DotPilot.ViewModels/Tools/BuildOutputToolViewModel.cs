using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using DotPilot.Core.Abstractions.Services;
using DotPilot.ViewModels.Dock;

namespace DotPilot.ViewModels.Tools;

public partial class BuildOutputToolViewModel : ToolViewModelBase
{
    public ObservableCollection<string> Lines { get; } = [];

    public BuildOutputToolViewModel(IBuildService buildService)
    {
        buildService.BuildStarted += OnBuildStarted;
        buildService.BuildOutput += OnBuildOutput;
    }

    [RelayCommand]
    private void Clear()
    {
        Lines.Clear();
    }

    private void OnBuildStarted(object? sender, BuildStartedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Lines.Clear();
            Lines.Add($"Build started: {e.TargetPath}");
            Lines.Add(new string('-', 60));
        });
    }

    private void OnBuildOutput(object? sender, BuildOutputEventArgs e)
    {
        Dispatcher.UIThread.Post(() => Lines.Add(e.Message));
    }
}
