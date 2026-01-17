using System.Collections.Immutable;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Workspace;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Completion;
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
        Core.Abstractions.Services.CompletionTriggerKind triggerKind = Core.Abstractions.Services.CompletionTriggerKind.Invoked,
        char? triggerCharacter = null,
        CancellationToken cancellationToken = default)
    {
        var document = _workspaceManager.GetDocument(filePath);
        if (document is null)
        {
            return new CompletionInfo([], false);
        }

        var text = await document.GetTextAsync(cancellationToken);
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

    public Task<string?> GetSignatureHelpAsync(
        string filePath,
        int line,
        int column,
        CancellationToken cancellationToken = default)
    {
        // SignatureHelpService is internal in the Roslyn API
        // A full implementation would require using the workspace's SignatureHelp feature
        return Task.FromResult<string?>(null);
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
