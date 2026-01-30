using DotPilot.Abstractions.Models;

namespace DotPilot.Ui.Abstractions.Views;

public interface ICallStackView : IDockableView
{
    event EventHandler<StackFrameModel>? FrameDoubleClicked;
}
