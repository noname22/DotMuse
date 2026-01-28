using DotPilot.Abstractions.Threading;

namespace DotPilot.Core.Messaging;

public interface IMessenger
{
    void Register<TMessage>(object recipient, Action<TMessage> handler) where TMessage : class;
    void Register<TMessage>(object recipient, Action<TMessage> handler, ThreadOption threadOption) where TMessage : class;
    void Unregister<TMessage>(object recipient) where TMessage : class;
    void UnregisterAll(object recipient);
    void Send<TMessage>(TMessage message) where TMessage : class;
}

public sealed class Messenger : IMessenger
{
    private readonly Dictionary<Type, List<WeakSubscription>> _subscriptions = [];
    private readonly object _lock = new();
    private readonly IDispatcher _dispatcher;

    public Messenger(IDispatcher dispatcher)
    {
        _dispatcher = dispatcher;
    }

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

            list.Add(new WeakSubscription(recipient, handler, threadOption));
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
                list.RemoveAll(s => !s.IsAlive || ReferenceEquals(s.Recipient, recipient));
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
                list.RemoveAll(s => !s.IsAlive || ReferenceEquals(s.Recipient, recipient));
            }
        }
    }

    public void Send<TMessage>(TMessage message) where TMessage : class
    {
        ArgumentNullException.ThrowIfNull(message);

        List<(Action<TMessage> Handler, ThreadOption ThreadOption)> handlersToInvoke;

        lock (_lock)
        {
            var messageType = typeof(TMessage);
            if (!_subscriptions.TryGetValue(messageType, out var list))
            {
                return;
            }

            list.RemoveAll(s => !s.IsAlive);
            handlersToInvoke = list
                .Select(s => (Handler: s.Handler as Action<TMessage>, s.ThreadOption))
                .Where(h => h.Handler != null)
                .ToList()!;
        }

        foreach (var (handler, threadOption) in handlersToInvoke)
        {
            switch (threadOption)
            {
                case ThreadOption.PublisherThread:
                    handler(message);
                    break;

                case ThreadOption.UIThread:
                    _dispatcher.Post(() => handler(message));
                    break;

                case ThreadOption.BackgroundThread:
                    ThreadPool.QueueUserWorkItem(_ => handler(message));
                    break;
            }
        }
    }

    private sealed class WeakSubscription(object recipient, Delegate handler, ThreadOption threadOption)
    {
        private readonly WeakReference _recipientRef = new(recipient);
        public Delegate Handler { get; } = handler;
        public ThreadOption ThreadOption { get; } = threadOption;

        public bool IsAlive => _recipientRef.IsAlive;
        public object? Recipient => _recipientRef.Target;
    }
}
