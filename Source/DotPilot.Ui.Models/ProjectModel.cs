using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;

using System.Collections.ObjectModel;

namespace DotPilot.Ui.Models;

public class ProjectModel : ObservableModel
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string FilePath { get; init; } = string.Empty;
    public ProjectKind Kind { get; init; }

    public ObservableCollection<ProjectDocumentModel> Documents { get; } = [];
    public ObservableCollection<ProjectReferenceModel> ProjectReferences { get; } = [];
    public ObservableCollection<PackageReferenceModel> PackageReferences { get; } = [];

    public static ProjectModel FromProjectInfo(ProjectInfo info)
    {
        var model = new ProjectModel
        {
            Id = info.Id,
            Name = info.Name,
            FilePath = info.FilePath,
            Kind = info.Kind
        };

        foreach (var doc in info.Documents)
            model.Documents.Add(ProjectDocumentModel.FromDocumentInfo(doc));

        foreach (var projRef in info.ProjectReferences)
            model.ProjectReferences.Add(new ProjectReferenceModel
            {
                ProjectId = projRef.ProjectId,
                ProjectName = projRef.ProjectName
            });

        foreach (var pkgRef in info.PackageReferences)
            model.PackageReferences.Add(new PackageReferenceModel
            {
                Name = pkgRef.PackageId,
                Version = pkgRef.Version
            });

        return model;
    }
}

public class ProjectDocumentModel : ObservableModel
{
    public string FilePath { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public DocumentKind Kind { get; init; }
    public ObservableCollection<string> Folders { get; } = [];

    public static ProjectDocumentModel FromDocumentInfo(DocumentInfo info)
    {
        var model = new ProjectDocumentModel
        {
            FilePath = info.FilePath,
            Name = info.Name,
            Kind = info.Kind
        };

        foreach (var folder in info.Folders)
            model.Folders.Add(folder);

        return model;
    }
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
