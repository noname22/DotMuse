using System.ComponentModel;
using DotPilot.Abstractions.Views;
using DotPilot.Ui.Views.Dock;

namespace DotPilot.Ui.Views.Factories;

public class AvaloniaDockView : IDockView
{
    private readonly DotPilotDockFactory _factory;
    private readonly Dictionary<string, IDockableView> _views = new();

    public AvaloniaDockView(DotPilotDockFactory factory)
    {
        _factory = factory;

        if (_factory.DocumentDock is INotifyPropertyChanged npc)
            npc.PropertyChanged += OnDocumentDockPropertyChanged;
    }

    public IDockableView? ActiveDocument
    {
        get
        {
            var active = _factory.DocumentDock?.ActiveDockable;
            return active?.Id is not null ? _views.GetValueOrDefault(active.Id) : null;
        }
    }

    public IEnumerable<IDockableView> OpenDocuments =>
        _views.Values.Where(v => IsOpen(v.Id));

    public event EventHandler<DockableEventArgs>? DocumentActivated;
    public event EventHandler<DockableEventArgs>? DocumentClosed;

    public void AddDocument(IDockableView view)
    {
        if (!string.IsNullOrEmpty(view.Id))
            _views[view.Id] = view;
    }

    public void AddTool(IDockableView view, DockPosition position)
    {
        if (!string.IsNullOrEmpty(view.Id))
            _views[view.Id] = view;
    }

    public void CloseDocument(IDockableView view)
    {
        if (string.IsNullOrEmpty(view.Id)) return;
        _views.Remove(view.Id);
        DocumentClosed?.Invoke(this, new DockableEventArgs(view));
    }

    public void ActivateDocument(IDockableView view)
    {
        if (!string.IsNullOrEmpty(view.Id))
            _factory.ActivateDockable(view.Id);
    }

    private void OnDocumentDockPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != "ActiveDockable") return;
        if (ActiveDocument is { } active)
            DocumentActivated?.Invoke(this, new DockableEventArgs(active));
    }

    private bool IsOpen(string id) =>
        _factory.DocumentDock?.VisibleDockables?.Any(d => d.Id == id) ?? false;
}
