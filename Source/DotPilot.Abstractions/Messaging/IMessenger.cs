namespace DotPilot.Abstractions.Messaging;

public interface IMessenger
{
    void Register<TMessage>(object recipient, Action<TMessage> handler) where TMessage : class;
    void Register<TMessage>(object recipient, Action<TMessage> handler, ThreadOption threadOption) where TMessage : class;
    void Unregister<TMessage>(object recipient) where TMessage : class;
    void UnregisterAll(object recipient);
    void Send<TMessage>(TMessage message) where TMessage : class;
}
