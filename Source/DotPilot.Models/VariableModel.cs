using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class VariableModel : ObservableModel
{
    public string Name { get; }
    public string Value { get; }
    public string Type { get; }
    public int VariablesReference { get; }
    public bool HasChildren { get; }

    public ObservableCollection<VariableModel> Children { get; } = [];
    public bool IsExpanded { get; set => SetProperty(ref field, value); }

    public VariableModel(Variable variable)
    {
        Name = variable.Name;
        Value = variable.Value;
        Type = variable.Type;
        VariablesReference = variable.VariablesReference;
        HasChildren = variable.HasChildren;
    }
}
