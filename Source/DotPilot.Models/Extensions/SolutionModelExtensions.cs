namespace DotPilot.Models.Extensions;

public static class SolutionModelExtensions
{
    extension(SolutionModel)
    {
        public static SolutionModel FromSolutionInfo(SolutionInfo info)
        {
            var model = new SolutionModel
            {
                Name = info.Name,
                FilePath = info.FilePath
            };

            foreach (var project in info.Projects)
                model.Projects.Add(ProjectModel.FromProjectInfo(project));

            foreach (var folder in info.Folders)
                model.Folders.Add(SolutionFolderModel.FromSolutionFolder(folder));

            foreach (var buildType in info.BuildTypes)
                model.BuildTypes.Add(buildType);

            foreach (var platform in info.Platforms)
                model.Platforms.Add(platform);

            return model;
        }
    }
}
