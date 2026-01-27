using System.Collections.ObjectModel;

namespace DotPilot.Core.Abstractions.Mvp.Models;

public class OutputModel : ObservableModel
{
    public ObservableCollection<string> Lines { get; } = [];

    public void Clear() => Lines.Clear();
    public void AddLine(string line) => Lines.Add(line);
}
