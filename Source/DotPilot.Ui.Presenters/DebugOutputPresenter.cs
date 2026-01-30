using DotPilot.Core.Messaging;
using DotPilot.Ui.Abstractions;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Models;

namespace DotPilot.Ui.Presenters;

public class DebugOutputPresenter : IPresenter<IOutputView, OutputModel>
{
    private readonly AppModel _appModel;

    public IOutputView View { get; }
    public OutputModel Model { get; }
    IView IPresenter.View => View;

    public DebugOutputPresenter(
        IViewFactory viewFactory,
        IMessenger messenger,
        AppModel appModel)
    {
        _appModel = appModel;

        Model = new OutputModel();
        View = viewFactory.Create<IOutputView>();
        View.DataContext = Model;
        View.Title = "Debug Output";
        View.Id = "DebugOutput";

        View.ClearRequested += (_, _) => Model.Clear();
        messenger.Register<DebugOutputMessage>(this, OnDebugOutput, ThreadOption.UIThread);
        messenger.Register<DebugStateChangedMessage>(this, OnDebugStateChanged, ThreadOption.UIThread);
    }

    private void OnDebugOutput(DebugOutputMessage msg)
    {
        Model.AddLine(msg.Output);
        View.ScrollToEnd();
    }

    private void OnDebugStateChanged(DebugStateChangedMessage msg)
    {
        if (_appModel.Workspace is not null)
            _appModel.Workspace.Debug.State = msg.NewState;
    }
}
