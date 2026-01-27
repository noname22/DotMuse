using Avalonia.Threading;
using DotPilot.Core.Abstractions.Mvp;
using DotPilot.Core.Abstractions.Mvp.Models;
using DotPilot.Core.Abstractions.Mvp.Views;
using DotPilot.Core.Abstractions.Services;

namespace DotPilot.ViewModels.Presenters;

public class BuildOutputPresenter : IPresenter<IOutputView, OutputModel>
{
    private readonly AppModel _appModel;

    public IOutputView View { get; }
    public OutputModel Model { get; }
    IView IPresenter.View => View;

    public BuildOutputPresenter(
        IViewFactory viewFactory,
        IBuildService buildService,
        AppModel appModel)
    {
        _appModel = appModel;

        Model = new OutputModel();
        View = viewFactory.Create<IOutputView>();
        View.DataContext = Model;
        View.Title = "Build Output";
        View.Id = "BuildOutput";

        View.ClearRequested += (_, _) => Model.Clear();
        buildService.BuildStarted += OnBuildStarted;
        buildService.BuildOutput += OnBuildOutput;
        buildService.BuildCompleted += OnBuildCompleted;
    }

    private void OnBuildStarted(object? sender, BuildStartedEventArgs e)
    {
        if (_appModel.Workspace is not null)
        {
            _appModel.Workspace.Build.IsBuilding = true;
            _appModel.Workspace.Build.Reset();
        }

        Dispatcher.UIThread.Post(() =>
        {
            Model.Clear();
            Model.AddLine($"Build started: {e.TargetPath}");
            Model.AddLine(new string('-', 60));
        });
    }

    private void OnBuildOutput(object? sender, BuildOutputEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Model.AddLine(e.Message);
            View.ScrollToEnd();
        });
    }

    private void OnBuildCompleted(object? sender, BuildCompletedEventArgs e)
    {
        if (_appModel.Workspace is not null)
        {
            _appModel.Workspace.Build.IsBuilding = false;
            _appModel.Workspace.Build.LastResult = e.Result.Success
                ? BuildResultStatus.Success
                : BuildResultStatus.Failed;
        }
    }
}
