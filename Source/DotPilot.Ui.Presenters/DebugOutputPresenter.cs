using DotPilot.Abstractions;
using DotPilot.Abstractions.Threading;
using DotPilot.Ui.Models;
using DotPilot.Abstractions.Views;
using DotPilot.Abstractions.Services;

namespace DotPilot.Ui.Presenters;

public class DebugOutputPresenter : IPresenter<IOutputView, OutputModel>
{
    private readonly IDispatcher _dispatcher;
    private readonly AppModel _appModel;

    public IOutputView View { get; }
    public OutputModel Model { get; }
    IView IPresenter.View => View;

    public DebugOutputPresenter(
        IViewFactory viewFactory,
        IDebugService debugService,
        IDispatcher dispatcher,
        AppModel appModel)
    {
        _dispatcher = dispatcher;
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
        _dispatcher.Post(() =>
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
