using DotPilot.Core.Abstractions.Mvp.Models;

namespace DotPilot.Core.Abstractions.Mvp.Views;

public interface ILocalsView : IDockableView
{
    event EventHandler<VariableModel>? VariableExpanding;
}
