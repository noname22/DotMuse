using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class SolutionModel : ObservableModel
{
    public string Name { get; set => SetProperty(ref field, value); } = string.Empty;
    public string FilePath { get; set => SetProperty(ref field, value); } = string.Empty;

    public ObservableCollection<ProjectModel> Projects { get; } = [];
    public ObservableCollection<SolutionFolderModel> Folders { get; } = [];
    public ObservableCollection<string> BuildTypes { get; } = [];
    public ObservableCollection<string> Platforms { get; } = [];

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

public class SolutionFolderModel : ObservableModel
{
    public string Name { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;

    public ObservableCollection<string> Items { get; } = [];
    public ObservableCollection<SolutionFolderModel> Children { get; } = [];

    public static SolutionFolderModel FromSolutionFolder(SolutionFolder folder)
    {
        var model = new SolutionFolderModel
        {
            Name = folder.Name,
            Path = folder.Name
        };

        foreach (var child in folder.SubFolders)
            model.Children.Add(FromSolutionFolder(child));

        return model;
    }
}
