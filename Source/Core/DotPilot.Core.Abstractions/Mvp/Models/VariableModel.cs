using System.Collections.ObjectModel;
using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Core.Abstractions.Mvp.Models;

public class VariableModel : ObservableModel
{
    private bool _isExpanded;

    public string Name { get; }
    public string Value { get; }
    public string Type { get; }
    public int VariablesReference { get; }
    public bool HasChildren { get; }
    public ObservableCollection<VariableModel> Children { get; } = [];

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public VariableModel(Variable variable)
    {
        Name = variable.Name;
        Value = variable.Value;
        Type = variable.Type;
        VariablesReference = variable.VariablesReference;
        HasChildren = variable.HasChildren;
    }
}
