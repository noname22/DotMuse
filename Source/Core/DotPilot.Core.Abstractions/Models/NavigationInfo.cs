namespace DotPilot.Core.Abstractions.Models;

public sealed record Location(
    string FilePath,
    int StartLine,
    int StartColumn,
    int EndLine,
    int EndColumn,
    string? SymbolName = null);

public sealed record Symbol(
    string Name,
    SymbolKind Kind,
    Location Location,
    string? ContainerName = null);

public enum SymbolKind
{
    File,
    Module,
    Namespace,
    Package,
    Class,
    Method,
    Property,
    Field,
    Constructor,
    Enum,
    Interface,
    Function,
    Variable,
    Constant,
    String,
    Number,
    Boolean,
    Array,
    Object,
    Key,
    Null,
    EnumMember,
    Struct,
    Event,
    Operator,
    TypeParameter
}
