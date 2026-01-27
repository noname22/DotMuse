namespace DotPilot.Abstractions;

public interface IViewFactory
{
    TView Create<TView>() where TView : class, IView;
}
