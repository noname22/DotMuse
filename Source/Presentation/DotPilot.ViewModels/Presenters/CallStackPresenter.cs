using Avalonia.Threading;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Mvp;
using DotPilot.Core.Abstractions.Mvp.Models;
using DotPilot.Core.Abstractions.Mvp.Views;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Core.Messaging;

namespace DotPilot.ViewModels.Presenters;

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
        await Dispatcher.UIThread.InvokeAsync(() =>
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
            Dispatcher.UIThread.Post(() => { Model.Frames.Clear(); Model.SelectedFrame = null; });
    }
}
