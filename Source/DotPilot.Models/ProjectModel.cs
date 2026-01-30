using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class ProjectModel : ObservableModel
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string FilePath { get; init; } = string.Empty;
    public ProjectKind Kind { get; init; }

    public ObservableCollection<ProjectDocumentModel> Documents { get; } = [];
    public ObservableCollection<ProjectReferenceModel> ProjectReferences { get; } = [];
    public ObservableCollection<PackageReferenceModel> PackageReferences { get; } = [];
}

public class ProjectReferenceModel
{
    public Guid ProjectId { get; init; }
    public string ProjectName { get; init; } = string.Empty;
}

public class PackageReferenceModel
{
    public string Name { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
}
