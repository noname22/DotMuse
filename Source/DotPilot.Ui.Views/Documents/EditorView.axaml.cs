using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using DotPilot.Abstractions.Models;
using DotPilot.Ui.Models;
using DotPilot.Abstractions.Views;
using DotPilot.Ui.Views.Editor;
using DotPilot.Infrastructure.LanguageServices.Queue;
using Microsoft.Extensions.DependencyInjection;
using Location = DotPilot.Abstractions.Models.Location;
using ViewBreakpointToggledEventArgs = DotPilot.Abstractions.Views.BreakpointToggledEventArgs;
using ViewZoomRequestedEventArgs = DotPilot.Abstractions.Views.ZoomRequestedEventArgs;
using ViewTextContentChangedEventArgs = DotPilot.Abstractions.Views.TextContentChangedEventArgs;
using ViewNavigationRequestedEventArgs = DotPilot.Abstractions.Views.NavigationRequestedEventArgs;

namespace DotPilot.Ui.Views.Documents;

public partial class EditorView : UserControl, IEditorView, IServiceConsumer
{
    private IServiceProvider? _services;
    private TextEditorBase? _editor;
    private string _title = "Document";
    private string _id = string.Empty;
    private string _filePath = string.Empty;

    public string Title
    {
        get => _title;
        set => _title = value;
    }

    public string Id
    {
        get => _id;
        set => _id = value;
    }

    public bool CanClose => true;
    public bool CanFloat => true;
    public bool CanPin => true;

    public string FilePath => _filePath;

    public event EventHandler<ViewBreakpointToggledEventArgs>? BreakpointToggled;
    public event EventHandler<ViewZoomRequestedEventArgs>? ZoomRequested;
    public event EventHandler<ViewTextContentChangedEventArgs>? TextContentChanged;
    public event EventHandler<ViewNavigationRequestedEventArgs>? GoToDefinitionRequested;
    public event EventHandler<ViewNavigationRequestedEventArgs>? GoToImplementationRequested;
    public event EventHandler<ViewNavigationRequestedEventArgs>? FindReferencesRequested;
    public event EventHandler<Location>? NavigationLocationSelected;
    public new event EventHandler? Loaded;
    public new event EventHandler? Unloaded;

    public EditorView()
    {
        InitializeComponent();
        base.Loaded += OnLoaded;
        base.Unloaded += OnUnloaded;
    }

    public void InjectServices(IServiceProvider services)
    {
        _services = services;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorModel model) return;

        _filePath = model.FilePath;

        var factory = _services?.GetService<ICodeEditorFactory>()
                      ?? new CodeEditorFactory();
        _editor = factory.Create(model.DocumentKind);

        _editor.Bind(TextEditorBase.DocumentProperty, new Binding("Document"));
        _editor.Bind(TextEditorBase.FilePathProperty, new Binding("FilePath"));
        _editor.Bind(TextEditorBase.CaretLineProperty, new Binding("CaretLine") { Mode = BindingMode.TwoWay });
        _editor.Bind(TextEditorBase.CaretColumnProperty, new Binding("CaretColumn") { Mode = BindingMode.TwoWay });
        _editor.Bind(TextEditorBase.ScrollLineProperty, new Binding("ScrollLine") { Mode = BindingMode.TwoWay });
        _editor.Bind(TextEditorBase.ScrollColumnProperty, new Binding("ScrollColumn") { Mode = BindingMode.TwoWay });
        _editor.Bind(TextEditorBase.NavigateToProperty, new Binding("NavigateTo"));
        _editor.Bind(TextEditorBase.IsModifiedProperty, new Binding("IsDirty") { Mode = BindingMode.TwoWay });
        _editor.Bind(TextEditorBase.FontSizeProperty, new Binding("FontSize"));
        _editor.DataContext = model;

        var container = this.FindControl<Grid>("EditorContainer");
        container?.Children.Add(_editor);

        _editor.BreakpointToggled += OnEditorBreakpointToggled;
        _editor.ZoomRequested += OnEditorZoomRequested;
        _editor.TextContentChanged += OnEditorTextContentChanged;

        if (_editor is CSharpCodeEditor csharpEditor)
        {
            csharpEditor.GoToDefinitionRequested += OnEditorGoToDefinitionRequested;
            csharpEditor.GoToImplementationRequested += OnEditorGoToImplementationRequested;
            csharpEditor.FindReferencesRequested += OnEditorFindReferencesRequested;
            csharpEditor.NavigationLocationSelected += OnEditorNavigationLocationSelected;

            var roslynService = _services?.GetService<IRoslynBackgroundWorkService>();
            if (roslynService is not null)
            {
                csharpEditor.RoslynBackgroundWorkService = roslynService;
            }
        }

        Loaded?.Invoke(this, EventArgs.Empty);
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        if (_editor is { } editor)
        {
            editor.BreakpointToggled -= OnEditorBreakpointToggled;
            editor.ZoomRequested -= OnEditorZoomRequested;
            editor.TextContentChanged -= OnEditorTextContentChanged;

            if (editor is CSharpCodeEditor csharpEditor)
            {
                csharpEditor.GoToDefinitionRequested -= OnEditorGoToDefinitionRequested;
                csharpEditor.GoToImplementationRequested -= OnEditorGoToImplementationRequested;
                csharpEditor.FindReferencesRequested -= OnEditorFindReferencesRequested;
                csharpEditor.NavigationLocationSelected -= OnEditorNavigationLocationSelected;
                csharpEditor.RoslynBackgroundWorkService = null;
            }
        }

        Unloaded?.Invoke(this, EventArgs.Empty);
    }

    private void OnEditorBreakpointToggled(object? sender, Editor.BreakpointToggledEventArgs e)
    {
        BreakpointToggled?.Invoke(this, new ViewBreakpointToggledEventArgs(e.FilePath, e.Line));
    }

    private void OnEditorZoomRequested(object? sender, Editor.ZoomRequestedEventArgs e)
    {
        ZoomRequested?.Invoke(this, new ViewZoomRequestedEventArgs(e.Delta));
    }

    private void OnEditorTextContentChanged(object? sender, Editor.TextContentChangedEventArgs e)
    {
        TextContentChanged?.Invoke(this, new ViewTextContentChangedEventArgs(e.Text, e.Offset, e.RemovalLength, e.InsertedText));
    }

    private void OnEditorGoToDefinitionRequested(object? sender, Editor.NavigationRequestedEventArgs e)
    {
        GoToDefinitionRequested?.Invoke(this, new ViewNavigationRequestedEventArgs(e.FilePath, e.Line, e.Column));
    }

    private void OnEditorGoToImplementationRequested(object? sender, Editor.NavigationRequestedEventArgs e)
    {
        GoToImplementationRequested?.Invoke(this, new ViewNavigationRequestedEventArgs(e.FilePath, e.Line, e.Column));
    }

    private void OnEditorFindReferencesRequested(object? sender, Editor.NavigationRequestedEventArgs e)
    {
        FindReferencesRequested?.Invoke(this, new ViewNavigationRequestedEventArgs(e.FilePath, e.Line, e.Column));
    }

    private void OnEditorNavigationLocationSelected(object? sender, Location location)
    {
        NavigationLocationSelected?.Invoke(this, location);
    }

    public void SetBreakpoint(int line, bool enabled)
    {
        _editor?.SetBreakpoint(line, enabled);
    }

    public void ClearBreakpoints()
    {
        // Clear all breakpoints - the presenter tracks which lines have breakpoints
        // and will call SetBreakpoint(line, false) for each
    }

    public void SetCurrentExecutionLine(int? line)
    {
        _editor?.SetCurrentExecutionLine(line);
    }

    public void SetDiagnostics(IReadOnlyList<DiagnosticInfo> diagnostics)
    {
        if (_editor is CSharpCodeEditor csharpEditor)
        {
            csharpEditor.SetDiagnostics(diagnostics);
        }
    }

    public void ShowNavigationPopup(IReadOnlyList<Location> locations)
    {
        if (_editor is CSharpCodeEditor csharpEditor)
        {
            csharpEditor.ShowNavigationPopup(locations);
        }
    }

    public void NavigateTo(int line, int column)
    {
        _editor?.GoToLine(line, column);
    }

    void IEditorView.Focus()
    {
        _editor?.Focus();
    }
}
