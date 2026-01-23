using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Material.Icons;
using Material.Icons.Avalonia;
using AvaloniaEdit.Document;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Editor.Completion;
using DotPilot.Editor.SignatureHelp;
using DotPilot.LanguageServices.Queue;

namespace DotPilot.Editor;

public class CSharpCodeEditor : TextEditorBase
{
    private DiagnosticSquiggleRenderer? _squiggleRenderer;
    private UnusedCodeDimmer? _unusedCodeDimmer;
    private CompletionHandler? _completionHandler;
    private SignatureHelpHandler? _signatureHelpHandler;

    public SignatureHelpProviderDelegate? SignatureHelpProvider { get; set; }
    public CompletionProviderDelegate? CompletionProvider { get; set; }

    private IRoslynQueueService? _roslynQueueService;

    public IRoslynQueueService? RoslynQueueService
    {
        get => _roslynQueueService;
        set
        {
            if (_roslynQueueService is not null)
            {
                _roslynQueueService.CompletionReceived -= OnCompletionReceived;
                _roslynQueueService.SignatureHelpReceived -= OnSignatureHelpReceived;
            }

            _roslynQueueService = value;

            if (_completionHandler is not null)
            {
                _completionHandler.QueueService = value;
            }

            if (_roslynQueueService is not null)
            {
                _roslynQueueService.CompletionReceived += OnCompletionReceived;
                _roslynQueueService.SignatureHelpReceived += OnSignatureHelpReceived;
            }
        }
    }

    public event EventHandler<NavigationRequestedEventArgs>? GoToDefinitionRequested;
    public event EventHandler<NavigationRequestedEventArgs>? GoToImplementationRequested;

    protected override void OnEditorLoaded()
    {
        base.OnEditorLoaded();

        if (InternalEditor is null) return;

        _squiggleRenderer = new DiagnosticSquiggleRenderer(InternalEditor.TextArea.TextView);
        InternalEditor.TextArea.TextView.BackgroundRenderers.Add(_squiggleRenderer);

        _unusedCodeDimmer = new UnusedCodeDimmer();
        InternalEditor.TextArea.TextView.LineTransformers.Add(_unusedCodeDimmer);

        InternalEditor.TextArea.TextView.PointerMoved += OnTextViewPointerMoved;

        _completionHandler = new CompletionHandler(InternalEditor) { QueueService = _roslynQueueService };
        _signatureHelpHandler = new SignatureHelpHandler(InternalEditor);

        if (ShortcutManager is not null)
        {
            ShortcutManager.GoToDefinitionRequested += OnGoToDefinitionRequested;
            ShortcutManager.GoToImplementationRequested += OnGoToImplementationRequested;
        }
    }

    protected override void OnEditorUnloaded()
    {
        base.OnEditorUnloaded();

        if (ShortcutManager is not null)
        {
            ShortcutManager.GoToDefinitionRequested -= OnGoToDefinitionRequested;
            ShortcutManager.GoToImplementationRequested -= OnGoToImplementationRequested;
        }

        if (_roslynQueueService is not null)
        {
            _roslynQueueService.CompletionReceived -= OnCompletionReceived;
            _roslynQueueService.SignatureHelpReceived -= OnSignatureHelpReceived;
        }
    }

    private void OnGoToDefinitionRequested(object? sender, EventArgs e)
    {
        if (InternalEditor is null || !IsEditorFocused()) return;
        RaiseNavigationEvent(GoToDefinitionRequested);
    }

    private void OnGoToImplementationRequested(object? sender, EventArgs e)
    {
        if (InternalEditor is null || !IsEditorFocused()) return;
        RaiseNavigationEvent(GoToImplementationRequested);
    }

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
    }

    protected override void OnTextEntered(TextInputEventArgs e)
    {
        if (InternalEditor is null) return;

        var text = e.Text;
        if (string.IsNullOrEmpty(text)) return;

        var ch = text[0];

        if (RoslynQueueService is not null && _completionHandler is not null && _signatureHelpHandler is not null)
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
                    _signatureHelpHandler.RequestViaQueue(RoslynQueueService, FilePath);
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

    public void SetDiagnostics(IReadOnlyList<DiagnosticInfo> diagnostics)
    {
        _squiggleRenderer?.SetDiagnostics(diagnostics);
        _unusedCodeDimmer?.SetDiagnostics(diagnostics);
        InternalEditor?.TextArea.TextView.Redraw();
    }

    private void RaiseNavigationEvent(EventHandler<NavigationRequestedEventArgs>? handler)
    {
        if (InternalEditor is null || handler is null) return;

        var location = InternalEditor.Document.GetLocation(InternalEditor.CaretOffset);
        handler.Invoke(this, new NavigationRequestedEventArgs(FilePath, location.Line, location.Column));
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
