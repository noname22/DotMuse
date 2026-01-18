using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.TextMate;
using TextMateSharp.Grammars;

namespace DotPilot.Editor;

public partial class CodeEditor : UserControl
{
    private TextEditor? _editor;
    private TextMate.Installation? _textMateInstallation;
    private CurrentLineHighlighter? _currentLineHighlighter;
    private readonly RegistryOptions _registryOptions;

    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<CodeEditor, string>(nameof(Text), defaultValue: string.Empty);

    public static readonly StyledProperty<string> FilePathProperty =
        AvaloniaProperty.Register<CodeEditor, string>(nameof(FilePath), defaultValue: string.Empty);

    public static readonly StyledProperty<int> CaretLineProperty =
        AvaloniaProperty.Register<CodeEditor, int>(nameof(CaretLine), defaultValue: 1);

    public static readonly StyledProperty<int> CaretColumnProperty =
        AvaloniaProperty.Register<CodeEditor, int>(nameof(CaretColumn), defaultValue: 1);

    public static readonly StyledProperty<bool> IsModifiedProperty =
        AvaloniaProperty.Register<CodeEditor, bool>(nameof(IsModified), defaultValue: false);

    public string Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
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

    public event EventHandler<TextChangedEventArgs>? TextChanged;
    public event EventHandler<CaretPositionChangedEventArgs>? CaretPositionChanged;
    public event EventHandler<BreakpointToggledEventArgs>? BreakpointToggled;

    public CodeEditor()
    {
        _registryOptions = new RegistryOptions(ThemeName.DarkPlus);
        InitializeComponent();
    }

    protected override void OnLoaded(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLoaded(e);

        _editor = this.FindControl<TextEditor>("Editor");
        if (_editor is null) return;

        _textMateInstallation = _editor.InstallTextMate(_registryOptions);

        _editor.Document.TextChanged += OnDocumentTextChanged;
        _editor.TextArea.Caret.PositionChanged += OnCaretPositionChanged;
        _editor.TextArea.LeftMargins.Insert(0, new BreakpointMargin(this));

        _currentLineHighlighter = new CurrentLineHighlighter(_editor.TextArea.TextView);
        _editor.TextArea.TextView.BackgroundRenderers.Add(_currentLineHighlighter);

        // Apply initial text that may have been set before the editor was loaded
        if (!string.IsNullOrEmpty(Text))
        {
            _editor.Document.Text = Text;
        }

        UpdateSyntaxHighlighting();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (_editor is null) return;

        if (change.Property == TextProperty)
        {
            var newText = change.GetNewValue<string>() ?? string.Empty;
            if (_editor.Document.Text != newText)
            {
                _editor.Document.Text = newText;
            }
        }
        else if (change.Property == FilePathProperty)
        {
            UpdateSyntaxHighlighting();
        }
        else if (change.Property == CaretLineProperty || change.Property == CaretColumnProperty)
        {
            var line = CaretLine;
            var column = CaretColumn;

            if (_editor.Document.LineCount >= line)
            {
                var offset = _editor.Document.GetOffset(line, Math.Max(1, column));
                _editor.CaretOffset = offset;
            }
        }
    }

    private void UpdateSyntaxHighlighting()
    {
        if (_textMateInstallation is null || string.IsNullOrEmpty(FilePath)) return;

        var extension = Path.GetExtension(FilePath);
        var language = _registryOptions.GetLanguageByExtension(extension);

        if (language is not null)
        {
            _textMateInstallation.SetGrammar(_registryOptions.GetScopeByLanguageId(language.Id));
        }
    }

    private void OnDocumentTextChanged(object? sender, EventArgs e)
    {
        if (_editor is null) return;

        var newText = _editor.Document.Text;
        if (Text != newText)
        {
            Text = newText;
            IsModified = true;
            TextChanged?.Invoke(this, new TextChangedEventArgs(newText));
        }
    }

    private void OnCaretPositionChanged(object? sender, EventArgs e)
    {
        if (_editor is null) return;

        var location = _editor.Document.GetLocation(_editor.CaretOffset);
        CaretLine = location.Line;
        CaretColumn = location.Column;

        CaretPositionChanged?.Invoke(this, new CaretPositionChangedEventArgs(location.Line, location.Column));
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

    internal void ToggleBreakpoint(int line)
    {
        BreakpointToggled?.Invoke(this, new BreakpointToggledEventArgs(FilePath, line));
    }

    public void Focus()
    {
        _editor?.Focus();
    }

    public void SetBreakpoint(int line, bool enabled)
    {
        if (_editor?.TextArea.LeftMargins.OfType<BreakpointMargin>().FirstOrDefault() is { } margin)
        {
            margin.SetBreakpoint(line, enabled);
        }
    }

    public void SetCurrentExecutionLine(int? line)
    {
        _currentLineHighlighter?.SetCurrentLine(line);
    }
}

public sealed class TextChangedEventArgs(string text) : EventArgs
{
    public string Text { get; } = text;
}

public sealed class CaretPositionChangedEventArgs(int line, int column) : EventArgs
{
    public int Line { get; } = line;
    public int Column { get; } = column;
}

public sealed class BreakpointToggledEventArgs(string filePath, int line) : EventArgs
{
    public string FilePath { get; } = filePath;
    public int Line { get; } = line;
}
