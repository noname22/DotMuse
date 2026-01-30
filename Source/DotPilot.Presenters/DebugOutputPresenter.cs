using DotPilot.Abstractions.Messaging;
using DotPilot.Abstractions.Views;
using DotPilot.Models;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Presenters;

public class DebugOutputPresenter
{
    private readonly AppModel _appModel;
    private readonly IOutputView _view;

    public OutputModel Model { get; }

    public DebugOutputPresenter(
        [FromKeyedServices("DebugOutput")] IOutputView view,
        IMessenger messenger,
        AppModel appModel)
    {
        _appModel = appModel;

        Model = new OutputModel();
        _view = view;
        _view.DataContext = Model;
        _view.Title = "Debug Output";
        _view.Id = "DebugOutput";

        _view.ClearRequested += (_, _) => Model.Clear();
        messenger.Register<DebugOutputMessage>(this, OnDebugOutput, ThreadOption.UIThread);
        messenger.Register<DebugStateChangedMessage>(this, OnDebugStateChanged, ThreadOption.UIThread);
    }

    private void OnDebugOutput(DebugOutputMessage msg)
    {
        Model.AddLine(msg.Output);
        _view.ScrollToEnd();
    }

    private void OnDebugStateChanged(DebugStateChangedMessage msg)
    {
        if (_appModel.Workspace is not null)
            _appModel.Workspace.Debug.State = msg.NewState;
    }
}
