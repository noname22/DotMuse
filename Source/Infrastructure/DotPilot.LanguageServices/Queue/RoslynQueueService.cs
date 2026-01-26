using Avalonia.Threading;
using Microsoft.Extensions.Logging;

namespace DotPilot.LanguageServices.Queue;

public sealed class RoslynQueueService : IRoslynQueueService, IAsyncDisposable
{
    private readonly RoslynWorkQueue _workQueue;
    private readonly Task _dispatcherTask;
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

        _dispatcherTask = Task.Run(DispatcherLoopAsync);
    }

    private async Task DispatcherLoopAsync()
    {
        try
        {
            await foreach (var result in _workQueue.CompletedResults.ReadAllAsync(_shutdownCts.Token))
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

    public async ValueTask DisposeAsync()
    {
        _shutdownCts.Cancel();

        try
        {
            await _dispatcherTask.WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (TimeoutException)
        {
            _logger.LogWarning("RoslynQueueService dispatcher task did not terminate in time");
        }

        _shutdownCts.Dispose();
        await _workQueue.DisposeAsync();
    }
}
