using DotPilot.Abstractions.Messaging;
using DotPilot.Abstractions.Views;
using DotPilot.Models;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Presenters;

public class BuildOutputPresenter
{
    private readonly AppModel _appModel;
    private readonly IOutputView _view;

    public OutputModel Model { get; }

    public BuildOutputPresenter(
        [FromKeyedServices("BuildOutput")] IOutputView view,
        IMessenger messenger,
        AppModel appModel)
    {
        _appModel = appModel;

        Model = new OutputModel();
        _view = view;
        _view.DataContext = Model;
        _view.Title = "Build Output";
        _view.Id = "BuildOutput";

        _view.ClearRequested += (_, _) => Model.Clear();
        messenger.Register<BuildStartedMessage>(this, OnBuildStarted, ThreadOption.UIThread);
        messenger.Register<BuildOutputMessage>(this, OnBuildOutput, ThreadOption.UIThread);
        messenger.Register<BuildCompletedMessage>(this, OnBuildCompleted, ThreadOption.UIThread);
    }

    private void OnBuildStarted(BuildStartedMessage msg)
    {
        if (_appModel.Workspace is not null)
        {
            _appModel.Workspace.Build.Reset();
            _appModel.Workspace.Build.IsBuilding = true;
        }

        Model.Clear();
        Model.AddLine($"Build started: {msg.TargetPath}");
        Model.AddLine(new string('-', 60));
    }

    private void OnBuildOutput(BuildOutputMessage msg)
    {
        Model.AddLine(msg.Message);
        _view.ScrollToEnd();
    }

    private void OnBuildCompleted(BuildCompletedMessage msg)
    {
        if (_appModel.Workspace is not null)
        {
            _appModel.Workspace.Build.IsBuilding = false;
            _appModel.Workspace.Build.LastResult = msg.Result.Success
                ? BuildResultStatus.Success
                : BuildResultStatus.Failed;
        }
    }
}
