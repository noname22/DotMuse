using DotPilot.Abstractions.Models;

namespace DotPilot.Ui.Abstractions.Views;

public interface IEditorView : IDockableView
{
    string FilePath { get; }

    void SetBreakpoint(int line, bool enabled);
    void ClearBreakpoints();
    void SetCurrentExecutionLine(int? line);
    void SetDiagnostics(IReadOnlyList<DiagnosticInfo> diagnostics);
    void ShowNavigationPopup(IReadOnlyList<Location> locations);
    void NavigateTo(int line, int column);
    void Focus();

    event EventHandler<BreakpointToggledEventArgs>? BreakpointToggled;
    event EventHandler<ZoomRequestedEventArgs>? ZoomRequested;
    event EventHandler<TextContentChangedEventArgs>? TextContentChanged;
    event EventHandler<NavigationRequestedEventArgs>? GoToDefinitionRequested;
    event EventHandler<NavigationRequestedEventArgs>? GoToImplementationRequested;
    event EventHandler<NavigationRequestedEventArgs>? FindReferencesRequested;
    event EventHandler<Location>? NavigationLocationSelected;

    event EventHandler? Loaded;
    event EventHandler? Unloaded;
}
