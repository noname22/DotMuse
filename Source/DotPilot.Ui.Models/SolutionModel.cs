using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;

using System.Collections.ObjectModel;

namespace DotPilot.Ui.Models;

public class SolutionModel : ObservableModel
{
    private string _name = string.Empty;
    private string _filePath = string.Empty;

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string FilePath
    {
        get => _filePath;
        set => SetProperty(ref _filePath, value);
    }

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
