using DotPilot.Abstractions.Views;

namespace DotPilot.Abstractions;

public interface IPresenter
{
}

public interface IPresenter<out TView, out TModel> : IPresenter
    where TView : IView
    where TModel : class
{
    TView View { get; }
    TModel Model { get; }
}
