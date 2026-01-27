using DotPilot.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Ui.Views.Factories;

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
