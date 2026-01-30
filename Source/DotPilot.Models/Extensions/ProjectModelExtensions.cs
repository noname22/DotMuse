namespace DotPilot.Models.Extensions;

public static class ProjectModelExtensions
{
    extension(ProjectModel)
    {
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
}
