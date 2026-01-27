using DotPilot.Abstractions.Models;

namespace DotPilot.Abstractions.Views;

public interface ILocalsView : IDockableView
{
    event EventHandler<VariableModel>? VariableExpanding;
}
