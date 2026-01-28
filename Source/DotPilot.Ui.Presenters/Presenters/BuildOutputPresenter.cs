using DotPilot.Abstractions;
using DotPilot.Abstractions.Threading;
using DotPilot.Ui.Models;
using DotPilot.Abstractions.Views;
using DotPilot.Abstractions.Services;

namespace DotPilot.Ui.Presenters.Presenters;

public class BuildOutputPresenter : IPresenter<IOutputView, OutputModel>
{
    private readonly AppModel _appModel;
    private readonly IDispatcher _dispatcher;

    public IOutputView View { get; }
    public OutputModel Model { get; }
    IView IPresenter.View => View;

    public BuildOutputPresenter(
        IViewFactory viewFactory,
        IBuildService buildService,
        IDispatcher dispatcher,
        AppModel appModel)
    {
        _appModel = appModel;
        _dispatcher = dispatcher;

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
            _appModel.Workspace.Build.Reset();
            _appModel.Workspace.Build.IsBuilding = true;
        }

        _dispatcher.Post(() =>
        {
            Model.Clear();
            Model.AddLine($"Build started: {e.TargetPath}");
            Model.AddLine(new string('-', 60));
        });
    }

    private void OnBuildOutput(object? sender, BuildOutputEventArgs e)
    {
        _dispatcher.Post(() =>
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
