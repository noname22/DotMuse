using Avalonia.Threading;
using DotPilot.Core.Abstractions.Services;

namespace DotPilot.ViewModels.Tools;

public class BuildOutputToolViewModel : OutputToolViewModelBase
{
    public BuildOutputToolViewModel(IBuildService buildService)
    {
        buildService.BuildStarted += OnBuildStarted;
        buildService.BuildOutput += OnBuildOutput;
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
