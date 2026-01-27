using DotPilot.Abstractions.Models;

namespace DotPilot.Abstractions.Views;

public interface ICallStackView : IDockableView
{
    event EventHandler<StackFrameModel>? FrameDoubleClicked;
}
