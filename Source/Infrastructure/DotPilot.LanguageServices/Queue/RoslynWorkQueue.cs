using System.Collections.Concurrent;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using Microsoft.Extensions.Logging;

namespace DotPilot.LanguageServices.Queue;

public sealed class RoslynWorkQueue : IDisposable
{
    private const int MaxCompletionItems = 100;

    private readonly BlockingCollection<RoslynWorkRequest> _inputQueue = new();
    private readonly BlockingCollection<RoslynWorkResult> _outputQueue = new();
    private readonly System.Threading.Thread _workerThread;
    private readonly CancellationTokenSource _shutdownCts = new();

    private readonly Dictionary<Guid, CachedCompletionSession> _completionCache = new();

    private readonly ICompletionService _completionService;
    private readonly IDiagnosticsService _diagnosticsService;
    private readonly INavigationService _navigationService;
    private readonly ILogger<RoslynWorkQueue> _logger;

    private sealed class CachedCompletionSession
    {
        public required IReadOnlyList<CompletionItem> AllItems { get; init; }
        public required DateTime CreatedAt { get; init; }
    }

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

    public void Enqueue(RoslynWorkRequest request) => _inputQueue.Add(request);

    private void WorkerLoop()
    {
        try
        {
            foreach (var request in _inputQueue.GetConsumingEnumerable(_shutdownCts.Token))
            {
                try
                {
                    RoslynWorkResult result = request switch
                    {
                        CompletionRequest r => ProcessCompletion(r),
                        CompletionFilterRequest r => ProcessCompletionFilter(r),
                        SignatureHelpRequest r => ProcessSignatureHelp(r),
                        HoverInfoRequest r => ProcessHoverInfo(r),
                        DiagnosticsRequest r => ProcessDiagnostics(r),
                        GoToDefinitionRequest r => ProcessGoToDefinition(r),
                        FindReferencesRequest r => ProcessFindReferences(r),
                        FindImplementationsRequest r => ProcessFindImplementations(r),
                        DocumentHighlightRequest r => ProcessDocumentHighlight(r),
                        _ => throw new InvalidOperationException($"Unknown request type: {request.GetType().Name}")
                    };

                    _outputQueue.Add(result);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing Roslyn work request {RequestType}", request.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown requested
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

            if (completions.Items.Count == 0)
            {
                return new CompletionResult(request.Id, true, [], 0, Guid.Empty, request.FilterText, request.StartOffset);
            }

            var sessionId = Guid.NewGuid();

            CleanupOldCompletionSessions();

            _completionCache[sessionId] = new CachedCompletionSession
            {
                AllItems = completions.Items,
                CreatedAt = DateTime.UtcNow
            };

            var filtered = FilterAndLimit(completions.Items, request.FilterText, MaxCompletionItems);

            return new CompletionResult(request.Id, true, filtered, completions.Items.Count, sessionId, request.FilterText, request.StartOffset);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting completions");
            return new CompletionResult(request.Id, false, null, 0, Guid.Empty, "", 0, ex.Message);
        }
    }

    private CompletionResult ProcessCompletionFilter(CompletionFilterRequest request)
    {
        if (!_completionCache.TryGetValue(request.SessionId, out var session))
        {
            return new CompletionResult(request.Id, false, null, 0, request.SessionId, request.FilterText, 0, "Session expired");
        }

        var filtered = FilterAndLimit(session.AllItems, request.FilterText, MaxCompletionItems);

        return new CompletionResult(request.Id, true, filtered, session.AllItems.Count, request.SessionId, request.FilterText, 0);
    }

    private void CleanupOldCompletionSessions()
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-5);
        var expiredSessions = _completionCache
            .Where(kvp => kvp.Value.CreatedAt < cutoff)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var sessionId in expiredSessions)
        {
            _completionCache.Remove(sessionId);
        }
    }

    public void InvalidateCompletionSession(Guid sessionId)
    {
        _completionCache.Remove(sessionId);
    }

    private static List<CompletionItem> FilterAndLimit(IReadOnlyList<CompletionItem> items, string query, int limit)
    {
        if (string.IsNullOrEmpty(query))
        {
            return items.Take(limit).ToList();
        }

        return items
            .Select(item => (Item: item, Quality: GetMatchQuality(item.Label, query)))
            .Where(x => x.Quality > 0)
            .OrderByDescending(x => x.Quality)
            .ThenBy(x => x.Item.SortPriority ?? 0)
            .Take(limit)
            .Select(x => x.Item)
            .ToList();
    }

    private static int GetMatchQuality(string itemText, string query)
    {
        if (string.IsNullOrEmpty(itemText))
            return 0;

        // Exact match (case-sensitive)
        if (itemText == query)
            return 10;

        // Exact match (case-insensitive)
        if (string.Equals(itemText, query, StringComparison.OrdinalIgnoreCase))
            return 9;

        // Prefix match (case-sensitive)
        if (itemText.StartsWith(query, StringComparison.Ordinal))
            return 8;

        // Prefix match (case-insensitive)
        if (itemText.StartsWith(query, StringComparison.OrdinalIgnoreCase))
            return 7;

        // CamelCase matching (e.g., "AME" matches "AbandonedMutexException")
        if (CamelCaseMatch(itemText, query))
            return 5;

        // Contains match (case-insensitive)
        if (itemText.Contains(query, StringComparison.OrdinalIgnoreCase))
            return 2;

        return 0;
    }

    private static bool CamelCaseMatch(string text, string query)
    {
        if (string.IsNullOrEmpty(query))
            return true;

        var queryIndex = 0;
        var queryUpper = query.ToUpperInvariant();

        for (var i = 0; i < text.Length && queryIndex < query.Length; i++)
        {
            var c = text[i];
            var isWordStart = i == 0 ||
                              char.IsUpper(c) ||
                              (i > 0 && text[i - 1] == '_');

            if (isWordStart && char.ToUpperInvariant(c) == queryUpper[queryIndex])
            {
                queryIndex++;
            }
        }

        return queryIndex == query.Length;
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

    private DocumentHighlightResult ProcessDocumentHighlight(DocumentHighlightRequest request)
    {
        try
        {
            var locations = _navigationService.GetDocumentHighlightsAsync(
                request.FilePath,
                request.Line,
                request.Column,
                _shutdownCts.Token).GetAwaiter().GetResult();

            var highlights = locations
                .Select(l => new DocumentHighlight(l.StartLine, l.StartColumn, l.EndLine, l.EndColumn))
                .ToList();

            return new DocumentHighlightResult(request.Id, true, highlights);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting document highlights");
            return new DocumentHighlightResult(request.Id, false, null, ex.Message);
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
