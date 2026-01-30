using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Ui.Abstractions;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Models;

namespace DotPilot.Ui.Presenters;

public class LocalsPresenter : IPresenter<ILocalsView, LocalsModel>
{
    private readonly IDebugService _debugService;
    private readonly AppModel _appModel;

    public ILocalsView View { get; }
    public LocalsModel Model { get; }
    IView IPresenter.View => View;

    public LocalsPresenter(
        IViewFactory viewFactory,
        IDebugService debugService,
        IMessenger messenger,
        AppModel appModel)
    {
        _debugService = debugService;
        _appModel = appModel;

        Model = new LocalsModel();
        View = viewFactory.Create<ILocalsView>();
        View.DataContext = Model;
        View.Title = "Locals";
        View.Id = "Locals";

        View.VariableExpanding += OnVariableExpanding;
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
            Model.Variables.Clear();
            foreach (var scope in scopes)
            {
                if (scope.VariablesReference > 0)
                {
                    var vars = await _debugService.GetVariablesAsync(scope.VariablesReference);
                    foreach (var v in vars)
                        Model.Variables.Add(new VariableModel(v));
                }
            }
        }
    }

    private void OnDebugStateChanged(DebugStateChangedMessage msg)
    {
        if (_appModel.Workspace is not null)
            _appModel.Workspace.Debug.State = msg.NewState;

        if (msg.NewState == DebugState.Idle)
            Model.Variables.Clear();
    }
}
