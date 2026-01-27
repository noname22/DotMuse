using Avalonia.Threading;
using DotPilot.Core.Abstractions.Mvp;
using DotPilot.Core.Abstractions.Mvp.Models;
using DotPilot.Core.Abstractions.Mvp.Views;
using DotPilot.Core.Abstractions.Services;

namespace DotPilot.ViewModels.Presenters;

public class BuildOutputPresenter : IPresenter<IOutputView, OutputModel>
{
    public IOutputView View { get; }
    public OutputModel Model { get; }
    IView IPresenter.View => View;

    public BuildOutputPresenter(IViewFactory viewFactory, IBuildService buildService)
    {
        Model = new OutputModel();
        View = viewFactory.Create<IOutputView>();
        View.DataContext = Model;
        View.Title = "Build Output";
        View.Id = "BuildOutput";

        View.ClearRequested += (_, _) => Model.Clear();
        buildService.BuildStarted += (_, e) => Dispatcher.UIThread.Post(() =>
        {
            Model.Clear();
            Model.AddLine($"Build started: {e.TargetPath}");
            Model.AddLine(new string('-', 60));
        });
        buildService.BuildOutput += (_, e) => Dispatcher.UIThread.Post(() =>
        {
            Model.AddLine(e.Message);
            View.ScrollToEnd();
        });
    }
}
