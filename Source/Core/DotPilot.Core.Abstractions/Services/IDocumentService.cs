namespace DotPilot.Core.Abstractions.Services;

public interface IDocumentService
{
    IReadOnlyList<OpenDocument> OpenDocuments { get; }
    OpenDocument? ActiveDocument { get; }

    Task<OpenDocument> OpenDocumentAsync(string filePath, CancellationToken cancellationToken = default);
    Task CloseDocumentAsync(string filePath, CancellationToken cancellationToken = default);
    Task SaveDocumentAsync(string filePath, string content, CancellationToken cancellationToken = default);
    Task SaveAllDocumentsAsync(Func<string, string?> contentProvider, CancellationToken cancellationToken = default);
    void SetActiveDocument(string filePath);

    event EventHandler<DocumentOpenedEventArgs>? DocumentOpened;
    event EventHandler<DocumentClosedEventArgs>? DocumentClosed;
    event EventHandler<DocumentSavedEventArgs>? DocumentSaved;
    event EventHandler<ActiveDocumentChangedEventArgs>? ActiveDocumentChanged;
}

public sealed class OpenDocument(string filePath, bool isDirty = false)
{
    public string FilePath { get; } = filePath;
    public string Name => Path.GetFileName(FilePath);
    public bool IsDirty { get; set; } = isDirty;
}

public sealed class DocumentOpenedEventArgs(OpenDocument document) : EventArgs
{
    public OpenDocument Document { get; } = document;
}

public sealed class DocumentClosedEventArgs(string filePath) : EventArgs
{
    public string FilePath { get; } = filePath;
}

public sealed class DocumentSavedEventArgs(string filePath) : EventArgs
{
    public string FilePath { get; } = filePath;
}

public sealed class ActiveDocumentChangedEventArgs(OpenDocument? document) : EventArgs
{
    public OpenDocument? Document { get; } = document;
}
