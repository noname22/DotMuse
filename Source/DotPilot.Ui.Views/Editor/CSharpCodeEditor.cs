using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Material.Icons;
using Material.Icons.Avalonia;
using AvaloniaEdit.Document;
using Avalonia.Threading;
using DotPilot.Abstractions.Services;
using DiagnosticInfo = DotPilot.Abstractions.Models.DiagnosticInfo;
using DiagnosticSeverity = DotPilot.Abstractions.Models.DiagnosticSeverity;
using Location = DotPilot.Abstractions.Models.Location;
using DotPilot.Ui.Views.Editor.Completion;
using DotPilot.Ui.Views.Editor.Navigation;
using DotPilot.Ui.Views.Editor.SignatureHelp;
using DotPilot.Infrastructure.LanguageServices.Queue;

namespace DotPilot.Ui.Views.Editor;

public class CSharpCodeEditor : TextEditorBase
{
    private DiagnosticSquiggleRenderer? _squiggleRenderer;
    private UnusedCodeDimmer? _unusedCodeDimmer;
    private CompletionHandler? _completionHandler;
    private SignatureHelpHandler? _signatureHelpHandler;
    private SymbolHighlightRenderer? _highlightRenderer;
    private NavigationPopup? _navigationPopup;
    private Timer? _highlightDebounceTimer;
    private Guid _lastHighlightRequestId;
    private AvaloniaEdit.TextViewPosition? _navigationSourcePosition;

    public SignatureHelpProviderDelegate? SignatureHelpProvider { get; set; }
    public CompletionProviderDelegate? CompletionProvider { get; set; }

    private IRoslynBackgroundWorkService? _roslynBackgroundWorkService;

    public IRoslynBackgroundWorkService? RoslynBackgroundWorkService
    {
        get => _roslynBackgroundWorkService;
        set
        {
            if (_roslynBackgroundWorkService is not null)
            {
                _roslynBackgroundWorkService.CompletionReceived -= OnCompletionReceived;
                _roslynBackgroundWorkService.SignatureHelpReceived -= OnSignatureHelpReceived;
                _roslynBackgroundWorkService.DocumentHighlightsReceived -= OnDocumentHighlightsReceived;
            }

            _roslynBackgroundWorkService = value;

            if (_completionHandler is not null)
            {
                _completionHandler.BackgroundWorkService = value;
            }

            if (_roslynBackgroundWorkService is not null)
            {
                _roslynBackgroundWorkService.CompletionReceived += OnCompletionReceived;
                _roslynBackgroundWorkService.SignatureHelpReceived += OnSignatureHelpReceived;
                _roslynBackgroundWorkService.DocumentHighlightsReceived += OnDocumentHighlightsReceived;
            }
        }
    }

    public event EventHandler<NavigationRequestedEventArgs>? GoToDefinitionRequested;
    public event EventHandler<NavigationRequestedEventArgs>? GoToImplementationRequested;
    public event EventHandler<NavigationRequestedEventArgs>? FindReferencesRequested;
    public event EventHandler<Location>? NavigationLocationSelected;

    protected override void OnEditorLoaded()
    {
        base.OnEditorLoaded();

        if (InternalEditor is null) return;

        _squiggleRenderer = new DiagnosticSquiggleRenderer(InternalEditor.TextArea.TextView);
        InternalEditor.TextArea.TextView.BackgroundRenderers.Add(_squiggleRenderer);

        _unusedCodeDimmer = new UnusedCodeDimmer();
        InternalEditor.TextArea.TextView.LineTransformers.Add(_unusedCodeDimmer);

        InternalEditor.TextArea.TextView.PointerMoved += OnTextViewPointerMoved;

        _completionHandler = new CompletionHandler(InternalEditor) { BackgroundWorkService = _roslynBackgroundWorkService };
        _signatureHelpHandler = new SignatureHelpHandler(InternalEditor);

        _highlightRenderer = new SymbolHighlightRenderer(InternalEditor.TextArea.TextView, InternalEditor);
        InternalEditor.TextArea.TextView.BackgroundRenderers.Add(_highlightRenderer);
        InternalEditor.TextArea.Caret.PositionChanged += OnCaretPositionChangedForHighlight;

        if (ShortcutManager is not null)
        {
            ShortcutManager.GoToDefinitionRequested += OnGoToDefinitionRequested;
            ShortcutManager.GoToImplementationRequested += OnGoToImplementationRequested;
            ShortcutManager.FindReferencesRequested += OnFindReferencesRequested;
        }
    }

    protected override void OnEditorUnloaded()
    {
        base.OnEditorUnloaded();

        _highlightDebounceTimer?.Dispose();
        _highlightDebounceTimer = null;

        if (InternalEditor is not null)
        {
            InternalEditor.TextArea.Caret.PositionChanged -= OnCaretPositionChangedForHighlight;
        }

        if (ShortcutManager is not null)
        {
            ShortcutManager.GoToDefinitionRequested -= OnGoToDefinitionRequested;
            ShortcutManager.GoToImplementationRequested -= OnGoToImplementationRequested;
            ShortcutManager.FindReferencesRequested -= OnFindReferencesRequested;
        }

        if (_roslynBackgroundWorkService is not null)
        {
            _roslynBackgroundWorkService.CompletionReceived -= OnCompletionReceived;
            _roslynBackgroundWorkService.SignatureHelpReceived -= OnSignatureHelpReceived;
            _roslynBackgroundWorkService.DocumentHighlightsReceived -= OnDocumentHighlightsReceived;
        }
    }

    private void OnGoToDefinitionRequested(object? sender, EventArgs e)
    {
        if (InternalEditor is null || !IsEditorFocused()) return;
        NavigateToDefinition();
    }

    private void OnGoToImplementationRequested(object? sender, EventArgs e)
    {
        if (InternalEditor is null || !IsEditorFocused()) return;
        NavigateToImplementation();
    }

    private void OnFindReferencesRequested(object? sender, EventArgs e)
    {
        if (InternalEditor is null || !IsEditorFocused()) return;
        NavigateToReferences();
    }

    public void NavigateToDefinition() => RaiseNavigationEvent(GoToDefinitionRequested);

    public void NavigateToImplementation() => RaiseNavigationEvent(GoToImplementationRequested);

    public void NavigateToReferences() => RaiseNavigationEvent(FindReferencesRequested);

    protected override void OnDocumentChanged(object? sender, DocumentChangeEventArgs e)
    {
        base.OnDocumentChanged(sender, e);

        if (InternalEditor is not null && _squiggleRenderer is not null)
        {
            var offset = Math.Min(e.Offset, InternalEditor.Document.TextLength);
            var line = offset < InternalEditor.Document.TextLength
                ? InternalEditor.Document.GetLineByOffset(offset).LineNumber
                : InternalEditor.Document.LineCount;

            var insertedNewlines = e.InsertedText.Text.Count(c => c == '\n');
            var removedNewlines = e.RemovedText.Text.Count(c => c == '\n');
            var delta = insertedNewlines - removedNewlines;

            _squiggleRenderer.OnLinesChanged(line, delta);
        }

        _completionHandler?.OnDocumentChanged(e.RemovalLength, e.InsertionLength);
        _highlightRenderer?.ClearHighlights();
    }

    protected override void OnTextEntered(TextInputEventArgs e)
    {
        if (InternalEditor is null) return;

        var text = e.Text;
        if (string.IsNullOrEmpty(text)) return;

        var ch = text[0];

        if (RoslynBackgroundWorkService is not null && _completionHandler is not null && _signatureHelpHandler is not null)
        {
            if (ch == '.')
            {
                _completionHandler.Close();
                _completionHandler.ScheduleViaQueue(FilePath, CompletionTriggerKind.TriggerCharacter, '.', debounceMs: 0);
            }
            else if ((char.IsLetter(ch) || ch == '_') && !_completionHandler.IsWindowVisible)
            {
                _completionHandler.ScheduleViaQueue(FilePath, CompletionTriggerKind.Invoked, null, debounceMs: 250);
            }

            switch (ch)
            {
                case '(':
                case ',':
                    _signatureHelpHandler.RequestViaQueue(RoslynBackgroundWorkService, FilePath);
                    break;
                case ')':
                    _signatureHelpHandler.Close();
                    break;
            }
        }
        else
        {
            if (CompletionProvider is not null && _completionHandler is not null)
            {
                var filePath = FilePath;
                var location = InternalEditor.Document.GetLocation(InternalEditor.CaretOffset);
                var documentText = InternalEditor.Document.Text;

                if (ch == '.')
                {
                    _completionHandler.ScheduleViaDelegate(filePath, location.Line, location.Column, documentText,
                        CompletionTriggerKind.TriggerCharacter, '.', CompletionProvider, debounceMs: 0);
                }
                else if ((char.IsLetter(ch) || ch == '_') && !_completionHandler.IsWindowVisible)
                {
                    _completionHandler.ScheduleViaDelegate(filePath, location.Line, location.Column, documentText,
                        CompletionTriggerKind.Invoked, null, CompletionProvider, debounceMs: 250);
                }
            }

            if (SignatureHelpProvider is not null && _signatureHelpHandler is not null)
            {
                switch (ch)
                {
                    case '(':
                    case ',':
                        var filePath = FilePath;
                        var location = InternalEditor.Document.GetLocation(InternalEditor.CaretOffset);
                        var documentText = InternalEditor.Document.Text;
                        _signatureHelpHandler.RequestViaDelegate(filePath, location.Line, location.Column, documentText, SignatureHelpProvider);
                        break;
                    case ')':
                        _signatureHelpHandler.Close();
                        break;
                }
            }
        }
    }

    private void OnCompletionReceived(object? sender, CompletionResult result) =>
        _completionHandler?.OnCompletionReceived(result);

    private void OnSignatureHelpReceived(object? sender, SignatureHelpResult result) =>
        _signatureHelpHandler?.OnResultReceived(result);

    private void OnCaretPositionChangedForHighlight(object? sender, EventArgs e)
    {
        _highlightDebounceTimer?.Dispose();
        _highlightDebounceTimer = new Timer(_ => RequestHighlights(), null, 150, Timeout.Infinite);
    }

    private void RequestHighlights()
    {
        if (InternalEditor is null || RoslynBackgroundWorkService is null) return;

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (InternalEditor is null) return;

            if (!IsOnIdentifier())
            {
                _highlightRenderer?.ClearHighlights();
                return;
            }

            var location = InternalEditor.Document.GetLocation(InternalEditor.CaretOffset);
            var request = new DocumentHighlightRequest(FilePath, location.Line, location.Column);
            _lastHighlightRequestId = request.Id;
            RoslynBackgroundWorkService?.Request(request);
        });
    }

    private void OnDocumentHighlightsReceived(object? sender, DocumentHighlightResult result)
    {
        if (result.RequestId != _lastHighlightRequestId) return;
        if (InternalEditor is null) return;

        if (result.Success && result.Highlights is { Count: > 0 })
        {
            _highlightRenderer?.SetHighlights(result.Highlights, InternalEditor.Document);
        }
        else
        {
            _highlightRenderer?.ClearHighlights();
        }
    }

    private bool IsOnIdentifier()
    {
        try
        {
            if (InternalEditor is null) return false;

            var offset = InternalEditor.CaretOffset;
            if (offset >= InternalEditor.Document.TextLength) return false;

            var ch = InternalEditor.Document.GetCharAt(offset);
            if (char.IsLetterOrDigit(ch) || ch == '_') return true;

            // Also check character before caret (for when caret is at end of identifier)
            if (offset > 0)
            {
                ch = InternalEditor.Document.GetCharAt(offset - 1);
                return char.IsLetterOrDigit(ch) || ch == '_';
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    public void SetDiagnostics(IReadOnlyList<DiagnosticInfo> diagnostics)
    {
        _squiggleRenderer?.SetDiagnostics(diagnostics);
        _unusedCodeDimmer?.SetDiagnostics(diagnostics);
        InternalEditor?.TextArea.TextView.Redraw();
    }

    public void ShowNavigationPopup(IReadOnlyList<Location> locations)
    {
        if (InternalEditor is null) return;

        if (_navigationPopup is null)
        {
            _navigationPopup = new NavigationPopup(InternalEditor);
            _navigationPopup.LocationSelected += OnNavigationPopupLocationSelected;
        }

        var position = _navigationSourcePosition ?? InternalEditor.TextArea.Caret.Position;
        Dispatcher.UIThread.Post(() => _navigationPopup.Show(locations, position));
    }

    private void OnNavigationPopupLocationSelected(object? sender, Location location)
    {
        NavigationLocationSelected?.Invoke(this, location);
    }

    private void RaiseNavigationEvent(EventHandler<NavigationRequestedEventArgs>? handler)
    {
        if (InternalEditor is null || handler is null) return;

        AvaloniaEdit.TextViewPosition position;
        if (ContextMenuPosition is { } contextPos)
        {
            position = contextPos;
        }
        else
        {
            var location = InternalEditor.Document.GetLocation(InternalEditor.CaretOffset);
            position = new AvaloniaEdit.TextViewPosition(location.Line, location.Column);
        }

        _navigationSourcePosition = position;
        handler.Invoke(this, new NavigationRequestedEventArgs(FilePath, position.Line, position.Column));
    }

    private void OnTextViewPointerMoved(object? sender, PointerEventArgs e)
    {
        if (InternalEditor is null || _squiggleRenderer is null) return;

        var textView = InternalEditor.TextArea.TextView;
        var pos = textView.GetPosition(e.GetPosition(textView) + textView.ScrollOffset);
        if (pos is null)
        {
            ToolTip.SetTip(textView, null);
            return;
        }

        var diagnostic = _squiggleRenderer.GetDiagnosticAtPosition(pos.Value.Line, pos.Value.Column);
        if (diagnostic is null)
        {
            ToolTip.SetTip(textView, null);
            return;
        }

        var (icon, color) = diagnostic.Severity switch
        {
            DiagnosticSeverity.Error => (MaterialIconKind.AlertCircle, Color.Parse("#F14C4C")),
            DiagnosticSeverity.Warning => (MaterialIconKind.Alert, Color.Parse("#CCA700")),
            _ => (MaterialIconKind.Information, Color.Parse("#3794FF"))
        };

        ToolTip.SetTip(textView, new ToolTip
        {
            MaxWidth = double.MaxValue,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    new MaterialIcon { Kind = icon, Width = 16, Height = 16, Foreground = new SolidColorBrush(color) },
                    new TextBlock { Text = diagnostic.Id, Foreground = new SolidColorBrush(Color.Parse("#3794FF")) },
                    new TextBlock { Text = diagnostic.Message }
                }
            }
        });
    }
}
