using DotPilot.Abstractions.Messaging;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Views;
using DotPilot.Models;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Presenters;

public class BuildOutputPresenter : IPresenter<IOutputView, OutputModel>
{
    private readonly AppModel _appModel;

    public IOutputView View { get; }
    public OutputModel Model { get; }

    public BuildOutputPresenter(
        [FromKeyedServices("BuildOutput")] IOutputView view,
        IMessenger messenger,
        AppModel appModel)
    {
        _appModel = appModel;

        Model = new OutputModel();
        View = view;
        View.DataContext = Model;
        View.Title = "Build Output";
        View.Id = "BuildOutput";

        View.ClearRequested += (_, _) => Model.Clear();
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
        View.ScrollToEnd();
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
