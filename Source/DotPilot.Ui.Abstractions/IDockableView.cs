namespace DotPilot.Ui.Abstractions;

public interface IDockableView : IView
{
    string Title { get; set; }
    string Id { get; set; }
    bool CanClose { get; }
    bool CanFloat { get; }
    bool CanPin { get; }
}
