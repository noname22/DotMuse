namespace DotPilot.Models.Extensions;

public static class SolutionFolderModelExtensions
{
    extension(SolutionFolderModel)
    {
        public static SolutionFolderModel FromSolutionFolder(SolutionFolder folder)
        {
            var model = new SolutionFolderModel
            {
                Name = folder.Name,
                Path = folder.Name
            };

            foreach (var child in folder.SubFolders)
                model.Children.Add(SolutionFolderModel.FromSolutionFolder(child));

            return model;
        }
    }
}
