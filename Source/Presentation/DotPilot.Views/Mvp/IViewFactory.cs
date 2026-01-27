using DotPilot.Core.Abstractions.Mvp;

namespace DotPilot.Views.Mvp;

public interface IViewFactory
{
    TView Create<TView>() where TView : class, IView;
}
