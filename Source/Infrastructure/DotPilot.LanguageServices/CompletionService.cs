using System.Collections.Immutable;
using System.Xml.Linq;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Workspace;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Completion;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.QuickInfo;
using Microsoft.Extensions.Logging;
using RoslynCompletionTrigger = Microsoft.CodeAnalysis.Completion.CompletionTrigger;

namespace DotPilot.LanguageServices;

public sealed class CompletionService : ICompletionService
{
    private readonly WorkspaceManager _workspaceManager;
    private readonly ILogger<CompletionService> _logger;

    public CompletionService(WorkspaceManager workspaceManager, ILogger<CompletionService> logger)
    {
        _workspaceManager = workspaceManager;
        _logger = logger;
    }

    public async Task<CompletionInfo> GetCompletionsAsync(
        string filePath,
        int line,
        int column,
        string documentText,
        Core.Abstractions.Services.CompletionTriggerKind triggerKind = Core.Abstractions.Services.CompletionTriggerKind.Invoked,
        char? triggerCharacter = null,
        CancellationToken cancellationToken = default)
    {
        var document = _workspaceManager.GetDocument(filePath);
        if (document is null)
        {
            return new CompletionInfo([], false);
        }

        await _workspaceManager.UpdateDocumentAsync(document.Id, documentText, cancellationToken).ConfigureAwait(false);

        document = _workspaceManager.GetDocument(filePath);
        if (document is null)
        {
            return new CompletionInfo([], false);
        }

        var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        var position = text.Lines.GetPosition(new Microsoft.CodeAnalysis.Text.LinePosition(line - 1, column - 1));

        var completionService = Microsoft.CodeAnalysis.Completion.CompletionService.GetService(document);
        if (completionService is null)
        {
            return new CompletionInfo([], false);
        }

        var trigger = triggerKind switch
        {
            Core.Abstractions.Services.CompletionTriggerKind.TriggerCharacter when triggerCharacter.HasValue =>
                RoslynCompletionTrigger.CreateInsertionTrigger(triggerCharacter.Value),
            _ => RoslynCompletionTrigger.Invoke
        };

        var completions = await completionService.GetCompletionsAsync(document, position, trigger, cancellationToken: cancellationToken);

        if (completions is null)
        {
            return new CompletionInfo([], false);
        }

        var items = completions.ItemsList
            .Select(item => new Core.Abstractions.Models.CompletionItem(
                item.DisplayText,
                item.DisplayText,
                MapCompletionItemKind(item.Tags),
                item.InlineDescription,
                null,
                item.SortText?.GetHashCode()))
            .ToList();

        return new CompletionInfo(items, false);
    }

    public async Task<SignatureHelpInfo?> GetSignatureHelpAsync(
        string filePath,
        int line,
        int column,
        string documentText,
        CancellationToken cancellationToken = default)
    {
        var document = _workspaceManager.GetDocument(filePath);
        if (document is null) return null;

        // Update the workspace with the current editor text
        await _workspaceManager.UpdateDocumentAsync(document.Id, documentText, cancellationToken).ConfigureAwait(false);

        // Re-fetch the document after update
        document = _workspaceManager.GetDocument(filePath);
        if (document is null) return null;

        var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        var position = text.Lines.GetPosition(new Microsoft.CodeAnalysis.Text.LinePosition(line - 1, column - 1));

        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null) return null;

        var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (semanticModel is null) return null;

        var (argumentList, activeParameter) = FindArgumentListContext(root, position);
        if (argumentList is null) return null;

        var signatures = GetSignaturesFromArgumentList(argumentList, semanticModel);
        if (signatures.Count == 0) return null;

        var activeSignature = FindBestSignature(signatures, activeParameter);

        return new SignatureHelpInfo(signatures, activeSignature, activeParameter);
    }

    private static (ArgumentListSyntax? ArgumentList, int ActiveParameter) FindArgumentListContext(SyntaxNode root, int position)
    {
        var token = root.FindToken(position);
        if (token == default) return (null, 0);

        var node = token.Parent;
        while (node is not null)
        {
            switch (node)
            {
                case ArgumentListSyntax argList:
                    var activeParam = CountCommasBeforePosition(argList, position);
                    return (argList, activeParam);

                case BracketedArgumentListSyntax:
                    return (null, 0);
            }

            node = node.Parent;
        }

        return (null, 0);
    }

    private static int CountCommasBeforePosition(ArgumentListSyntax argumentList, int position)
    {
        var commaCount = 0;
        foreach (var comma in argumentList.Arguments.GetSeparators())
        {
            if (comma.SpanStart < position)
                commaCount++;
            else
                break;
        }
        return commaCount;
    }

    private static List<SignatureInfo> GetSignaturesFromArgumentList(ArgumentListSyntax argumentList, SemanticModel semanticModel)
    {
        var signatures = new List<SignatureInfo>();

        var parentExpression = argumentList.Parent;
        if (parentExpression is null) return signatures;

        ImmutableArray<ISymbol> candidateSymbols;
        switch (parentExpression)
        {
            case InvocationExpressionSyntax invocation:
                // Get the method group from the expression (e.g., Console.WriteLine)
                // This gives us ALL overloads, not just the resolved one
                var memberGroup = semanticModel.GetMemberGroup(invocation.Expression);
                if (memberGroup.Length > 0)
                {
                    candidateSymbols = memberGroup;
                }
                else
                {
                    // Fallback to symbol info if member group is empty
                    var invocationInfo = semanticModel.GetSymbolInfo(invocation);
                    candidateSymbols = GetCandidateSymbols(invocationInfo);
                }
                break;

            case ObjectCreationExpressionSyntax objectCreation:
                // For constructors, get all constructors from the type
                var typeInfo = semanticModel.GetTypeInfo(objectCreation);
                if (typeInfo.Type is INamedTypeSymbol namedType)
                {
                    candidateSymbols = namedType.Constructors
                        .Where(c => c.DeclaredAccessibility == Accessibility.Public)
                        .Cast<ISymbol>()
                        .ToImmutableArray();
                }
                else
                {
                    var creationInfo = semanticModel.GetSymbolInfo(objectCreation);
                    candidateSymbols = GetCandidateSymbols(creationInfo);
                }
                break;

            default:
                return signatures;
        }

        foreach (var symbol in candidateSymbols)
        {
            if (symbol is IMethodSymbol method)
            {
                var signature = CreateSignatureInfo(method);
                signatures.Add(signature);
            }
        }

        return signatures;
    }

    private static ImmutableArray<ISymbol> GetCandidateSymbols(SymbolInfo symbolInfo)
    {
        if (symbolInfo.Symbol is not null)
        {
            var builder = ImmutableArray.CreateBuilder<ISymbol>();
            builder.Add(symbolInfo.Symbol);
            builder.AddRange(symbolInfo.CandidateSymbols);
            return builder.ToImmutable();
        }

        return symbolInfo.CandidateSymbols;
    }

    private static SignatureInfo CreateSignatureInfo(IMethodSymbol method)
    {
        var label = method.ToDisplayString(new SymbolDisplayFormat(
            memberOptions: SymbolDisplayMemberOptions.IncludeParameters |
                           SymbolDisplayMemberOptions.IncludeType |
                           SymbolDisplayMemberOptions.IncludeContainingType,
            parameterOptions: SymbolDisplayParameterOptions.IncludeType |
                              SymbolDisplayParameterOptions.IncludeName |
                              SymbolDisplayParameterOptions.IncludeDefaultValue,
            genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
            miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes));

        var documentation = GetDocumentation(method);

        var parameters = method.Parameters.Select(p => new Core.Abstractions.Models.ParameterInfo(
            FormatParameter(p),
            GetParameterDocumentation(method, p.Name))).ToList();

        return new SignatureInfo(label, documentation, parameters);
    }

    private static string FormatParameter(IParameterSymbol parameter)
    {
        var type = parameter.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        return $"{type} {parameter.Name}";
    }

    private static string? GetDocumentation(ISymbol symbol)
    {
        var xmlDoc = symbol.GetDocumentationCommentXml();
        if (string.IsNullOrEmpty(xmlDoc)) return null;

        try
        {
            var doc = XDocument.Parse(xmlDoc);
            var summary = doc.Descendants("summary").FirstOrDefault();
            return summary?.Value.Trim();
        }
        catch
        {
            return null;
        }
    }

    private static string? GetParameterDocumentation(IMethodSymbol method, string parameterName)
    {
        var xmlDoc = method.GetDocumentationCommentXml();
        if (string.IsNullOrEmpty(xmlDoc)) return null;

        try
        {
            var doc = XDocument.Parse(xmlDoc);
            var paramElement = doc.Descendants("param")
                .FirstOrDefault(p => p.Attribute("name")?.Value == parameterName);
            return paramElement?.Value.Trim();
        }
        catch
        {
            return null;
        }
    }

    private static int FindBestSignature(List<SignatureInfo> signatures, int activeParameter)
    {
        // Sort indices by parameter count to prefer simpler signatures
        var sortedIndices = signatures
            .Select((sig, idx) => (Index: idx, ParamCount: sig.Parameters.Count))
            .OrderBy(x => x.ParamCount)
            .ToList();

        // Find the first signature that can accommodate the active parameter
        // A signature with N parameters can handle activeParameter values 0 to N-1
        // For activeParameter = 0, a parameterless signature is also valid
        foreach (var (index, paramCount) in sortedIndices)
        {
            if (paramCount >= activeParameter + 1 || (activeParameter == 0 && paramCount == 0))
            {
                return index;
            }
        }

        // Fallback: return the signature with the most parameters
        return sortedIndices.LastOrDefault().Index;
    }

    public async Task<string?> GetHoverInfoAsync(
        string filePath,
        int line,
        int column,
        CancellationToken cancellationToken = default)
    {
        var document = _workspaceManager.GetDocument(filePath);
        if (document is null) return null;

        var text = await document.GetTextAsync(cancellationToken);
        var position = text.Lines.GetPosition(new Microsoft.CodeAnalysis.Text.LinePosition(line - 1, column - 1));

        var quickInfoService = QuickInfoService.GetService(document);
        if (quickInfoService is null) return null;

        var quickInfo = await quickInfoService.GetQuickInfoAsync(document, position, cancellationToken);
        if (quickInfo is null) return null;

        var sections = quickInfo.Sections
            .Select(s => s.Text)
            .Where(t => !string.IsNullOrWhiteSpace(t));

        return string.Join("\n\n", sections);
    }

    private static CompletionItemKind MapCompletionItemKind(ImmutableArray<string> tags)
    {
        if (tags.Length == 0) return CompletionItemKind.Text;

        var primaryTag = tags[0];
        return primaryTag switch
        {
            "Method" or "ExtensionMethod" => CompletionItemKind.Method,
            "Property" => CompletionItemKind.Property,
            "Field" => CompletionItemKind.Field,
            "Local" or "Parameter" => CompletionItemKind.Variable,
            "Class" => CompletionItemKind.Class,
            "Interface" => CompletionItemKind.Interface,
            "Struct" => CompletionItemKind.Struct,
            "Enum" => CompletionItemKind.Enum,
            "EnumMember" => CompletionItemKind.EnumMember,
            "Namespace" => CompletionItemKind.Namespace,
            "Keyword" => CompletionItemKind.Keyword,
            "Constant" => CompletionItemKind.Constant,
            "Event" => CompletionItemKind.Event,
            "Delegate" => CompletionItemKind.Function,
            "TypeParameter" => CompletionItemKind.TypeParameter,
            "Snippet" => CompletionItemKind.Snippet,
            _ => CompletionItemKind.Text
        };
    }
}
