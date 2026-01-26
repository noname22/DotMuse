using System.Threading.Channels;
using Avalonia.Threading;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using Microsoft.Extensions.Logging;

namespace DotPilot.LanguageServices.Queue;

public sealed class RoslynBackgroundWorkService : IRoslynBackgroundWorkService, IAsyncDisposable
{
    private const int MaxCompletionItems = 100;

    private readonly Channel<RoslynWorkRequest> _inputChannel = Channel.CreateUnbounded<RoslynWorkRequest>();
    private readonly Channel<RoslynWorkResult> _outputChannel = Channel.CreateUnbounded<RoslynWorkResult>();
    private readonly Task _workerTask;
    private readonly CancellationTokenSource _shutdownCts = new();

    private readonly Dictionary<Guid, CachedCompletionSession> _completionCache = new();

    private readonly ICompletionService _completionService;
    private readonly IDiagnosticsService _diagnosticsService;
    private readonly INavigationService _navigationService;
    private readonly ILogger<RoslynBackgroundWorkService> _logger;

    private sealed class CachedCompletionSession
    {
        public required IReadOnlyList<CompletionItem> AllItems { get; init; }
        public required DateTime CreatedAt { get; init; }
    }

    public event EventHandler<CompletionResult>? CompletionReceived;
    public event EventHandler<SignatureHelpResult>? SignatureHelpReceived;
    public event EventHandler<HoverInfoResult>? HoverInfoReceived;
    public event EventHandler<DiagnosticsResult>? DiagnosticsReceived;
    public event EventHandler<GoToDefinitionResult>? GoToDefinitionReceived;
    public event EventHandler<FindReferencesResult>? FindReferencesReceived;
    public event EventHandler<FindImplementationsResult>? FindImplementationsReceived;
    public event EventHandler<DocumentHighlightResult>? DocumentHighlightsReceived;

    public RoslynBackgroundWorkService(
        ICompletionService completionService,
        IDiagnosticsService diagnosticsService,
        INavigationService navigationService,
        ILogger<RoslynBackgroundWorkService> logger)
    {
        _completionService = completionService;
        _diagnosticsService = diagnosticsService;
        _navigationService = navigationService;
        _logger = logger;

        _workerTask = Task.Run(WorkerLoopAsync);
    }

    public void PumpEvents()
    {
        while (_outputChannel.Reader.TryRead(out var result))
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
        _inputChannel.Writer.TryWrite(request);
        return request.Id;
    }

    public void InvalidateCompletionSession(Guid sessionId)
    {
        _completionCache.Remove(sessionId);
    }

    private async Task WorkerLoopAsync()
    {
        try
        {
            await foreach (var request in _inputChannel.Reader.ReadAllAsync(_shutdownCts.Token))
            {
                try
                {
                    RoslynWorkResult result = request switch
                    {
                        CompletionRequest r => await ProcessCompletionAsync(r),
                        CompletionFilterRequest r => ProcessCompletionFilter(r),
                        SignatureHelpRequest r => await ProcessSignatureHelpAsync(r),
                        HoverInfoRequest r => await ProcessHoverInfoAsync(r),
                        DiagnosticsRequest r => await ProcessDiagnosticsAsync(r),
                        GoToDefinitionRequest r => await ProcessGoToDefinitionAsync(r),
                        FindReferencesRequest r => await ProcessFindReferencesAsync(r),
                        FindImplementationsRequest r => await ProcessFindImplementationsAsync(r),
                        DocumentHighlightRequest r => await ProcessDocumentHighlightAsync(r),
                        _ => throw new InvalidOperationException($"Unknown request type: {request.GetType().Name}")
                    };

                    await _outputChannel.Writer.WriteAsync(result, _shutdownCts.Token);
                    Dispatcher.UIThread.Post(PumpEvents, DispatcherPriority.Default);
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
        finally
        {
            _outputChannel.Writer.Complete();
        }
    }

    private async Task<CompletionResult> ProcessCompletionAsync(CompletionRequest request)
    {
        try
        {
            var completions = await _completionService.GetCompletionsAsync(
                request.FilePath,
                request.Line,
                request.Column,
                request.DocumentText,
                request.TriggerKind,
                request.TriggerCharacter,
                _shutdownCts.Token);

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

    private async Task<SignatureHelpResult> ProcessSignatureHelpAsync(SignatureHelpRequest request)
    {
        try
        {
            var signatureHelp = await _completionService.GetSignatureHelpAsync(
                request.FilePath,
                request.Line,
                request.Column,
                request.DocumentText,
                _shutdownCts.Token);

            return new SignatureHelpResult(request.Id, true, signatureHelp);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting signature help");
            return new SignatureHelpResult(request.Id, false, null, ex.Message);
        }
    }

    private async Task<HoverInfoResult> ProcessHoverInfoAsync(HoverInfoRequest request)
    {
        try
        {
            var hoverInfo = await _completionService.GetHoverInfoAsync(
                request.FilePath,
                request.Line,
                request.Column,
                _shutdownCts.Token);

            return new HoverInfoResult(request.Id, true, hoverInfo);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting hover info");
            return new HoverInfoResult(request.Id, false, null, ex.Message);
        }
    }

    private async Task<DiagnosticsResult> ProcessDiagnosticsAsync(DiagnosticsRequest request)
    {
        try
        {
            var diagnostics = await _diagnosticsService.GetDiagnosticsAsync(
                request.FilePath,
                _shutdownCts.Token);

            return new DiagnosticsResult(request.Id, true, diagnostics);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting diagnostics");
            return new DiagnosticsResult(request.Id, false, null, ex.Message);
        }
    }

    private async Task<GoToDefinitionResult> ProcessGoToDefinitionAsync(GoToDefinitionRequest request)
    {
        try
        {
            var location = await _navigationService.GoToDefinitionAsync(
                request.FilePath,
                request.Line,
                request.Column,
                _shutdownCts.Token);

            return new GoToDefinitionResult(request.Id, true, location);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting definition");
            return new GoToDefinitionResult(request.Id, false, null, ex.Message);
        }
    }

    private async Task<FindReferencesResult> ProcessFindReferencesAsync(FindReferencesRequest request)
    {
        try
        {
            var locations = await _navigationService.FindReferencesAsync(
                request.FilePath,
                request.Line,
                request.Column,
                _shutdownCts.Token);

            return new FindReferencesResult(request.Id, true, locations);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding references");
            return new FindReferencesResult(request.Id, false, null, ex.Message);
        }
    }

    private async Task<FindImplementationsResult> ProcessFindImplementationsAsync(FindImplementationsRequest request)
    {
        try
        {
            var locations = await _navigationService.FindImplementationsAsync(
                request.FilePath,
                request.Line,
                request.Column,
                _shutdownCts.Token);

            return new FindImplementationsResult(request.Id, true, locations);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding implementations");
            return new FindImplementationsResult(request.Id, false, null, ex.Message);
        }
    }

    private async Task<DocumentHighlightResult> ProcessDocumentHighlightAsync(DocumentHighlightRequest request)
    {
        try
        {
            var locations = await _navigationService.GetDocumentHighlightsAsync(
                request.FilePath,
                request.Line,
                request.Column,
                _shutdownCts.Token);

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

    public async ValueTask DisposeAsync()
    {
        _shutdownCts.Cancel();
        _inputChannel.Writer.Complete();

        try
        {
            await _workerTask.WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (TimeoutException)
        {
            _logger.LogWarning("RoslynBackgroundWorkService worker task did not terminate in time");
        }

        _shutdownCts.Dispose();
    }
}
