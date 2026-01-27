using DotPilot.Core.Abstractions.Mvp;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Views.Mvp;

public class AvaloniaViewFactory : IViewFactory
{
    private readonly IServiceProvider _services;

    public AvaloniaViewFactory(IServiceProvider services)
    {
        _services = services;
    }

    public TView Create<TView>() where TView : class, IView
    {
        return _services.GetRequiredService<TView>();
    }
}
