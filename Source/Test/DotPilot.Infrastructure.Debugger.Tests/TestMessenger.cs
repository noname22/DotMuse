using DotPilot.Core.Messaging;

namespace DotPilot.Infrastructure.Debugger.Tests;

/// <summary>
/// A test implementation of IMessenger that immediately invokes handlers synchronously,
/// ignoring ThreadOption. This allows unit tests to verify message-based interactions
/// without dealing with threading complexities.
/// </summary>
public sealed class TestMessenger : IMessenger
{
    private readonly Dictionary<Type, List<Subscription>> _subscriptions = [];
    private readonly object _lock = new();

    public void Register<TMessage>(object recipient, Action<TMessage> handler) where TMessage : class
    {
        Register(recipient, handler, ThreadOption.PublisherThread);
    }

    public void Register<TMessage>(object recipient, Action<TMessage> handler, ThreadOption threadOption) where TMessage : class
    {
        ArgumentNullException.ThrowIfNull(recipient);
        ArgumentNullException.ThrowIfNull(handler);

        lock (_lock)
        {
            var messageType = typeof(TMessage);
            if (!_subscriptions.TryGetValue(messageType, out var list))
            {
                list = [];
                _subscriptions[messageType] = list;
            }

            list.Add(new Subscription(recipient, handler));
        }
    }

    public void Unregister<TMessage>(object recipient) where TMessage : class
    {
        ArgumentNullException.ThrowIfNull(recipient);

        lock (_lock)
        {
            var messageType = typeof(TMessage);
            if (_subscriptions.TryGetValue(messageType, out var list))
            {
                list.RemoveAll(s => ReferenceEquals(s.Recipient, recipient));
            }
        }
    }

    public void UnregisterAll(object recipient)
    {
        ArgumentNullException.ThrowIfNull(recipient);

        lock (_lock)
        {
            foreach (var list in _subscriptions.Values)
            {
                list.RemoveAll(s => ReferenceEquals(s.Recipient, recipient));
            }
        }
    }

    public void Send<TMessage>(TMessage message) where TMessage : class
    {
        ArgumentNullException.ThrowIfNull(message);

        List<Action<TMessage>> handlersToInvoke;

        lock (_lock)
        {
            var messageType = typeof(TMessage);
            if (!_subscriptions.TryGetValue(messageType, out var list))
            {
                return;
            }

            handlersToInvoke = list
                .Select(s => s.Handler as Action<TMessage>)
                .Where(h => h != null)
                .ToList()!;
        }

        foreach (var handler in handlersToInvoke)
        {
            handler(message);
        }
    }

    private sealed class Subscription(object recipient, Delegate handler)
    {
        public object Recipient { get; } = recipient;
        public Delegate Handler { get; } = handler;
    }
}
