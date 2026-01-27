using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;

namespace DotPilot.Ui.Views.Editor;

public delegate Task<SignatureHelpInfo?> SignatureHelpProviderDelegate(
    string filePath, int line, int column, string documentText, CancellationToken cancellationToken);

public delegate Task<CompletionInfo> CompletionProviderDelegate(
    string filePath, int line, int column, string documentText,
    CompletionTriggerKind triggerKind, char? triggerCharacter,
    CancellationToken cancellationToken);
