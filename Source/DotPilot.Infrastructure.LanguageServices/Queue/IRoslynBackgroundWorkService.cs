namespace DotPilot.Infrastructure.LanguageServices.Queue;

public interface IRoslynBackgroundWorkService
{
    Guid Request(RoslynWorkRequest request);

    void InvalidateCompletionSession(Guid sessionId);

    event EventHandler<CompletionResult>? CompletionReceived;
    event EventHandler<SignatureHelpResult>? SignatureHelpReceived;
    event EventHandler<HoverInfoResult>? HoverInfoReceived;
    event EventHandler<DiagnosticsResult>? DiagnosticsReceived;
    event EventHandler<GoToDefinitionResult>? GoToDefinitionReceived;
    event EventHandler<FindReferencesResult>? FindReferencesReceived;
    event EventHandler<FindImplementationsResult>? FindImplementationsReceived;
    event EventHandler<DocumentHighlightResult>? DocumentHighlightsReceived;
}
