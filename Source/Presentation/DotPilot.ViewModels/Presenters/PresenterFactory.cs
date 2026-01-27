using DotPilot.Core.Abstractions.Mvp;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.ViewModels.Presenters;

public class PresenterFactory : IPresenterFactory
{
    private readonly IServiceProvider _services;

    public PresenterFactory(IServiceProvider services)
    {
        _services = services;
    }

    public TPresenter Create<TPresenter>() where TPresenter : class, IPresenter
    {
        return _services.GetRequiredService<TPresenter>();
    }

    public TPresenter Create<TPresenter>(params object[] parameters) where TPresenter : class, IPresenter
    {
        return ActivatorUtilities.CreateInstance<TPresenter>(_services, parameters);
    }
}
