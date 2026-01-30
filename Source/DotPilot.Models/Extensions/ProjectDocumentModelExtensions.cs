namespace DotPilot.Models.Extensions;

public static class ProjectDocumentModelExtensions
{
    extension(ProjectDocumentModel)
    {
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
}
