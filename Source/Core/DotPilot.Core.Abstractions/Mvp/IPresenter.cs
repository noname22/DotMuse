namespace DotPilot.Core.Abstractions.Mvp;

public interface IPresenter
{
    IView View { get; }
}

public interface IPresenter<out TView, out TModel> : IPresenter
    where TView : IView
    where TModel : class
{
    new TView View { get; }
    TModel Model { get; }
}
