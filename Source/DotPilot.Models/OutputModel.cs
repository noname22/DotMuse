using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class OutputModel : ObservableModel
{
    public ObservableCollection<string> Lines { get; } = [];

    public void Clear() => Lines.Clear();
    public void AddLine(string line) => Lines.Add(line);
}
