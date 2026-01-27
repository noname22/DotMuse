using Avalonia.Threading;
using DotPilot.Core.Abstractions.Mvp;
using DotPilot.Core.Abstractions.Mvp.Models;
using DotPilot.Core.Abstractions.Mvp.Views;
using DotPilot.Core.Abstractions.Services;

namespace DotPilot.ViewModels.Presenters;

public class DebugOutputPresenter : IPresenter<IOutputView, OutputModel>
{
    public IOutputView View { get; }
    public OutputModel Model { get; }
    IView IPresenter.View => View;

    public DebugOutputPresenter(IViewFactory viewFactory, IDebugService debugService)
    {
        Model = new OutputModel();
        View = viewFactory.Create<IOutputView>();
        View.DataContext = Model;
        View.Title = "Debug Output";
        View.Id = "DebugOutput";

        View.ClearRequested += (_, _) => Model.Clear();
        debugService.Output += (_, e) => Dispatcher.UIThread.Post(() =>
        {
            Model.AddLine(e.Output);
            View.ScrollToEnd();
        });
    }
}
