using DotPilot.Abstractions.Messaging;
using DotPilot.Abstractions.Views;
using DotPilot.Models;
using DotPilot.Models.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Presenters;

public class DebugOutputPresenter
{
    private readonly AppModel _appModel;
    private readonly IOutputView _view;
    private readonly OutputModel _model;

    public DebugOutputPresenter(
        [FromKeyedServices("DebugOutput")] IOutputView view,
        IMessenger messenger,
        AppModel appModel,
        OutputModel model)
    {
        _appModel = appModel;

        _model = model;
        _view = view;
        _view.DataContext = _model;
        _view.Title = "Debug Output";
        _view.Id = "DebugOutput";

        _view.ClearRequested += (_, _) => _model.Clear();
        messenger.Register<DebugOutputMessage>(this, OnDebugOutput, ThreadOption.UIThread);
        messenger.Register<DebugStateChangedMessage>(this, OnDebugStateChanged, ThreadOption.UIThread);
    }

    private void OnDebugOutput(DebugOutputMessage msg)
    {
        _model.AddLine(msg.Output);
        _view.ScrollToEnd();
    }

    private void OnDebugStateChanged(DebugStateChangedMessage msg)
    {
        if (_appModel.Workspace is not null)
            _appModel.Workspace.Debug.State = msg.NewState;
    }
}
