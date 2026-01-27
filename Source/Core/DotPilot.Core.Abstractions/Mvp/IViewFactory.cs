namespace DotPilot.Core.Abstractions.Mvp;

public interface IViewFactory
{
    TView Create<TView>() where TView : class, IView;
}
