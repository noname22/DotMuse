using DotPilot.Core.Abstractions.Services;

namespace DotPilot.LanguageServices.Queue;

public interface IRoslynQueueService
{
    Guid RequestCompletion(
        string filePath,
        int line,
        int column,
        string documentText,
        CompletionTriggerKind triggerKind,
        char? triggerCharacter,
        string filterText,
        int startOffset);

    Guid RequestCompletionFilter(Guid sessionId, string filterText);

    void InvalidateCompletionSession(Guid sessionId);

    Guid RequestSignatureHelp(
        string filePath,
        int line,
        int column,
        string documentText);

    Guid RequestHoverInfo(
        string filePath,
        int line,
        int column);

    Guid RequestDiagnostics(string filePath);

    Guid RequestGoToDefinition(
        string filePath,
        int line,
        int column);

    Guid RequestFindReferences(
        string filePath,
        int line,
        int column);

    Guid RequestFindImplementations(
        string filePath,
        int line,
        int column);

    event EventHandler<CompletionResultEventArgs>? CompletionReceived;
    event EventHandler<SignatureHelpResultEventArgs>? SignatureHelpReceived;
    event EventHandler<HoverInfoResultEventArgs>? HoverInfoReceived;
    event EventHandler<DiagnosticsResultEventArgs>? DiagnosticsReceived;
    event EventHandler<GoToDefinitionResultEventArgs>? GoToDefinitionReceived;
    event EventHandler<FindReferencesResultEventArgs>? FindReferencesReceived;
    event EventHandler<FindImplementationsResultEventArgs>? FindImplementationsReceived;
}
