using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Ui.Abstractions;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Models;

namespace DotPilot.Ui.Presenters;

public class CallStackPresenter : IPresenter<ICallStackView, CallStackModel>
{
    private readonly IDebugService _debugService;
    private readonly IMessenger _messenger;
    private readonly AppModel _appModel;

    public ICallStackView View { get; }
    public CallStackModel Model { get; }
    IView IPresenter.View => View;

    public CallStackPresenter(
        IViewFactory viewFactory,
        IDebugService debugService,
        IMessenger messenger,
        AppModel appModel)
    {
        _debugService = debugService;
        _messenger = messenger;
        _appModel = appModel;

        Model = new CallStackModel();
        View = viewFactory.Create<ICallStackView>();
        View.DataContext = Model;
        View.Title = "Call Stack";
        View.Id = "CallStack";

        View.FrameDoubleClicked += OnFrameDoubleClicked;
        messenger.Register<DebugStoppedMessage>(this, OnDebuggerStopped, ThreadOption.UIThread);
        messenger.Register<DebugStateChangedMessage>(this, OnDebugStateChanged, ThreadOption.UIThread);
    }

    private void OnFrameDoubleClicked(object? sender, StackFrameModel frame)
    {
        if (frame.FilePath is null || frame.Line is null) return;
        var location = new Location(frame.FilePath, frame.Line.Value, frame.Column ?? 1, frame.Line.Value, frame.Column ?? 1);
        _messenger.Send(new NavigateToLocationMessage(location));
    }

    private async void OnDebuggerStopped(DebugStoppedMessage msg)
    {
        var frames = await _debugService.GetStackFramesAsync(msg.ThreadId);
        Model.Frames.Clear();
        foreach (var frame in frames)
            Model.Frames.Add(new StackFrameModel(frame));
        if (Model.Frames.Count > 0)
            Model.SelectedFrame = Model.Frames[0];
    }

    private void OnDebugStateChanged(DebugStateChangedMessage msg)
    {
        if (_appModel.Workspace is not null)
            _appModel.Workspace.Debug.State = msg.NewState;

        if (msg.NewState == DebugState.Idle)
        {
            Model.Frames.Clear();
            Model.SelectedFrame = null;
        }
    }
}
