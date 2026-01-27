using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Infrastructure.Workspace;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.Extensions.Logging;
using RoslynLocation = Microsoft.CodeAnalysis.Location;
using RoslynSymbolKind = Microsoft.CodeAnalysis.SymbolKind;
using ModelLocation = DotPilot.Abstractions.Models.Location;
using ModelSymbolKind = DotPilot.Abstractions.Models.SymbolKind;

namespace DotPilot.Infrastructure.LanguageServices;

public sealed class NavigationService : INavigationService
{
    private readonly WorkspaceManager _workspaceManager;
    private readonly ILogger<NavigationService> _logger;

    public NavigationService(WorkspaceManager workspaceManager, ILogger<NavigationService> logger)
    {
        _workspaceManager = workspaceManager;
        _logger = logger;
    }

    public async Task<IReadOnlyList<ModelLocation>> GoToDefinitionAsync(
        string filePath,
        int line,
        int column,
        CancellationToken cancellationToken = default)
    {
        var symbol = await FindSymbolAtPositionAsync(filePath, line, column, cancellationToken);
        if (symbol is null) return [];

        var symbolName = symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        return symbol.Locations
            .Where(l => l.IsInSource)
            .Select(l => MapLocation(l, symbolName))
            .OfType<ModelLocation>()
            .ToList();
    }

    public async Task<IReadOnlyList<ModelLocation>> FindReferencesAsync(
        string filePath,
        int line,
        int column,
        CancellationToken cancellationToken = default)
    {
        var symbol = await FindSymbolAtPositionAsync(filePath, line, column, cancellationToken);
        if (symbol is null) return [];

        var solution = _workspaceManager.CurrentSolution;
        if (solution is null) return [];

        var references = await SymbolFinder.FindReferencesAsync(symbol, solution, cancellationToken);

        return references
            .SelectMany(r =>
            {
                var symbolName = r.Definition.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
                return r.Locations.Select(l => MapReferenceLocation(l, symbolName));
            })
            .Where(l => l is not null)
            .Cast<ModelLocation>()
            .ToList();
    }

    public async Task<IReadOnlyList<ModelLocation>> FindImplementationsAsync(
        string filePath,
        int line,
        int column,
        CancellationToken cancellationToken = default)
    {
        var symbol = await FindSymbolAtPositionAsync(filePath, line, column, cancellationToken);
        if (symbol is null) return [];

        var solution = _workspaceManager.CurrentSolution;
        if (solution is null) return [];

        var implementations = symbol switch
        {
            INamedTypeSymbol typeSymbol when typeSymbol.TypeKind == TypeKind.Interface =>
                await SymbolFinder.FindImplementationsAsync(typeSymbol, solution, cancellationToken: cancellationToken),
            IMethodSymbol methodSymbol =>
                await FindMethodImplementationsAsync(methodSymbol, solution, cancellationToken),
            _ => []
        };

        return implementations
            .SelectMany(s => s.Locations
                .Where(l => l.IsInSource)
                .Select(l => MapLocation(l, s.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat))))
            .Where(l => l is not null)
            .Cast<ModelLocation>()
            .ToList();
    }

    public async Task<IReadOnlyList<Symbol>> GetDocumentSymbolsAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        var document = _workspaceManager.GetDocument(filePath);
        if (document is null) return [];

        var semanticModel = await document.GetSemanticModelAsync(cancellationToken);
        if (semanticModel is null) return [];

        var root = await document.GetSyntaxRootAsync(cancellationToken);
        if (root is null) return [];

        var symbols = new List<Symbol>();
        CollectSymbols(semanticModel, root, symbols, cancellationToken);

        return symbols;
    }

    public async Task<IReadOnlyList<Symbol>> SearchSymbolsAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        var solution = _workspaceManager.CurrentSolution;
        if (solution is null) return [];

        var symbols = await SymbolFinder.FindSourceDeclarationsWithPatternAsync(
            solution,
            query,
            SymbolFilter.TypeAndMember,
            cancellationToken);

        return symbols
            .Select(s =>
            {
                var location = s.Locations.FirstOrDefault(l => l.IsInSource);
                if (location is null) return null;

                var mappedLocation = MapLocation(location);
                if (mappedLocation is null) return null;

                return new Symbol(
                    s.Name,
                    MapSymbolKind(s),
                    mappedLocation,
                    s.ContainingType?.Name);
            })
            .Where(s => s is not null)
            .Cast<Symbol>()
            .ToList();
    }

    public async Task<IReadOnlyList<ModelLocation>> GetDocumentHighlightsAsync(
        string filePath,
        int line,
        int column,
        CancellationToken cancellationToken = default)
    {
        var document = _workspaceManager.GetDocument(filePath);
        if (document is null) return [];

        var solution = _workspaceManager.CurrentSolution;
        if (solution is null) return [];

        // Use semantic model directly to handle tuple expressions correctly
        var symbol = await FindReferencedSymbolAtPositionAsync(document, line, column, cancellationToken);
        if (symbol is null) return [];

        var results = new List<ModelLocation>();

        // Include the definition location if it's in the same document
        foreach (var definitionLocation in symbol.Locations.Where(l => l.IsInSource && l.SourceTree?.FilePath == filePath))
        {
            var mapped = MapLocation(definitionLocation);
            if (mapped is not null)
            {
                results.Add(mapped);
            }
        }

        // Find all references, but only in the current document
        var documentSet = System.Collections.Immutable.ImmutableHashSet.Create(document);
        var references = await SymbolFinder.FindReferencesAsync(symbol, solution, documentSet, cancellationToken);

        foreach (var referenceGroup in references)
        {
            foreach (var refLocation in referenceGroup.Locations)
            {
                var mapped = MapReferenceLocation(refLocation);
                if (mapped is not null && mapped.FilePath == filePath)
                {
                    // Avoid duplicates (definition might also be in references)
                    if (!results.Any(r =>
                        r.StartLine == mapped.StartLine &&
                        r.StartColumn == mapped.StartColumn &&
                        r.EndLine == mapped.EndLine &&
                        r.EndColumn == mapped.EndColumn))
                    {
                        results.Add(mapped);
                    }
                }
            }
        }

        return results;
    }

    private static async Task<ISymbol?> FindReferencedSymbolAtPositionAsync(
        Document document,
        int line,
        int column,
        CancellationToken cancellationToken)
    {
        var text = await document.GetTextAsync(cancellationToken);
        var position = text.Lines.GetPosition(new Microsoft.CodeAnalysis.Text.LinePosition(line - 1, column - 1));

        var root = await document.GetSyntaxRootAsync(cancellationToken);
        if (root is null) return null;

        var token = root.FindToken(position);
        if (token.Span.Length == 0) return null;

        // Find the identifier node
        var node = token.Parent;
        if (node is null) return null;

        var semanticModel = await document.GetSemanticModelAsync(cancellationToken);
        if (semanticModel is null) return null;

        // GetSymbolInfo gives us the actual referenced symbol, not inferred tuple elements
        var symbolInfo = semanticModel.GetSymbolInfo(node, cancellationToken);
        var symbol = symbolInfo.Symbol;

        // If no direct symbol, check if it's a declaration
        symbol ??= semanticModel.GetDeclaredSymbol(node, cancellationToken);

        // Fall back to SymbolFinder if needed
        symbol ??= await SymbolFinder.FindSymbolAtPositionAsync(document, position, cancellationToken);

        return symbol;
    }

    private async Task<ISymbol?> FindSymbolAtPositionAsync(
        string filePath,
        int line,
        int column,
        CancellationToken cancellationToken)
    {
        var document = _workspaceManager.GetDocument(filePath);
        if (document is null) return null;

        var text = await document.GetTextAsync(cancellationToken);
        var position = text.Lines.GetPosition(new Microsoft.CodeAnalysis.Text.LinePosition(line - 1, column - 1));

        var symbol = await SymbolFinder.FindSymbolAtPositionAsync(document, position, cancellationToken);
        return symbol;
    }

    private static async Task<IEnumerable<ISymbol>> FindMethodImplementationsAsync(
        IMethodSymbol methodSymbol,
        Solution solution,
        CancellationToken cancellationToken)
    {
        if (methodSymbol.ContainingType.TypeKind == TypeKind.Interface)
        {
            var implementations = await SymbolFinder.FindImplementationsAsync(
                methodSymbol.ContainingType, solution, cancellationToken: cancellationToken);

            return implementations
                .SelectMany(t => t.GetMembers())
                .OfType<IMethodSymbol>()
                .Where(m => m.Name == methodSymbol.Name);
        }

        if (methodSymbol.IsVirtual || methodSymbol.IsAbstract || methodSymbol.IsOverride)
        {
            return await SymbolFinder.FindOverridesAsync(methodSymbol, solution, cancellationToken: cancellationToken);
        }

        return [];
    }

    private static void CollectSymbols(
        SemanticModel semanticModel,
        SyntaxNode node,
        List<Symbol> symbols,
        CancellationToken cancellationToken)
    {
        var symbol = semanticModel.GetDeclaredSymbol(node, cancellationToken);
        if (symbol is not null && ShouldIncludeSymbol(symbol))
        {
            var location = symbol.Locations.FirstOrDefault(l => l.IsInSource);
            if (location is not null)
            {
                var mappedLocation = MapLocation(location);
                if (mappedLocation is not null)
                {
                    symbols.Add(new Symbol(
                        symbol.Name,
                        MapSymbolKind(symbol),
                        mappedLocation,
                        symbol.ContainingType?.Name));
                }
            }
        }

        foreach (var child in node.ChildNodes())
        {
            CollectSymbols(semanticModel, child, symbols, cancellationToken);
        }
    }

    private static bool ShouldIncludeSymbol(ISymbol symbol)
    {
        return symbol switch
        {
            INamespaceSymbol => true,
            INamedTypeSymbol => true,
            IMethodSymbol method => method.MethodKind == MethodKind.Ordinary,
            IPropertySymbol => true,
            IFieldSymbol field => !field.IsImplicitlyDeclared,
            IEventSymbol => true,
            _ => false
        };
    }

    private static ModelLocation? MapLocation(RoslynLocation location, string? symbolName = null)
    {
        if (!location.IsInSource) return null;

        var lineSpan = location.GetLineSpan();
        return new ModelLocation(
            location.SourceTree?.FilePath ?? string.Empty,
            lineSpan.StartLinePosition.Line + 1,
            lineSpan.StartLinePosition.Character + 1,
            lineSpan.EndLinePosition.Line + 1,
            lineSpan.EndLinePosition.Character + 1,
            symbolName);
    }

    private static ModelLocation? MapReferenceLocation(ReferenceLocation referenceLocation, string? symbolName = null)
    {
        return MapLocation(referenceLocation.Location, symbolName);
    }

    private static ModelSymbolKind MapSymbolKind(ISymbol symbol)
    {
        return symbol switch
        {
            INamespaceSymbol => ModelSymbolKind.Namespace,
            INamedTypeSymbol typeSymbol => typeSymbol.TypeKind switch
            {
                TypeKind.Class => ModelSymbolKind.Class,
                TypeKind.Interface => ModelSymbolKind.Interface,
                TypeKind.Struct => ModelSymbolKind.Struct,
                TypeKind.Enum => ModelSymbolKind.Enum,
                TypeKind.Delegate => ModelSymbolKind.Function,
                _ => ModelSymbolKind.Class
            },
            IMethodSymbol method => method.MethodKind == MethodKind.Constructor
                ? ModelSymbolKind.Constructor
                : ModelSymbolKind.Method,
            IPropertySymbol => ModelSymbolKind.Property,
            IFieldSymbol field => field.IsConst ? ModelSymbolKind.Constant : ModelSymbolKind.Field,
            IEventSymbol => ModelSymbolKind.Event,
            IParameterSymbol => ModelSymbolKind.Variable,
            ILocalSymbol => ModelSymbolKind.Variable,
            ITypeParameterSymbol => ModelSymbolKind.TypeParameter,
            _ => ModelSymbolKind.Variable
        };
    }
}
