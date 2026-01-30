using DotPilot.Abstractions.Messaging;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Views;
using DotPilot.Models;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Presenters;

public class DebugOutputPresenter : IPresenter<IOutputView, OutputModel>
{
    private readonly AppModel _appModel;

    public IOutputView View { get; }
    public OutputModel Model { get; }

    public DebugOutputPresenter(
        [FromKeyedServices("DebugOutput")] IOutputView view,
        IMessenger messenger,
        AppModel appModel)
    {
        _appModel = appModel;

        Model = new OutputModel();
        View = view;
        View.DataContext = Model;
        View.Title = "Debug Output";
        View.Id = "DebugOutput";

        View.ClearRequested += (_, _) => Model.Clear();
        messenger.Register<DebugOutputMessage>(this, OnDebugOutput, ThreadOption.UIThread);
        messenger.Register<DebugStateChangedMessage>(this, OnDebugStateChanged, ThreadOption.UIThread);
    }

    private void OnDebugOutput(DebugOutputMessage msg)
    {
        Model.AddLine(msg.Output);
        View.ScrollToEnd();
    }

    private void OnDebugStateChanged(DebugStateChangedMessage msg)
    {
        if (_appModel.Workspace is not null)
            _appModel.Workspace.Debug.State = msg.NewState;
    }
}
