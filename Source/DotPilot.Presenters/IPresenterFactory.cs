using DotPilot.Abstractions;

namespace DotPilot.Presenters;

public interface IPresenterFactory
{
    TPresenter Create<TPresenter>() where TPresenter : class, IPresenter;
    TPresenter Create<TPresenter>(params object[] parameters) where TPresenter : class, IPresenter;
}
