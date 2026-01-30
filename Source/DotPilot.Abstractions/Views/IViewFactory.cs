namespace DotPilot.Abstractions.Views;

public interface IViewFactory
{
    TView Create<TView>() where TView : class, IView;
}
