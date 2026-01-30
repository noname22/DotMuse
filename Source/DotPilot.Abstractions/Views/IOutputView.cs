namespace DotPilot.Abstractions.Views;

public interface IOutputView : IDockableView
{
    event EventHandler? ClearRequested;
    void ScrollToEnd();
}
