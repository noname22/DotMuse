namespace DotPilot.Core.Abstractions.Models;

public sealed record CompletionInfo(
    IReadOnlyList<CompletionItem> Items,
    bool IsIncomplete);

public sealed record CompletionItem(
    string Label,
    string? InsertText,
    CompletionItemKind Kind,
    string? Detail,
    string? Documentation,
    int? SortPriority = null);

public enum CompletionItemKind
{
    Text,
    Method,
    Function,
    Constructor,
    Field,
    Variable,
    Class,
    Interface,
    Module,
    Property,
    Unit,
    Value,
    Enum,
    Keyword,
    Snippet,
    Color,
    File,
    Reference,
    Folder,
    EnumMember,
    Constant,
    Struct,
    Event,
    Operator,
    TypeParameter,
    Namespace
}
