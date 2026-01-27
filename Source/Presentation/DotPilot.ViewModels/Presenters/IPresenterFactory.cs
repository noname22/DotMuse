using DotPilot.Core.Abstractions.Mvp;

namespace DotPilot.ViewModels.Presenters;

public interface IPresenterFactory
{
    TPresenter Create<TPresenter>() where TPresenter : class, IPresenter;
}
