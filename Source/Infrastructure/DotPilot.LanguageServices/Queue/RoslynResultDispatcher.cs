using System.Diagnostics;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;

namespace DotPilot.LanguageServices.Queue;

public sealed class RoslynResultDispatcher : IDisposable
{
    private readonly RoslynWorkQueue _workQueue;
    private readonly System.Threading.Thread _dispatcherThread;
    private readonly CancellationTokenSource _shutdownCts = new();
    private readonly ILogger<RoslynResultDispatcher> _logger;

    public event EventHandler<CompletionResultEventArgs>? CompletionReceived;
    public event EventHandler<SignatureHelpResultEventArgs>? SignatureHelpReceived;
    public event EventHandler<HoverInfoResultEventArgs>? HoverInfoReceived;
    public event EventHandler<DiagnosticsResultEventArgs>? DiagnosticsReceived;
    public event EventHandler<GoToDefinitionResultEventArgs>? GoToDefinitionReceived;
    public event EventHandler<FindReferencesResultEventArgs>? FindReferencesReceived;
    public event EventHandler<FindImplementationsResultEventArgs>? FindImplementationsReceived;

    public RoslynResultDispatcher(RoslynWorkQueue workQueue, ILogger<RoslynResultDispatcher> logger)
    {
        _workQueue = workQueue;
        _logger = logger;

        _dispatcherThread = new System.Threading.Thread(DispatcherLoop)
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
                    Debug.WriteLine($"[RoslynResultDispatcher] Dispatching {result.GetType().Name} with ID {result.RequestId}");

                    switch (result)
                    {
                        case CompletionResult r:
                            Dispatcher.UIThread.Post(() =>
                                CompletionReceived?.Invoke(this, new CompletionResultEventArgs(r)));
                            break;

                        case SignatureHelpResult r:
                            Dispatcher.UIThread.Post(() =>
                                SignatureHelpReceived?.Invoke(this, new SignatureHelpResultEventArgs(r)));
                            break;

                        case HoverInfoResult r:
                            Dispatcher.UIThread.Post(() =>
                                HoverInfoReceived?.Invoke(this, new HoverInfoResultEventArgs(r)));
                            break;

                        case DiagnosticsResult r:
                            Dispatcher.UIThread.Post(() =>
                                DiagnosticsReceived?.Invoke(this, new DiagnosticsResultEventArgs(r)));
                            break;

                        case GoToDefinitionResult r:
                            Dispatcher.UIThread.Post(() =>
                                GoToDefinitionReceived?.Invoke(this, new GoToDefinitionResultEventArgs(r)));
                            break;

                        case FindReferencesResult r:
                            Dispatcher.UIThread.Post(() =>
                                FindReferencesReceived?.Invoke(this, new FindReferencesResultEventArgs(r)));
                            break;

                        case FindImplementationsResult r:
                            Dispatcher.UIThread.Post(() =>
                                FindImplementationsReceived?.Invoke(this, new FindImplementationsResultEventArgs(r)));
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
            Debug.WriteLine("[RoslynResultDispatcher] Dispatcher loop cancelled");
        }
    }

    public void Dispose()
    {
        _shutdownCts.Cancel();

        if (!_dispatcherThread.Join(TimeSpan.FromSeconds(5)))
        {
            _logger.LogWarning("RoslynResultDispatcher thread did not terminate in time");
        }

        _shutdownCts.Dispose();
    }
}

public sealed class CompletionResultEventArgs(CompletionResult result) : EventArgs
{
    public CompletionResult Result { get; } = result;
}

public sealed class SignatureHelpResultEventArgs(SignatureHelpResult result) : EventArgs
{
    public SignatureHelpResult Result { get; } = result;
}

public sealed class HoverInfoResultEventArgs(HoverInfoResult result) : EventArgs
{
    public HoverInfoResult Result { get; } = result;
}

public sealed class DiagnosticsResultEventArgs(DiagnosticsResult result) : EventArgs
{
    public DiagnosticsResult Result { get; } = result;
}

public sealed class GoToDefinitionResultEventArgs(GoToDefinitionResult result) : EventArgs
{
    public GoToDefinitionResult Result { get; } = result;
}

public sealed class FindReferencesResultEventArgs(FindReferencesResult result) : EventArgs
{
    public FindReferencesResult Result { get; } = result;
}

public sealed class FindImplementationsResultEventArgs(FindImplementationsResult result) : EventArgs
{
    public FindImplementationsResult Result { get; } = result;
}
