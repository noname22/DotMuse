namespace DotPilot.Ui.Abstractions.Views;

public interface IServiceConsumer
{
    void InjectServices(IServiceProvider services);
}
