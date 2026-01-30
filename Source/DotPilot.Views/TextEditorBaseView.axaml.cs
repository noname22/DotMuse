using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.TextMate;
using DotPilot.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Views.Editor;
using TextMateSharp.Grammars;

namespace DotPilot.Views;

public partial class TextEditorBaseView : UserControl
{
    private TextEditor? _editor;
    private TextMate.Installation? _textMateInstallation;
    private CurrentLineHighlighter? _currentLineHighlighter;
    private BracketMatchingRenderer? _bracketHighlighter;
    private readonly RegistryOptions _registryOptions;
    private bool _suppressCaretPropertyChange;
    private bool _suppressScrollPropertyChange;
    private AvaloniaEdit.TextViewPosition? _contextMenuPosition;

    public static readonly StyledProperty<TextDocument?> DocumentProperty =
        AvaloniaProperty.Register<TextEditorBaseView, TextDocument?>(nameof(Document));

    public static readonly StyledProperty<string> FilePathProperty =
        AvaloniaProperty.Register<TextEditorBaseView, string>(nameof(FilePath), defaultValue: string.Empty);

    public static readonly StyledProperty<int> CaretLineProperty =
        AvaloniaProperty.Register<TextEditorBaseView, int>(nameof(CaretLine), defaultValue: 1);

    public static readonly StyledProperty<int> CaretColumnProperty =
        AvaloniaProperty.Register<TextEditorBaseView, int>(nameof(CaretColumn), defaultValue: 1);

    public static readonly StyledProperty<bool> IsModifiedProperty =
        AvaloniaProperty.Register<TextEditorBaseView, bool>(nameof(IsModified), defaultValue: false);

    public static readonly StyledProperty<int> ScrollLineProperty =
        AvaloniaProperty.Register<TextEditorBaseView, int>(nameof(ScrollLine));

    public static readonly StyledProperty<int> ScrollColumnProperty =
        AvaloniaProperty.Register<TextEditorBaseView, int>(nameof(ScrollColumn));

    public static readonly StyledProperty<TextLocation> NavigateToProperty =
        AvaloniaProperty.Register<TextEditorBaseView, TextLocation>(nameof(NavigateTo));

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

    public int ScrollLine
    {
        get => GetValue(ScrollLineProperty);
        set => SetValue(ScrollLineProperty, value);
    }

    public int ScrollColumn
    {
        get => GetValue(ScrollColumnProperty);
        set => SetValue(ScrollColumnProperty, value);
    }

    public TextLocation NavigateTo
    {
        get => GetValue(NavigateToProperty);
        set => SetValue(NavigateToProperty, value);
    }

    public static Preferences? ApplicationPreferences { get; set; }
    public static IShortcutManager? ShortcutManager { get; set; }

    protected AvaloniaEdit.TextViewPosition? ContextMenuPosition => _contextMenuPosition;

    public event EventHandler<CaretPositionChangedEventArgs>? CaretPositionChanged;
    public event EventHandler<BreakpointToggledEventArgs>? BreakpointToggled;
    public event EventHandler<ZoomRequestedEventArgs>? ZoomRequested;
    public event EventHandler<TextContentChangedEventArgs>? TextContentChanged;

    protected TextEditor? InternalEditor => _editor;

    public TextEditorBaseView()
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

    protected override void OnLoaded(RoutedEventArgs e)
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
        _editor.TextArea.TextView.ScrollOffsetChanged += OnScrollOffsetChanged;
        _editor.TextArea.TextEntered += OnTextEnteredInternal;
        _editor.TextArea.LeftMargins.Insert(0, new BreakpointMargin(this));

        _currentLineHighlighter = new CurrentLineHighlighter(_editor.TextArea.TextView);
        _editor.TextArea.TextView.BackgroundRenderers.Add(_currentLineHighlighter);

        _bracketHighlighter = new BracketMatchingRenderer(_editor.TextArea.TextView, _editor);
        _editor.TextArea.TextView.BackgroundRenderers.Add(_bracketHighlighter);

        _editor.AddHandler(PointerWheelChangedEvent, OnEditorPointerWheelChanged, RoutingStrategies.Tunnel);
        _editor.AddHandler(KeyDownEvent, OnEditorKeyDown, RoutingStrategies.Tunnel);

        _editor.ContextRequested += OnContextRequested;

        _editor.Bind(TextEditor.FontSizeProperty, this.GetObservable(TemplatedControl.FontSizeProperty));

        SubscribeToShortcutEvents();

        OnEditorLoaded();

        if (Document is not null)
        {
            SetEditorDocument(Document);

            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                ApplyCaretPosition();
                ApplyVerticalScrollPosition();
                ApplyHorizontalScrollPosition();
            }, Avalonia.Threading.DispatcherPriority.Render);
        }

        UpdateSyntaxHighlighting();
    }

    protected virtual void OnEditorLoaded()
    {
    }

    private void SubscribeToShortcutEvents()
    {
        if (ShortcutManager is null) return;

        ShortcutManager.ToggleBreakpointRequested += OnToggleBreakpointRequested;
        ShortcutManager.CommentSelectionRequested += OnCommentSelectionRequested;
        ShortcutManager.UncommentSelectionRequested += OnUncommentSelectionRequested;
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        base.OnUnloaded(e);

        if (ShortcutManager is not null)
        {
            ShortcutManager.ToggleBreakpointRequested -= OnToggleBreakpointRequested;
            ShortcutManager.CommentSelectionRequested -= OnCommentSelectionRequested;
            ShortcutManager.UncommentSelectionRequested -= OnUncommentSelectionRequested;
        }

        OnEditorUnloaded();
    }

    protected virtual void OnEditorUnloaded()
    {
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
                document.Insert(docLine.Offset, "// ");
            }
        }
    }

    private void OnUncommentSelectionRequested(object? sender, EventArgs e)
    {
        if (_editor is null || !IsEditorFocused()) return;

        var document = _editor.Document;
        var selection = _editor.TextArea.Selection;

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

    protected bool IsEditorFocused() =>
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
            if (!_suppressCaretPropertyChange)
            {
                ApplyCaretPosition();
            }
        }
        else if (change.Property == ScrollLineProperty)
        {
            if (!_suppressScrollPropertyChange)
            {
                ApplyVerticalScrollPosition();
            }
        }
        else if (change.Property == ScrollColumnProperty)
        {
            if (!_suppressScrollPropertyChange)
            {
                ApplyHorizontalScrollPosition();
            }
        }
        else if (change.Property == NavigateToProperty)
        {
            ApplyNavigatePosition();
        }
    }

    private void SetEditorDocument(TextDocument document)
    {
        if (_editor is null) return;

        _editor.Document = document;
        document.Changed += OnDocumentChanged;
    }

    private void ApplyCaretPosition()
    {
        if (_editor?.Document is null) return;

        var line = CaretLine;
        var column = CaretColumn;

        if (_editor.Document.LineCount >= line)
        {
            var offset = _editor.Document.GetOffset(line, Math.Max(1, column));
            _editor.CaretOffset = offset;
        }
    }

    private void ApplyNavigatePosition()
    {
        var location = NavigateTo;
        GoToLine(location.Line, location.Column);
    }

    protected virtual void OnDocumentChanged(object? sender, DocumentChangeEventArgs e)
    {
        IsModified = true;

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

        _suppressCaretPropertyChange = true;
        try
        {
            CaretLine = location.Line;
            CaretColumn = location.Column;
        }
        finally
        {
            _suppressCaretPropertyChange = false;
        }

        CaretPositionChanged?.Invoke(this, new CaretPositionChangedEventArgs(location.Line, location.Column));
        _bracketHighlighter?.UpdateHighlight();
    }

    private void OnScrollOffsetChanged(object? sender, EventArgs e)
    {
        if (_editor is null || _suppressScrollPropertyChange) return;

        _suppressScrollPropertyChange = true;
        try
        {
            var lineHeight = _editor.TextArea.TextView.DefaultLineHeight;
            if (lineHeight > 0)
            {
                ScrollLine = (int)(_editor.VerticalOffset / lineHeight) + 1;
            }

            var charWidth = _editor.TextArea.TextView.WideSpaceWidth;
            if (charWidth > 0)
            {
                ScrollColumn = (int)(_editor.HorizontalOffset / charWidth) + 1;
            }
        }
        finally
        {
            _suppressScrollPropertyChange = false;
        }
    }

    private void ApplyVerticalScrollPosition()
    {
        if (_editor is null || _suppressScrollPropertyChange) return;

        var textView = _editor.TextArea.TextView;
        var lineHeight = textView.DefaultLineHeight;
        if (lineHeight <= 0) return;

        _suppressScrollPropertyChange = true;
        try
        {
            var verticalOffset = (ScrollLine - 1) * lineHeight;
            var scrollable = (IScrollable)textView;
            scrollable.Offset = new Vector(scrollable.Offset.X, verticalOffset);
        }
        finally
        {
            _suppressScrollPropertyChange = false;
        }
    }

    private void ApplyHorizontalScrollPosition()
    {
        if (_editor is null || _suppressScrollPropertyChange) return;
        if (ScrollColumn <= 1) return;

        var textView = _editor.TextArea.TextView;
        var charWidth = textView.WideSpaceWidth;
        if (charWidth <= 0) return;

        _suppressScrollPropertyChange = true;
        try
        {
            var horizontalOffset = (ScrollColumn - 1) * charWidth;
            var scrollable = (IScrollable)textView;
            scrollable.Offset = new Vector(horizontalOffset, scrollable.Offset.Y);
        }
        finally
        {
            _suppressScrollPropertyChange = false;
        }
    }

    private void OnTextEnteredInternal(object? sender, TextInputEventArgs e)
    {
        OnTextEntered(e);
    }

    protected virtual void OnTextEntered(TextInputEventArgs e)
    {
    }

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
        if (_editor is null) return;

        if (ShortcutManager is null) return;

        if (ShortcutManager.ProcessKeyDown(e.Key, e.KeyModifiers, ShortcutContext.Editor))
        {
            e.Handled = true;
        }
    }

    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (_editor is null) return;

        _contextMenuPosition = null;

        if (e.TryGetPosition(_editor.TextArea.TextView, out var point))
        {
            var textView = _editor.TextArea.TextView;
            var pos = textView.GetPosition(point + textView.ScrollOffset);
            _contextMenuPosition = pos;
        }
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

#pragma warning disable S3060 // Type tests in base class - requires refactoring to polymorphic dispatch
    private void GoToDefinition_Click(object? sender, RoutedEventArgs e)
    {
        if (this is CSharpCodeEditor csharpEditor)
            csharpEditor.NavigateToDefinition();
    }

    private void GoToImplementation_Click(object? sender, RoutedEventArgs e)
    {
        if (this is CSharpCodeEditor csharpEditor)
            csharpEditor.NavigateToImplementation();
    }

    private void FindReferences_Click(object? sender, RoutedEventArgs e)
    {
        if (this is CSharpCodeEditor csharpEditor)
            csharpEditor.NavigateToReferences();
    }
#pragma warning restore S3060
}
