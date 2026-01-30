using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class SolutionFolderModel : ObservableModel
{
    public string Name { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;

    public ObservableCollection<string> Items { get; } = [];
    public ObservableCollection<SolutionFolderModel> Children { get; } = [];
}
