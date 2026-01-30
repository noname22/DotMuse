using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class LocalsModel : ObservableModel
{
    public ObservableCollection<VariableModel> Variables { get; } = [];
}
