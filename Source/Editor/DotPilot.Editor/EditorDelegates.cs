using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;

namespace DotPilot.Editor;

public delegate Task<SignatureHelpInfo?> SignatureHelpProviderDelegate(
    string filePath, int line, int column, string documentText, CancellationToken cancellationToken);

public delegate Task<CompletionInfo> CompletionProviderDelegate(
    string filePath, int line, int column, string documentText,
    CompletionTriggerKind triggerKind, char? triggerCharacter,
    CancellationToken cancellationToken);
