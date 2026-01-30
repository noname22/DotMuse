using DotPilot.Ui.Abstractions;
using DotPilot.Ui.Abstractions.Views;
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
        var view = _services.GetRequiredService<TView>();

        if (view is IServiceConsumer consumer)
        {
            consumer.InjectServices(_services);
        }

        return view;
    }
}
