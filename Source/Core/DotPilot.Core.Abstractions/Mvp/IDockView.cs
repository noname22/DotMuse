namespace DotPilot.Core.Abstractions.Mvp;

public enum DockPosition { Left, Right, Top, Bottom }

public class DockableEventArgs : EventArgs
{
    public IDockableView View { get; }
    public DockableEventArgs(IDockableView view) => View = view;
}

public interface IDockView
{
    void AddDocument(IDockableView view);
    void AddTool(IDockableView view, DockPosition position);
    void CloseDocument(IDockableView view);
    void ActivateDocument(IDockableView view);
    IDockableView? ActiveDocument { get; }
    IEnumerable<IDockableView> OpenDocuments { get; }
    event EventHandler<DockableEventArgs>? DocumentActivated;
    event EventHandler<DockableEventArgs>? DocumentClosed;
}
