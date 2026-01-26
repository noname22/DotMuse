using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Core.Abstractions.Services;

public interface INavigationService
{
    Task<IReadOnlyList<Location>> GoToDefinitionAsync(
        string filePath,
        int line,
        int column,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Location>> FindReferencesAsync(
        string filePath,
        int line,
        int column,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Location>> FindImplementationsAsync(
        string filePath,
        int line,
        int column,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Symbol>> GetDocumentSymbolsAsync(
        string filePath,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Symbol>> SearchSymbolsAsync(
        string query,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Location>> GetDocumentHighlightsAsync(
        string filePath,
        int line,
        int column,
        CancellationToken cancellationToken = default);
}
