namespace DotPilot.Abstractions.Threading;

public interface IDispatcher
{
    void Post(Action action);
}
