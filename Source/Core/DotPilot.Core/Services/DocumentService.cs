using DotPilot.Core.Abstractions.Services;

namespace DotPilot.Core.Services;

public class DocumentService : IDocumentService
{
    private readonly List<OpenDocument> _openDocuments = [];
    private OpenDocument? _activeDocument;

    public IReadOnlyList<OpenDocument> OpenDocuments => _openDocuments.AsReadOnly();
    public OpenDocument? ActiveDocument => _activeDocument;

    public event EventHandler<DocumentOpenedEventArgs>? DocumentOpened;
    public event EventHandler<DocumentClosedEventArgs>? DocumentClosed;
    public event EventHandler<DocumentSavedEventArgs>? DocumentSaved;
    public event EventHandler<DocumentChangedEventArgs>? DocumentChanged;
    public event EventHandler<ActiveDocumentChangedEventArgs>? ActiveDocumentChanged;

    public async Task<OpenDocument> OpenDocumentAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var existing = _openDocuments.FirstOrDefault(d => d.FilePath == filePath);
        if (existing is not null)
        {
            SetActiveDocument(filePath);
            return existing;
        }

        var content = await File.ReadAllTextAsync(filePath, cancellationToken);
        var document = new OpenDocument(filePath, content);

        _openDocuments.Add(document);
        SetActiveDocument(filePath);

        DocumentOpened?.Invoke(this, new DocumentOpenedEventArgs(document));

        return document;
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

    public async Task SaveDocumentAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var document = _openDocuments.FirstOrDefault(d => d.FilePath == filePath);
        if (document is null) return;

        await File.WriteAllTextAsync(filePath, document.Content, cancellationToken);
        document.IsDirty = false;

        DocumentSaved?.Invoke(this, new DocumentSavedEventArgs(filePath));
    }

    public async Task SaveAllDocumentsAsync(CancellationToken cancellationToken = default)
    {
        var dirtyDocuments = _openDocuments.Where(d => d.IsDirty).ToList();

        foreach (var document in dirtyDocuments)
        {
            await SaveDocumentAsync(document.FilePath, cancellationToken);
        }
    }

    public void SetActiveDocument(string filePath)
    {
        var document = _openDocuments.FirstOrDefault(d => d.FilePath == filePath);
        if (document is null || document == _activeDocument) return;

        _activeDocument = document;
        ActiveDocumentChanged?.Invoke(this, new ActiveDocumentChangedEventArgs(_activeDocument));
    }

    public void UpdateDocumentContent(string filePath, string content)
    {
        var document = _openDocuments.FirstOrDefault(d => d.FilePath == filePath);
        if (document is null) return;

        document.Content = content;
        document.IsDirty = true;

        DocumentChanged?.Invoke(this, new DocumentChangedEventArgs(filePath, content));
    }
}
