using DotPilot.Abstractions.Models;

namespace DotPilot.Ui.Abstractions.Views;

public interface ILocalsView : IDockableView
{
    event EventHandler<VariableModel>? VariableExpanding;
}
