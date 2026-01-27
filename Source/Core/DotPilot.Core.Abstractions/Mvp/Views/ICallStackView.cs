using DotPilot.Core.Abstractions.Mvp.Models;

namespace DotPilot.Core.Abstractions.Mvp.Views;

public interface ICallStackView : IDockableView
{
    event EventHandler<StackFrameModel>? FrameDoubleClicked;
}
