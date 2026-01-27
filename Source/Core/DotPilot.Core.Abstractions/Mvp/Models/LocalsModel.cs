using System.Collections.ObjectModel;

namespace DotPilot.Core.Abstractions.Mvp.Models;

public class LocalsModel : ObservableModel
{
    public ObservableCollection<VariableModel> Variables { get; } = [];
}
