using Avalonia.Threading;
using Microsoft.Extensions.Logging;

namespace DotPilot.LanguageServices.Queue;

public sealed class RoslynQueueService : IRoslynQueueService, IDisposable
{
    private readonly RoslynWorkQueue _workQueue;
    private readonly Thread _dispatcherThread;
    private readonly CancellationTokenSource _shutdownCts = new();
    private readonly ILogger<RoslynQueueService> _logger;

    public event EventHandler<CompletionResult>? CompletionReceived;
    public event EventHandler<SignatureHelpResult>? SignatureHelpReceived;
    public event EventHandler<HoverInfoResult>? HoverInfoReceived;
    public event EventHandler<DiagnosticsResult>? DiagnosticsReceived;
    public event EventHandler<GoToDefinitionResult>? GoToDefinitionReceived;
    public event EventHandler<FindReferencesResult>? FindReferencesReceived;
    public event EventHandler<FindImplementationsResult>? FindImplementationsReceived;
    public event EventHandler<DocumentHighlightResult>? DocumentHighlightsReceived;

    public RoslynQueueService(RoslynWorkQueue workQueue, ILogger<RoslynQueueService> logger)
    {
        _workQueue = workQueue;
        _logger = logger;

        _dispatcherThread = new Thread(DispatcherLoop)
        {
            Name = "RoslynResultDispatcher",
            IsBackground = true
        };
        _dispatcherThread.Start();
    }

    private void DispatcherLoop()
    {
        try
        {
            foreach (var result in _workQueue.CompletedResults.GetConsumingEnumerable(_shutdownCts.Token))
            {
                try
                {
                    switch (result)
                    {
                        case CompletionResult r:
                            Dispatcher.UIThread.Post(() => CompletionReceived?.Invoke(this, r));
                            break;

                        case SignatureHelpResult r:
                            Dispatcher.UIThread.Post(() => SignatureHelpReceived?.Invoke(this, r));
                            break;

                        case HoverInfoResult r:
                            Dispatcher.UIThread.Post(() => HoverInfoReceived?.Invoke(this, r));
                            break;

                        case DiagnosticsResult r:
                            Dispatcher.UIThread.Post(() => DiagnosticsReceived?.Invoke(this, r));
                            break;

                        case GoToDefinitionResult r:
                            Dispatcher.UIThread.Post(() => GoToDefinitionReceived?.Invoke(this, r));
                            break;

                        case FindReferencesResult r:
                            Dispatcher.UIThread.Post(() => FindReferencesReceived?.Invoke(this, r));
                            break;

                        case FindImplementationsResult r:
                            Dispatcher.UIThread.Post(() => FindImplementationsReceived?.Invoke(this, r));
                            break;

                        case DocumentHighlightResult r:
                            Dispatcher.UIThread.Post(() => DocumentHighlightsReceived?.Invoke(this, r));
                            break;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error dispatching Roslyn result {ResultType}", result.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown requested
        }
    }

    public Guid Request(RoslynWorkRequest request)
    {
        _workQueue.Enqueue(request);
        return request.Id;
    }

    public void InvalidateCompletionSession(Guid sessionId)
    {
        _workQueue.InvalidateCompletionSession(sessionId);
    }

    public void Dispose()
    {
        _shutdownCts.Cancel();

        if (!_dispatcherThread.Join(TimeSpan.FromSeconds(5)))
        {
            _logger.LogWarning("RoslynQueueService dispatcher thread did not terminate in time");
        }

        _shutdownCts.Dispose();
        _workQueue.Dispose();
    }
}
