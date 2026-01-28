using DotPilot.Abstractions.Models;

namespace DotPilot.Abstractions.Services;

public interface IDocumentDockService
{
    object Layout { get; }
    event EventHandler? ActiveDocumentChanged;

    void OpenDocument(object model);
    void CloseDocument(string filePath);
    void CloseAllDocuments();
    object? GetActiveDocumentModel();
    object? GetDocumentModel(string filePath);
    IEnumerable<object> GetAllDocumentModels();
    void ActivateDockable(string id);
    IEnumerable<string> GetOpenWindowNames();
    void OpenWindow(string windowName);
    void CloseWindow(string windowName);
    (string? FilePath, string? WindowName) GetActiveItem();
    void SetActiveItem(string uri, string solutionDirectory);
}
