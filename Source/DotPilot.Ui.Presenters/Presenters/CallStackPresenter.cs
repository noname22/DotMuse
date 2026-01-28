using DotPilot.Abstractions.Models;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Threading;
using DotPilot.Ui.Models;
using DotPilot.Abstractions.Views;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;

namespace DotPilot.Ui.Presenters.Presenters;

public class CallStackPresenter : IPresenter<ICallStackView, CallStackModel>
{
    private readonly IDebugService _debugService;
    private readonly IMessenger _messenger;
    private readonly IDispatcher _dispatcher;
    private readonly AppModel _appModel;

    public ICallStackView View { get; }
    public CallStackModel Model { get; }
    IView IPresenter.View => View;

    public CallStackPresenter(
        IViewFactory viewFactory,
        IDebugService debugService,
        IMessenger messenger,
        IDispatcher dispatcher,
        AppModel appModel)
    {
        _debugService = debugService;
        _messenger = messenger;
        _dispatcher = dispatcher;
        _appModel = appModel;

        Model = new CallStackModel();
        View = viewFactory.Create<ICallStackView>();
        View.DataContext = Model;
        View.Title = "Call Stack";
        View.Id = "CallStack";

        View.FrameDoubleClicked += OnFrameDoubleClicked;
        _debugService.Stopped += OnDebuggerStopped;
        _debugService.StateChanged += OnDebugStateChanged;
    }

    private void OnFrameDoubleClicked(object? sender, StackFrameModel frame)
    {
        if (frame.FilePath is null || frame.Line is null) return;
        var location = new Location(frame.FilePath, frame.Line.Value, frame.Column ?? 1, frame.Line.Value, frame.Column ?? 1);
        _messenger.Send(new NavigateToLocationMessage(location));
    }

    private async void OnDebuggerStopped(object? sender, DebugStoppedEventArgs e)
    {
        var frames = await _debugService.GetStackFramesAsync(e.ThreadId);
        _dispatcher.Post(() =>
        {
            Model.Frames.Clear();
            foreach (var frame in frames)
                Model.Frames.Add(new StackFrameModel(frame));
            if (Model.Frames.Count > 0)
                Model.SelectedFrame = Model.Frames[0];
        });
    }

    private void OnDebugStateChanged(object? sender, DebugStateChangedEventArgs e)
    {
        if (_appModel.Workspace is not null)
            _appModel.Workspace.Debug.State = e.NewState;

        if (e.NewState == DebugState.Idle)
            _dispatcher.Post(() => { Model.Frames.Clear(); Model.SelectedFrame = null; });
    }
}
