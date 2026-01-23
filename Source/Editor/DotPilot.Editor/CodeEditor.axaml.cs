using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Material.Icons;
using Material.Icons.Avalonia;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using DotPilot.Editor.Completion;
using DotPilot.Editor.SignatureHelp;
using AvaloniaEdit.TextMate;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.LanguageServices.Queue;
using TextMateSharp.Grammars;

namespace DotPilot.Editor;

public partial class CodeEditor : UserControl
{
    private TextEditor? _editor;
    private TextMate.Installation? _textMateInstallation;
    private CurrentLineHighlighter? _currentLineHighlighter;
    private DiagnosticSquiggleRenderer? _squiggleRenderer;
    private UnusedCodeDimmer? _unusedCodeDimmer;
    private CompletionHandler? _completionHandler;
    private SignatureHelpHandler? _signatureHelpHandler;
    private readonly RegistryOptions _registryOptions;

    public static readonly StyledProperty<TextDocument?> DocumentProperty =
        AvaloniaProperty.Register<CodeEditor, TextDocument?>(nameof(Document));

    public static readonly StyledProperty<string> FilePathProperty =
        AvaloniaProperty.Register<CodeEditor, string>(nameof(FilePath), defaultValue: string.Empty);

    public static readonly StyledProperty<int> CaretLineProperty =
        AvaloniaProperty.Register<CodeEditor, int>(nameof(CaretLine), defaultValue: 1);

    public static readonly StyledProperty<int> CaretColumnProperty =
        AvaloniaProperty.Register<CodeEditor, int>(nameof(CaretColumn), defaultValue: 1);

    public static readonly StyledProperty<bool> IsModifiedProperty =
        AvaloniaProperty.Register<CodeEditor, bool>(nameof(IsModified), defaultValue: false);

    public TextDocument? Document
    {
        get => GetValue(DocumentProperty);
        set => SetValue(DocumentProperty, value);
    }

    public string FilePath
    {
        get => GetValue(FilePathProperty);
        set => SetValue(FilePathProperty, value);
    }

    public int CaretLine
    {
        get => GetValue(CaretLineProperty);
        set => SetValue(CaretLineProperty, value);
    }

    public int CaretColumn
    {
        get => GetValue(CaretColumnProperty);
        set => SetValue(CaretColumnProperty, value);
    }

    public bool IsModified
    {
        get => GetValue(IsModifiedProperty);
        set => SetValue(IsModifiedProperty, value);
    }

    public SignatureHelpProviderDelegate? SignatureHelpProvider { get; set; }
    public CompletionProviderDelegate? CompletionProvider { get; set; }

    public static Preferences? ApplicationPreferences { get; set; }
    public static IShortcutManager? ShortcutManager { get; set; }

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

    public event EventHandler<CaretPositionChangedEventArgs>? CaretPositionChanged;
    public event EventHandler<BreakpointToggledEventArgs>? BreakpointToggled;
    public event EventHandler<ZoomRequestedEventArgs>? ZoomRequested;
    public event EventHandler<TextContentChangedEventArgs>? TextContentChanged;
    public event EventHandler<NavigationRequestedEventArgs>? GoToDefinitionRequested;
    public event EventHandler<NavigationRequestedEventArgs>? GoToImplementationRequested;

    public CodeEditor()
    {
        var themeName = ParseThemeName(ApplicationPreferences?.CodeEditor.CodeEditorTheme);
        _registryOptions = new RegistryOptions(themeName);
        InitializeComponent();
    }

    private static ThemeName ParseThemeName(string? themeName)
    {
        if (string.IsNullOrEmpty(themeName))
            return ThemeName.DarkPlus;

        var field = typeof(ThemeName).GetField(themeName, BindingFlags.Public | BindingFlags.Static | BindingFlags.IgnoreCase);
        if (field is not null && field.GetValue(null) is ThemeName parsed)
            return parsed;

        return ThemeName.DarkPlus;
    }

    protected override void OnLoaded(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLoaded(e);

        _editor = this.FindControl<TextEditor>("Editor");
        if (_editor is null) return;

        var editorPreferences = ApplicationPreferences?.CodeEditor;
        _editor.Options.ConvertTabsToSpaces = editorPreferences?.ConvertTabsToSpaces ?? true;
        _editor.Options.ShowColumnRulers = editorPreferences?.ShowColumnRuler ?? true;
        _editor.Options.ColumnRulerPositions = [editorPreferences?.ColumnRulerPosition ?? 150];
        _editor.Options.HighlightCurrentLine = editorPreferences?.HighlightCurrentLine ?? true;

        _textMateInstallation = _editor.InstallTextMate(_registryOptions);

        _editor.TextArea.Caret.PositionChanged += OnCaretPositionChanged;
        _editor.TextArea.TextEntered += OnTextEntered;
        _editor.TextArea.LeftMargins.Insert(0, new BreakpointMargin(this));

        _currentLineHighlighter = new CurrentLineHighlighter(_editor.TextArea.TextView);
        _editor.TextArea.TextView.BackgroundRenderers.Add(_currentLineHighlighter);

        _squiggleRenderer = new DiagnosticSquiggleRenderer(_editor.TextArea.TextView);
        _editor.TextArea.TextView.BackgroundRenderers.Add(_squiggleRenderer);

        _unusedCodeDimmer = new UnusedCodeDimmer();
        _editor.TextArea.TextView.LineTransformers.Add(_unusedCodeDimmer);

        _editor.TextArea.TextView.PointerMoved += OnTextViewPointerMoved;
        _editor.AddHandler(PointerWheelChangedEvent, OnEditorPointerWheelChanged, RoutingStrategies.Tunnel);
        _editor.AddHandler(KeyDownEvent, OnEditorKeyDown, RoutingStrategies.Tunnel);

        _editor.Bind(TextEditor.FontSizeProperty, this.GetObservable(TemplatedControl.FontSizeProperty));

        _completionHandler = new CompletionHandler(_editor) { QueueService = _roslynQueueService };
        _signatureHelpHandler = new SignatureHelpHandler(_editor);

        SubscribeToShortcutEvents();

        // Apply the bound document if it was set before the editor was loaded
        if (Document is not null)
        {
            SetEditorDocument(Document);

            // Apply caret position if it was set before the editor was loaded
            // Defer to allow layout and rendering to complete first
            if (CaretLine > 1 || CaretColumn > 1)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    ApplyCaretPosition(centerLine: false);
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => CenterOnLine(CaretLine),
                        Avalonia.Threading.DispatcherPriority.Background);
                }, Avalonia.Threading.DispatcherPriority.Render);
            }
        }

        UpdateSyntaxHighlighting();
    }

    private void SubscribeToShortcutEvents()
    {
        if (ShortcutManager is null) return;

        ShortcutManager.GoToDefinitionRequested += OnGoToDefinitionRequested;
        ShortcutManager.GoToImplementationRequested += OnGoToImplementationRequested;
        ShortcutManager.ToggleBreakpointRequested += OnToggleBreakpointRequested;
        ShortcutManager.CommentSelectionRequested += OnCommentSelectionRequested;
        ShortcutManager.UncommentSelectionRequested += OnUncommentSelectionRequested;
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        base.OnUnloaded(e);

        if (ShortcutManager is not null)
        {
            ShortcutManager.GoToDefinitionRequested -= OnGoToDefinitionRequested;
            ShortcutManager.GoToImplementationRequested -= OnGoToImplementationRequested;
            ShortcutManager.ToggleBreakpointRequested -= OnToggleBreakpointRequested;
            ShortcutManager.CommentSelectionRequested -= OnCommentSelectionRequested;
            ShortcutManager.UncommentSelectionRequested -= OnUncommentSelectionRequested;
        }
    }

    private void OnGoToDefinitionRequested(object? sender, EventArgs e)
    {
        if (_editor is null || !IsEditorFocused()) return;
        RaiseNavigationEvent(GoToDefinitionRequested);
    }

    private void OnGoToImplementationRequested(object? sender, EventArgs e)
    {
        if (_editor is null || !IsEditorFocused()) return;
        RaiseNavigationEvent(GoToImplementationRequested);
    }

    private void OnToggleBreakpointRequested(object? sender, EventArgs e)
    {
        if (_editor is null || !IsEditorFocused()) return;

        var line = _editor.Document.GetLineByOffset(_editor.CaretOffset).LineNumber;
        if (_editor.TextArea.LeftMargins.OfType<BreakpointMargin>().FirstOrDefault() is { } margin)
        {
            margin.ToggleBreakpoint(line);
        }
        ToggleBreakpoint(line);
    }

    private void OnCommentSelectionRequested(object? sender, EventArgs e)
    {
        if (_editor is null || !IsEditorFocused()) return;

        var document = _editor.Document;
        var selection = _editor.TextArea.Selection;

        // Determine line range
        int startLine, endLine;
        if (selection.IsEmpty)
        {
            startLine = endLine = document.GetLineByOffset(_editor.CaretOffset).LineNumber;
        }
        else
        {
            startLine = Math.Min(selection.StartPosition.Line, selection.EndPosition.Line);
            endLine = Math.Max(selection.StartPosition.Line, selection.EndPosition.Line);

            // Exclude last line if selection ends at column 1
            if (selection.EndPosition.Column == 1 && endLine > startLine)
                endLine--;
        }

        // Single undo operation
        using (document.RunUpdate())
        {
            // Process bottom-to-top to preserve offsets
            for (int line = endLine; line >= startLine; line--)
            {
                var docLine = document.GetLineByNumber(line);
                document.Insert(docLine.Offset, "// ");
            }
        }
    }

    private void OnUncommentSelectionRequested(object? sender, EventArgs e)
    {
        if (_editor is null || !IsEditorFocused()) return;

        var document = _editor.Document;
        var selection = _editor.TextArea.Selection;

        // Determine line range
        int startLine, endLine;
        if (selection.IsEmpty)
        {
            startLine = endLine = document.GetLineByOffset(_editor.CaretOffset).LineNumber;
        }
        else
        {
            startLine = Math.Min(selection.StartPosition.Line, selection.EndPosition.Line);
            endLine = Math.Max(selection.StartPosition.Line, selection.EndPosition.Line);

            if (selection.EndPosition.Column == 1 && endLine > startLine)
                endLine--;
        }

        using (document.RunUpdate())
        {
            for (int line = endLine; line >= startLine; line--)
            {
                var docLine = document.GetLineByNumber(line);
                var lineText = document.GetText(docLine.Offset, docLine.Length);

                if (lineText.StartsWith("// "))
                    document.Remove(docLine.Offset, 3);
                else if (lineText.StartsWith("//"))
                    document.Remove(docLine.Offset, 2);
            }
        }
    }

    private bool IsEditorFocused() =>
        _editor?.TextArea.IsFocused == true || _editor?.IsFocused == true;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == DocumentProperty)
        {
            var newDocument = change.GetNewValue<TextDocument?>();
            if (newDocument is not null && _editor is not null)
            {
                SetEditorDocument(newDocument);
            }
        }
        else if (change.Property == FilePathProperty)
        {
            UpdateSyntaxHighlighting();
        }
        else if (change.Property == CaretLineProperty || change.Property == CaretColumnProperty)
        {
            ApplyCaretPosition();
        }
    }

    private void SetEditorDocument(TextDocument document)
    {
        if (_editor is null) return;

        _editor.Document = document;
        document.Changed += OnDocumentChanged;
    }

    private void ApplyCaretPosition(bool centerLine = false)
    {
        if (_editor?.Document is null) return;

        var line = CaretLine;
        var column = CaretColumn;

        if (_editor.Document.LineCount >= line)
        {
            var offset = _editor.Document.GetOffset(line, Math.Max(1, column));
            _editor.CaretOffset = offset;
            _editor.ScrollToLine(line);

            if (centerLine)
            {
                CenterOnLine(line);
            }
        }
    }

    private void CenterOnLine(int line)
    {
        if (_editor is null) return;

        var textView = _editor.TextArea.TextView;
        var lineHeight = textView.DefaultLineHeight;
        var viewportHeight = textView.Bounds.Height;

        if (lineHeight <= 0 || viewportHeight <= 0) return;

        var lineTop = (line - 1) * lineHeight;
        var centeredOffset = lineTop - (viewportHeight / 2) + (lineHeight / 2);
        _editor.ScrollToVerticalOffset(Math.Max(0, centeredOffset));
    }

    private void OnDocumentChanged(object? sender, DocumentChangeEventArgs e)
    {
        IsModified = true;

        if (_editor is not null && _squiggleRenderer is not null)
        {
            var offset = Math.Min(e.Offset, _editor.Document.TextLength);
            var line = offset < _editor.Document.TextLength
                ? _editor.Document.GetLineByOffset(offset).LineNumber
                : _editor.Document.LineCount;

            var insertedNewlines = e.InsertedText.Text.Count(c => c == '\n');
            var removedNewlines = e.RemovedText.Text.Count(c => c == '\n');
            var delta = insertedNewlines - removedNewlines;

            _squiggleRenderer.OnLinesChanged(line, delta);
        }

        _completionHandler?.OnDocumentChanged(e.RemovalLength, e.InsertionLength);

        TextContentChanged?.Invoke(this, new TextContentChangedEventArgs(
            _editor?.Document.Text ?? string.Empty,
            e.Offset,
            e.RemovalLength,
            e.InsertedText.Text));
    }

    private void UpdateSyntaxHighlighting()
    {
        if (_textMateInstallation is null || string.IsNullOrEmpty(FilePath)) return;

        var extension = NormalizeExtension(Path.GetExtension(FilePath));
        var language = _registryOptions.GetLanguageByExtension(extension);

        if (language is not null)
        {
            _textMateInstallation.SetGrammar(_registryOptions.GetScopeByLanguageId(language.Id));
        }
    }

    private static string NormalizeExtension(string extension) =>
        extension.ToLowerInvariant() switch
        {
            ".slnx" => ".xml",
            _ => extension
        };

    private void OnCaretPositionChanged(object? sender, EventArgs e)
    {
        if (_editor is null) return;

        var location = _editor.Document.GetLocation(_editor.CaretOffset);
        CaretLine = location.Line;
        CaretColumn = location.Column;

        CaretPositionChanged?.Invoke(this, new CaretPositionChangedEventArgs(location.Line, location.Column));
    }

    private void OnTextEntered(object? sender, TextInputEventArgs e)
    {
        if (_editor is null) return;

        var text = e.Text;
        if (string.IsNullOrEmpty(text)) return;

        var ch = text[0];

        // Use queue-based completion if available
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
            // Fallback to delegate-based completion
            if (CompletionProvider is not null && _completionHandler is not null)
            {
                var filePath = FilePath;
                var location = _editor.Document.GetLocation(_editor.CaretOffset);
                var documentText = _editor.Document.Text;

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
                        var location = _editor.Document.GetLocation(_editor.CaretOffset);
                        var documentText = _editor.Document.Text;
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

    public void GoToLine(int line, int column = 1)
    {
        if (_editor is null) return;

        if (line > 0 && line <= _editor.Document.LineCount)
        {
            var lineInfo = _editor.Document.GetLineByNumber(line);
            var col = Math.Min(Math.Max(1, column), lineInfo.Length + 1);
            var offset = _editor.Document.GetOffset(line, col);

            _editor.CaretOffset = offset;
            _editor.ScrollToLine(line);
            _editor.Focus();
        }
    }

    public void SelectRange(int startLine, int startColumn, int endLine, int endColumn)
    {
        if (_editor is null) return;

        var startOffset = _editor.Document.GetOffset(startLine, startColumn);
        var endOffset = _editor.Document.GetOffset(endLine, endColumn);

        _editor.Select(startOffset, endOffset - startOffset);
        _editor.ScrollToLine(startLine);
    }

    internal void ToggleBreakpoint(int line) =>
        BreakpointToggled?.Invoke(this, new BreakpointToggledEventArgs(FilePath, line));

    public void Focus() => _editor?.Focus();

    public void SetBreakpoint(int line, bool enabled)
    {
        if (_editor?.TextArea.LeftMargins.OfType<BreakpointMargin>().FirstOrDefault() is { } margin)
        {
            margin.SetBreakpoint(line, enabled);
        }
    }

    public void SetCurrentExecutionLine(int? line) =>
        _currentLineHighlighter?.SetCurrentLine(line);

    public void SetDiagnostics(IReadOnlyList<DiagnosticInfo> diagnostics)
    {
        _squiggleRenderer?.SetDiagnostics(diagnostics);
        _unusedCodeDimmer?.SetDiagnostics(diagnostics);
        _editor?.TextArea.TextView.Redraw();
    }

    private void OnEditorPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            var delta = e.Delta.Y > 0 ? 5 : -5;
            ZoomRequested?.Invoke(this, new ZoomRequestedEventArgs(delta));
            e.Handled = true;
        }
    }

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (_editor is null || ShortcutManager is null) return;

        if (ShortcutManager.ProcessKeyDown(e.Key, e.KeyModifiers, ShortcutContext.Editor))
        {
            e.Handled = true;
        }
    }

    private void RaiseNavigationEvent(EventHandler<NavigationRequestedEventArgs>? handler)
    {
        if (_editor is null || handler is null) return;

        var location = _editor.Document.GetLocation(_editor.CaretOffset);
        handler.Invoke(this, new NavigationRequestedEventArgs(FilePath, location.Line, location.Column));
    }

    private void OnTextViewPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_editor is null || _squiggleRenderer is null) return;

        var textView = _editor.TextArea.TextView;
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

    private void Cut_Click(object? sender, RoutedEventArgs e)
    {
        if (_editor is null) return;
        ApplicationCommands.Cut.Execute(null, _editor.TextArea);
    }

    private void Copy_Click(object? sender, RoutedEventArgs e)
    {
        if (_editor is null) return;
        ApplicationCommands.Copy.Execute(null, _editor.TextArea);
    }

    private void Paste_Click(object? sender, RoutedEventArgs e)
    {
        if (_editor is null) return;
        ApplicationCommands.Paste.Execute(null, _editor.TextArea);
    }
}
