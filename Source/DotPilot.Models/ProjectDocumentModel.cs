using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class ProjectDocumentModel : ObservableModel
{
    public string FilePath { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public DocumentKind Kind { get; init; }
    public ObservableCollection<string> Folders { get; } = [];
}
