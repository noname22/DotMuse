using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Core.Abstractions.Services;

public interface ICompletionService
{
    Task<CompletionInfo> GetCompletionsAsync(
        string filePath,
        int line,
        int column,
        string documentText,
        CompletionTriggerKind triggerKind = CompletionTriggerKind.Invoked,
        char? triggerCharacter = null,
        CancellationToken cancellationToken = default);

    Task<SignatureHelpInfo?> GetSignatureHelpAsync(
        string filePath,
        int line,
        int column,
        string documentText,
        CancellationToken cancellationToken = default);

    Task<string?> GetHoverInfoAsync(
        string filePath,
        int line,
        int column,
        CancellationToken cancellationToken = default);
}

public enum CompletionTriggerKind
{
    Invoked,
    TriggerCharacter,
    TriggerForIncompleteCompletions
}
