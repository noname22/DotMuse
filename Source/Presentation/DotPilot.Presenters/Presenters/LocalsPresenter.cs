using Avalonia.Threading;
using DotPilot.Core.Abstractions.Mvp;
using DotPilot.Core.Abstractions.Mvp.Models;
using DotPilot.Core.Abstractions.Mvp.Views;
using DotPilot.Core.Abstractions.Services;

namespace DotPilot.Presenters.Presenters;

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
        _debugService.Stopped += OnDebuggerStopped;
        _debugService.StateChanged += OnDebugStateChanged;
    }

    private async void OnVariableExpanding(object? sender, VariableModel variable)
    {
        if (!variable.HasChildren || variable.IsExpanded) return;
        var children = await _debugService.GetVariablesAsync(variable.VariablesReference);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            variable.Children.Clear();
            foreach (var child in children)
                variable.Children.Add(new VariableModel(child));
            variable.IsExpanded = true;
        });
    }

    private async void OnDebuggerStopped(object? sender, DebugStoppedEventArgs e)
    {
        var frames = await _debugService.GetStackFramesAsync(e.ThreadId);
        if (frames.Count > 0)
        {
            var currentFrameId = frames[0].Id;
            var scopes = await _debugService.GetScopesAsync(currentFrameId);
            await Dispatcher.UIThread.InvokeAsync(() => Model.Variables.Clear());
            foreach (var scope in scopes)
            {
                if (scope.VariablesReference > 0)
                {
                    var vars = await _debugService.GetVariablesAsync(scope.VariablesReference);
                    await Dispatcher.UIThread.InvokeAsync(() =>
                    {
                        foreach (var v in vars)
                            Model.Variables.Add(new VariableModel(v));
                    });
                }
            }
        }
    }

    private void OnDebugStateChanged(object? sender, DebugStateChangedEventArgs e)
    {
        if (_appModel.Workspace is not null)
            _appModel.Workspace.Debug.State = e.NewState;

        if (e.NewState == DebugState.Idle)
            Dispatcher.UIThread.Post(() => Model.Variables.Clear());
    }
}
