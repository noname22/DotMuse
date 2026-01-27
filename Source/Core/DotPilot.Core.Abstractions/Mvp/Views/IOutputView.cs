namespace DotPilot.Core.Abstractions.Mvp.Views;

public interface IOutputView : IDockableView
{
    event EventHandler? ClearRequested;
    void ScrollToEnd();
}
