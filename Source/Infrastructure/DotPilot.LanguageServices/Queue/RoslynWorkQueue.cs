using System.Collections.Concurrent;
using System.Diagnostics;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using Microsoft.Extensions.Logging;

namespace DotPilot.LanguageServices.Queue;

public sealed class RoslynWorkQueue : IDisposable
{
    private readonly BlockingCollection<RoslynWorkRequest> _inputQueue = new();
    private readonly BlockingCollection<RoslynWorkResult> _outputQueue = new();
    private readonly System.Threading.Thread _workerThread;
    private readonly CancellationTokenSource _shutdownCts = new();

    private readonly ICompletionService _completionService;
    private readonly IDiagnosticsService _diagnosticsService;
    private readonly INavigationService _navigationService;
    private readonly ILogger<RoslynWorkQueue> _logger;

    public BlockingCollection<RoslynWorkResult> CompletedResults => _outputQueue;

    public RoslynWorkQueue(
        ICompletionService completionService,
        IDiagnosticsService diagnosticsService,
        INavigationService navigationService,
        ILogger<RoslynWorkQueue> logger)
    {
        _completionService = completionService;
        _diagnosticsService = diagnosticsService;
        _navigationService = navigationService;
        _logger = logger;

        _workerThread = new System.Threading.Thread(WorkerLoop)
        {
            Name = "RoslynWorkQueue Worker",
            IsBackground = true
        };
        _workerThread.Start();
    }

    public void Enqueue(RoslynWorkRequest request)
    {
        _inputQueue.Add(request);
        Debug.WriteLine($"[RoslynWorkQueue] Enqueued {request.GetType().Name} with ID {request.Id}");
    }

    private void WorkerLoop()
    {
        try
        {
            foreach (var request in _inputQueue.GetConsumingEnumerable(_shutdownCts.Token))
            {
                try
                {
                    Debug.WriteLine($"[RoslynWorkQueue] Processing {request.GetType().Name} with ID {request.Id}");
                    var stopwatch = Stopwatch.StartNew();

                    RoslynWorkResult result = request switch
                    {
                        CompletionRequest r => ProcessCompletion(r),
                        SignatureHelpRequest r => ProcessSignatureHelp(r),
                        HoverInfoRequest r => ProcessHoverInfo(r),
                        DiagnosticsRequest r => ProcessDiagnostics(r),
                        GoToDefinitionRequest r => ProcessGoToDefinition(r),
                        FindReferencesRequest r => ProcessFindReferences(r),
                        FindImplementationsRequest r => ProcessFindImplementations(r),
                        _ => throw new InvalidOperationException($"Unknown request type: {request.GetType().Name}")
                    };

                    _outputQueue.Add(result);
                    Debug.WriteLine($"[RoslynWorkQueue] Completed {request.GetType().Name} with ID {request.Id} in {stopwatch.ElapsedMilliseconds}ms");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing Roslyn work request {RequestType}", request.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException)
        {
            Debug.WriteLine("[RoslynWorkQueue] Worker loop cancelled");
        }
    }

    private CompletionResult ProcessCompletion(CompletionRequest request)
    {
        try
        {
            var completions = _completionService.GetCompletionsAsync(
                request.FilePath,
                request.Line,
                request.Column,
                request.DocumentText,
                request.TriggerKind,
                request.TriggerCharacter,
                _shutdownCts.Token).GetAwaiter().GetResult();

            return new CompletionResult(request.Id, true, completions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting completions");
            return new CompletionResult(request.Id, false, null, ex.Message);
        }
    }

    private SignatureHelpResult ProcessSignatureHelp(SignatureHelpRequest request)
    {
        try
        {
            var signatureHelp = _completionService.GetSignatureHelpAsync(
                request.FilePath,
                request.Line,
                request.Column,
                request.DocumentText,
                _shutdownCts.Token).GetAwaiter().GetResult();

            return new SignatureHelpResult(request.Id, true, signatureHelp);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting signature help");
            return new SignatureHelpResult(request.Id, false, null, ex.Message);
        }
    }

    private HoverInfoResult ProcessHoverInfo(HoverInfoRequest request)
    {
        try
        {
            var hoverInfo = _completionService.GetHoverInfoAsync(
                request.FilePath,
                request.Line,
                request.Column,
                _shutdownCts.Token).GetAwaiter().GetResult();

            return new HoverInfoResult(request.Id, true, hoverInfo);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting hover info");
            return new HoverInfoResult(request.Id, false, null, ex.Message);
        }
    }

    private DiagnosticsResult ProcessDiagnostics(DiagnosticsRequest request)
    {
        try
        {
            var diagnostics = _diagnosticsService.GetDiagnosticsAsync(
                request.FilePath,
                _shutdownCts.Token).GetAwaiter().GetResult();

            return new DiagnosticsResult(request.Id, true, diagnostics);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting diagnostics");
            return new DiagnosticsResult(request.Id, false, null, ex.Message);
        }
    }

    private GoToDefinitionResult ProcessGoToDefinition(GoToDefinitionRequest request)
    {
        try
        {
            var location = _navigationService.GoToDefinitionAsync(
                request.FilePath,
                request.Line,
                request.Column,
                _shutdownCts.Token).GetAwaiter().GetResult();

            return new GoToDefinitionResult(request.Id, true, location);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting definition");
            return new GoToDefinitionResult(request.Id, false, null, ex.Message);
        }
    }

    private FindReferencesResult ProcessFindReferences(FindReferencesRequest request)
    {
        try
        {
            var locations = _navigationService.FindReferencesAsync(
                request.FilePath,
                request.Line,
                request.Column,
                _shutdownCts.Token).GetAwaiter().GetResult();

            return new FindReferencesResult(request.Id, true, locations);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding references");
            return new FindReferencesResult(request.Id, false, null, ex.Message);
        }
    }

    private FindImplementationsResult ProcessFindImplementations(FindImplementationsRequest request)
    {
        try
        {
            var locations = _navigationService.FindImplementationsAsync(
                request.FilePath,
                request.Line,
                request.Column,
                _shutdownCts.Token).GetAwaiter().GetResult();

            return new FindImplementationsResult(request.Id, true, locations);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding implementations");
            return new FindImplementationsResult(request.Id, false, null, ex.Message);
        }
    }

    public void Dispose()
    {
        _shutdownCts.Cancel();
        _inputQueue.CompleteAdding();
        _outputQueue.CompleteAdding();

        if (!_workerThread.Join(TimeSpan.FromSeconds(5)))
        {
            _logger.LogWarning("RoslynWorkQueue worker thread did not terminate in time");
        }

        _shutdownCts.Dispose();
        _inputQueue.Dispose();
        _outputQueue.Dispose();
    }
}
