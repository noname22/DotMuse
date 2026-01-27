using Avalonia.Threading;
using DotPilot.Core.Abstractions.Mvp;
using DotPilot.Core.Abstractions.Mvp.Models;
using DotPilot.Core.Abstractions.Mvp.Views;
using DotPilot.Core.Abstractions.Services;

namespace DotPilot.ViewModels.Presenters;

public class DebugOutputPresenter : IPresenter<IOutputView, OutputModel>
{
    private readonly AppModel _appModel;

    public IOutputView View { get; }
    public OutputModel Model { get; }
    IView IPresenter.View => View;

    public DebugOutputPresenter(
        IViewFactory viewFactory,
        IDebugService debugService,
        AppModel appModel)
    {
        _appModel = appModel;

        Model = new OutputModel();
        View = viewFactory.Create<IOutputView>();
        View.DataContext = Model;
        View.Title = "Debug Output";
        View.Id = "DebugOutput";

        View.ClearRequested += (_, _) => Model.Clear();
        debugService.Output += OnDebugOutput;
        debugService.StateChanged += OnDebugStateChanged;
    }

    private void OnDebugOutput(object? sender, DebugOutputEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Model.AddLine(e.Output);
            View.ScrollToEnd();
        });
    }

    private void OnDebugStateChanged(object? sender, DebugStateChangedEventArgs e)
    {
        if (_appModel.Workspace is not null)
            _appModel.Workspace.Debug.State = e.NewState;
    }
}
