using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;

using System.Collections.ObjectModel;

namespace DotPilot.Ui.Models;

public class LocalsModel : ObservableModel
{
    public ObservableCollection<VariableModel> Variables { get; } = [];
}
