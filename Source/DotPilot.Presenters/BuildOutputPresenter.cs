using DotPilot.Abstractions.Messaging;
using DotPilot.Abstractions.Views;
using DotPilot.Models;
using DotPilot.Models.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Presenters;

public class BuildOutputPresenter
{
    private readonly AppModel _appModel;
    private readonly IOutputView _view;
    private readonly OutputModel _model;

    public BuildOutputPresenter(
        [FromKeyedServices("BuildOutput")] IOutputView view,
        IMessenger messenger,
        AppModel appModel,
        OutputModel model)
    {
        _appModel = appModel;

        _model = model;
        _view = view;
        _view.DataContext = _model;
        _view.Title = "Build Output";
        _view.Id = "BuildOutput";

        _view.ClearRequested += (_, _) => _model.Clear();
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

        _model.Clear();
        _model.AddLine($"Build started: {msg.TargetPath}");
        _model.AddLine(new string('-', 60));
    }

    private void OnBuildOutput(BuildOutputMessage msg)
    {
        _model.AddLine(msg.Message);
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
