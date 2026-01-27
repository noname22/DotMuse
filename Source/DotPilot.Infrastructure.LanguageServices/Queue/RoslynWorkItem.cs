using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;

namespace DotPilot.Infrastructure.LanguageServices.Queue;

public abstract record RoslynWorkRequest
{
    public Guid Id { get; } = Guid.NewGuid();
}

public abstract record RoslynWorkResult(Guid RequestId, bool Success, string? Error = null);

// Completion
public sealed record CompletionRequest(
    string FilePath,
    int Line,
    int Column,
    string DocumentText,
    CompletionTriggerKind TriggerKind,
    char? TriggerCharacter,
    string FilterText,
    int StartOffset) : RoslynWorkRequest;

public sealed record CompletionFilterRequest(
    Guid SessionId,
    string FilterText) : RoslynWorkRequest;

public sealed record CompletionResult(
    Guid RequestId,
    bool Success,
    IReadOnlyList<CompletionItem>? Items,
    int TotalCount,
    Guid SessionId,
    string FilterText,
    int StartOffset,
    string? Error = null) : RoslynWorkResult(RequestId, Success, Error);

// SignatureHelp
public sealed record SignatureHelpRequest(
    string FilePath,
    int Line,
    int Column,
    string DocumentText) : RoslynWorkRequest;

public sealed record SignatureHelpResult(
    Guid RequestId,
    bool Success,
    SignatureHelpInfo? SignatureHelp,
    string? Error = null) : RoslynWorkResult(RequestId, Success, Error);

// HoverInfo
public sealed record HoverInfoRequest(
    string FilePath,
    int Line,
    int Column) : RoslynWorkRequest;

public sealed record HoverInfoResult(
    Guid RequestId,
    bool Success,
    string? HoverInfo,
    string? Error = null) : RoslynWorkResult(RequestId, Success, Error);

// Diagnostics
public sealed record DiagnosticsRequest(
    string FilePath) : RoslynWorkRequest;

public sealed record DiagnosticsResult(
    Guid RequestId,
    bool Success,
    IReadOnlyList<DiagnosticInfo>? Diagnostics,
    string? Error = null) : RoslynWorkResult(RequestId, Success, Error);

// GoToDefinition
public sealed record GoToDefinitionRequest(
    string FilePath,
    int Line,
    int Column) : RoslynWorkRequest;

public sealed record GoToDefinitionResult(
    Guid RequestId,
    bool Success,
    IReadOnlyList<Location>? Locations,
    string? Error = null) : RoslynWorkResult(RequestId, Success, Error);

// FindReferences
public sealed record FindReferencesRequest(
    string FilePath,
    int Line,
    int Column) : RoslynWorkRequest;

public sealed record FindReferencesResult(
    Guid RequestId,
    bool Success,
    IReadOnlyList<Location>? Locations,
    string? Error = null) : RoslynWorkResult(RequestId, Success, Error);

// FindImplementations
public sealed record FindImplementationsRequest(
    string FilePath,
    int Line,
    int Column) : RoslynWorkRequest;

public sealed record FindImplementationsResult(
    Guid RequestId,
    bool Success,
    IReadOnlyList<Location>? Locations,
    string? Error = null) : RoslynWorkResult(RequestId, Success, Error);

// DocumentHighlight - for symbol highlighting in current document
public sealed record DocumentHighlightRequest(
    string FilePath,
    int Line,
    int Column) : RoslynWorkRequest;

public sealed record DocumentHighlightResult(
    Guid RequestId,
    bool Success,
    IReadOnlyList<DocumentHighlight>? Highlights,
    string? Error = null) : RoslynWorkResult(RequestId, Success, Error);

public sealed record DocumentHighlight(
    int StartLine,
    int StartColumn,
    int EndLine,
    int EndColumn);
