using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Messaging;
using DotPilot.Models;
using DotPilot.Abstractions.Views;

namespace DotPilot.Presenters;

public class LocalsPresenter
{
    private readonly IDebugService _debugService;
    private readonly AppModel _appModel;
    private readonly LocalsModel _model;

    public LocalsPresenter(
        ILocalsView view,
        IDebugService debugService,
        IMessenger messenger,
        AppModel appModel,
        LocalsModel model)
    {
        _debugService = debugService;
        _appModel = appModel;

        _model = model;
        view.DataContext = _model;
        view.Title = "Locals";
        view.Id = "Locals";

        view.VariableExpanding += OnVariableExpanding;
        messenger.Register<DebugStoppedMessage>(this, OnDebuggerStopped, ThreadOption.UIThread);
        messenger.Register<DebugStateChangedMessage>(this, OnDebugStateChanged, ThreadOption.UIThread);
    }

    private async void OnVariableExpanding(object? sender, VariableModel variable)
    {
        if (!variable.HasChildren || variable.IsExpanded) return;
        var children = await _debugService.GetVariablesAsync(variable.VariablesReference);
        variable.Children.Clear();
        foreach (var child in children)
            variable.Children.Add(new VariableModel(child));
        variable.IsExpanded = true;
    }

    private async void OnDebuggerStopped(DebugStoppedMessage msg)
    {
        var frames = await _debugService.GetStackFramesAsync(msg.ThreadId);
        if (frames.Count > 0)
        {
            var currentFrameId = frames[0].Id;
            var scopes = await _debugService.GetScopesAsync(currentFrameId);
            _model.Variables.Clear();
            foreach (var scope in scopes)
            {
                if (scope.VariablesReference > 0)
                {
                    var vars = await _debugService.GetVariablesAsync(scope.VariablesReference);
                    foreach (var v in vars)
                        _model.Variables.Add(new VariableModel(v));
                }
            }
        }
    }

    private void OnDebugStateChanged(DebugStateChangedMessage msg)
    {
        if (_appModel.Workspace is not null)
            _appModel.Workspace.Debug.State = msg.NewState;

        if (msg.NewState == DebugState.Idle)
            _model.Variables.Clear();
    }
}
