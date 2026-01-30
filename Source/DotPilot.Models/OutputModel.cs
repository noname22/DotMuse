using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class OutputModel : ObservableModel
{
    public ObservableCollection<string> Lines { get; } = [];
}
