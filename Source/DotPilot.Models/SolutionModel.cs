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
}
