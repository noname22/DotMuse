using Microsoft.Extensions.Logging;

namespace DotPilot.LanguageServices.Queue;

public sealed class RoslynQueueService : IRoslynQueueService, IAsyncDisposable
{
    private readonly RoslynWorkQueue _workQueue;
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
    }

    public void PumpEvents()
    {
        while (_workQueue.CompletedResults.TryRead(out var result))
        {
            try
            {
                switch (result)
                {
                    case CompletionResult r:
                        CompletionReceived?.Invoke(this, r);
                        break;

                    case SignatureHelpResult r:
                        SignatureHelpReceived?.Invoke(this, r);
                        break;

                    case HoverInfoResult r:
                        HoverInfoReceived?.Invoke(this, r);
                        break;

                    case DiagnosticsResult r:
                        DiagnosticsReceived?.Invoke(this, r);
                        break;

                    case GoToDefinitionResult r:
                        GoToDefinitionReceived?.Invoke(this, r);
                        break;

                    case FindReferencesResult r:
                        FindReferencesReceived?.Invoke(this, r);
                        break;

                    case FindImplementationsResult r:
                        FindImplementationsReceived?.Invoke(this, r);
                        break;

                    case DocumentHighlightResult r:
                        DocumentHighlightsReceived?.Invoke(this, r);
                        break;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error dispatching Roslyn result {ResultType}", result.GetType().Name);
            }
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
        await _workQueue.DisposeAsync();
    }
}
