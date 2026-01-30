namespace DotPilot.Abstractions.Views;

public interface IServiceConsumer
{
    void InjectServices(IServiceProvider services);
}
