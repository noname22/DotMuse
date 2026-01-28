using System.IO.Abstractions;
using DotPilot.Abstractions.Services;

namespace DotPilot.Core.Services;

public class DocumentService : IDocumentService
{
    private readonly IFileSystem _fs;
    private readonly List<OpenDocument> _openDocuments = [];
    private OpenDocument? _activeDocument;

    public DocumentService(IFileSystem fs)
    {
        _fs = fs;
    }

    public IReadOnlyList<OpenDocument> OpenDocuments => _openDocuments.AsReadOnly();
    public OpenDocument? ActiveDocument => _activeDocument;

    public event EventHandler<DocumentOpenedEventArgs>? DocumentOpened;
    public event EventHandler<DocumentClosedEventArgs>? DocumentClosed;
    public event EventHandler<DocumentSavedEventArgs>? DocumentSaved;
    public event EventHandler<ActiveDocumentChangedEventArgs>? ActiveDocumentChanged;

    public Task<OpenDocument> OpenDocumentAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var existing = _openDocuments.FirstOrDefault(d => d.FilePath == filePath);
        if (existing is not null)
        {
            SetActiveDocument(filePath);
            return Task.FromResult(existing);
        }

        var document = new OpenDocument(filePath);

        _openDocuments.Add(document);
        SetActiveDocument(filePath);

        DocumentOpened?.Invoke(this, new DocumentOpenedEventArgs(document));

        return Task.FromResult(document);
    }

    public Task CloseDocumentAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var document = _openDocuments.FirstOrDefault(d => d.FilePath == filePath);
        if (document is null) return Task.CompletedTask;

        _openDocuments.Remove(document);

        if (_activeDocument?.FilePath == filePath)
        {
            _activeDocument = _openDocuments.LastOrDefault();
            ActiveDocumentChanged?.Invoke(this, new ActiveDocumentChangedEventArgs(_activeDocument));
        }

        DocumentClosed?.Invoke(this, new DocumentClosedEventArgs(filePath));

        return Task.CompletedTask;
    }

    public async Task SaveDocumentAsync(string filePath, string content, CancellationToken cancellationToken = default)
    {
        var document = _openDocuments.FirstOrDefault(d => d.FilePath == filePath);
        if (document is null) return;

        await _fs.File.WriteAllTextAsync(filePath, content, cancellationToken);

        DocumentSaved?.Invoke(this, new DocumentSavedEventArgs(filePath));
    }

    public async Task SaveAllDocumentsAsync(Func<string, string?> contentProvider, Func<string, bool> isDirtyProvider, CancellationToken cancellationToken = default)
    {
        foreach (var document in _openDocuments.Where(d => isDirtyProvider(d.FilePath)))
        {
            var content = contentProvider(document.FilePath);
            if (content is not null)
            {
                await SaveDocumentAsync(document.FilePath, content, cancellationToken);
            }
        }
    }

    public void SetActiveDocument(string filePath)
    {
        var document = _openDocuments.FirstOrDefault(d => d.FilePath == filePath);
        if (document is null || document == _activeDocument) return;

        _activeDocument = document;
        ActiveDocumentChanged?.Invoke(this, new ActiveDocumentChangedEventArgs(_activeDocument));
    }
}
