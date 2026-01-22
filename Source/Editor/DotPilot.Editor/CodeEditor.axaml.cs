using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Material.Icons;
using Material.Icons.Avalonia;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.TextMate;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.LanguageServices.Queue;
using TextMateSharp.Grammars;

namespace DotPilot.Editor;

public delegate Task<SignatureHelpInfo?> SignatureHelpProviderDelegate(
    string filePath, int line, int column, string documentText, CancellationToken cancellationToken);

public delegate Task<CompletionInfo> CompletionProviderDelegate(
    string filePath, int line, int column, string documentText,
    CompletionTriggerKind triggerKind, char? triggerCharacter,
    CancellationToken cancellationToken);

public partial class CodeEditor : UserControl
{
    private TextEditor? _editor;
    private TextMate.Installation? _textMateInstallation;
    private CurrentLineHighlighter? _currentLineHighlighter;
    private DiagnosticSquiggleRenderer? _squiggleRenderer;
    private UnusedCodeDimmer? _unusedCodeDimmer;
    private OverloadInsightWindow? _signatureHelpWindow;
    private CancellationTokenSource? _signatureHelpCts;
    private CompletionWindow? _completionWindow;
    private bool _completionWindowVisible;
    private CancellationTokenSource? _completionCts;
    private DispatcherTimer? _completionDebounceTimer;
    private Action? _pendingCompletionAction;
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

    private IRoslynQueueService? _roslynQueueService;
    private Guid? _pendingCompletionRequestId;
    private Guid? _pendingSignatureHelpRequestId;
    private CompletionTriggerKind _pendingCompletionTriggerKind;
    private Guid? _currentCompletionSessionId;
    private string _lastFilterText = "";
    private int _completionStartOffset;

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

        _editor.Options.ConvertTabsToSpaces = true;
        _editor.Options.ShowColumnRulers = true;
        _editor.Options.ColumnRulerPositions = [150];
        _editor.Options.HighlightCurrentLine = true;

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

        _editor.Bind(TextEditor.FontSizeProperty, this.GetObservable(TemplatedControl.FontSizeProperty));

        // Apply the bound document if it was set before the editor was loaded
        if (Document is not null)
        {
            SetEditorDocument(Document);
        }

        UpdateSyntaxHighlighting();
    }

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
            if (_editor is null) return;

            var line = CaretLine;
            var column = CaretColumn;

            if (_editor.Document.LineCount >= line)
            {
                var offset = _editor.Document.GetOffset(line, Math.Max(1, column));
                _editor.CaretOffset = offset;
            }
        }
    }

    private void SetEditorDocument(TextDocument document)
    {
        if (_editor is null) return;

        _editor.Document = document;
        document.Changed += OnDocumentChanged;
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

        // Handle completion filtering on document changes
        if (_completionWindow is not null && _editor is not null)
        {
            var caretOffset = _editor.CaretOffset;

            if (e.RemovalLength > 0)
            {
                // Close completion if backspacing past the start
                if (caretOffset <= _completionWindow.StartOffset)
                {
                    CloseCompletion();
                }
                else
                {
                    var lineStart = _editor.Document.GetLineByOffset(caretOffset).Offset;
                    var textBeforeCaret = _editor.Document.GetText(lineStart, caretOffset - lineStart);
                    if (string.IsNullOrWhiteSpace(textBeforeCaret))
                    {
                        CloseCompletion();
                    }
                    else if (_completionWindowVisible && _currentCompletionSessionId is not null)
                    {
                        RequestCompletionFilter();
                    }
                }
            }
            else if (e.InsertionLength > 0 && _completionWindowVisible && _currentCompletionSessionId is not null)
            {
                RequestCompletionFilter();
            }
        }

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

    private static string NormalizeExtension(string extension)
    {
        return extension.ToLowerInvariant() switch
        {
            ".slnx" => ".xml",
            _ => extension
        };
    }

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
        if (RoslynQueueService is not null)
        {
            if (ch == '.')
            {
                // Close any existing completion session before starting member completion
                CloseCompletion();
                ScheduleQueueCompletion(FilePath, CompletionTriggerKind.TriggerCharacter, '.', debounceMs: 0);
            }
            else if ((char.IsLetter(ch) || ch == '_') && _completionWindow is null)
            {
                ScheduleQueueCompletion(FilePath, CompletionTriggerKind.Invoked, null, debounceMs: 150);
            }

            switch (ch)
            {
                case '(':
                case ',':
                {
                    var location = _editor.Document.GetLocation(_editor.CaretOffset);
                    _pendingSignatureHelpRequestId = RoslynQueueService.RequestSignatureHelp(
                        FilePath, location.Line, location.Column, _editor.Document.Text);
                    break;
                }
                case ')':
                    CloseSignatureHelp();
                    break;
            }
        }
        else
        {
            // Fallback to delegate-based completion
            if (CompletionProvider is not null)
            {
                var filePath = FilePath;
                var location = _editor.Document.GetLocation(_editor.CaretOffset);
                var documentText = _editor.Document.Text;
                var provider = CompletionProvider;

                if (ch == '.')
                {
                    ScheduleCompletion(filePath, location.Line, location.Column, documentText,
                        CompletionTriggerKind.TriggerCharacter, '.', provider, debounceMs: 0);
                }
                else if ((char.IsLetter(ch) || ch == '_') && _completionWindow is null)
                {
                    ScheduleCompletion(filePath, location.Line, location.Column, documentText,
                        CompletionTriggerKind.Invoked, null, provider, debounceMs: 150);
                }
            }

            if (SignatureHelpProvider is not null)
            {
                switch (ch)
                {
                    case '(':
                    case ',':
                        var filePath = FilePath;
                        var location = _editor.Document.GetLocation(_editor.CaretOffset);
                        var documentText = _editor.Document.Text;
                        var provider = SignatureHelpProvider;
                        _ = Task.Run(() => ShowSignatureHelpAsync(filePath, location.Line, location.Column, documentText, provider));
                        break;
                    case ')':
                        CloseSignatureHelp();
                        break;
                }
            }
        }
    }

    private async Task ShowSignatureHelpAsync(
        string filePath,
        int line,
        int column,
        string documentText,
        SignatureHelpProviderDelegate provider)
    {
        _signatureHelpCts?.Cancel();
        _signatureHelpCts = new CancellationTokenSource();
        var token = _signatureHelpCts.Token;

        try
        {
            var signatureHelp = await provider(
                filePath,
                line,
                column,
                documentText,
                token).ConfigureAwait(false);

            if (signatureHelp is null || signatureHelp.Signatures.Count == 0)
            {
                await Dispatcher.UIThread.InvokeAsync(CloseSignatureHelp);
                return;
            }

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (_editor is null) return;

                if (_signatureHelpWindow is not null)
                {
                    _signatureHelpWindow.Provider = new SignatureHelpOverloadProvider(signatureHelp);
                }
                else
                {
                    _signatureHelpWindow = new OverloadInsightWindow(_editor.TextArea)
                    {
                        Provider = new SignatureHelpOverloadProvider(signatureHelp)
                    };
                    _signatureHelpWindow.Closed += (_, _) => _signatureHelpWindow = null;
                    _signatureHelpWindow.Show();
                }
            });
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void CloseSignatureHelp()
    {
        _signatureHelpCts?.Cancel();
        _signatureHelpWindow?.Close();
        _signatureHelpWindow = null;
    }

    private async Task ShowCompletionAsync(
        string filePath,
        int line,
        int column,
        string documentText,
        CompletionTriggerKind triggerKind,
        char? triggerChar,
        CompletionProviderDelegate provider)
    {
        _completionCts?.Cancel();
        _completionCts = new CancellationTokenSource();
        var token = _completionCts.Token;

        try
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();

            var completionInfo = await provider(
                filePath,
                line,
                column,
                documentText,
                triggerKind,
                triggerChar,
                token).ConfigureAwait(false);

            var providerMs = stopwatch.ElapsedMilliseconds;

            if (completionInfo.Items.Count == 0)
            {
                return;
            }

            // Measure time waiting for UI thread
            stopwatch.Restart();

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var uiQueueMs = stopwatch.ElapsedMilliseconds;

                if (_editor is null) return;

                // Skip if completion is already visible
                if (_completionWindowVisible)
                {
                    return;
                }

                stopwatch.Restart();
                var createWindowMs = 0L;

                // Create completion window (cannot reuse after close - Avalonia disposes it)
                if (_completionWindow is null)
                {
                    _completionWindow = new CompletionWindow(_editor.TextArea);
                    _completionWindow.CompletionList.IsFiltering = false;
                    _completionWindow.Closed += (_, _) =>
                    {
                        _completionWindowVisible = false;
                        _completionWindow = null;
                    };
                    createWindowMs = stopwatch.ElapsedMilliseconds;
                }
                else
                {
                    // Window still exists (shouldn't happen normally), clear items
                    _completionWindow.CompletionList.CompletionData.Clear();
                }

                var startOffset = _completionWindow.StartOffset;
                if (triggerKind == CompletionTriggerKind.Invoked)
                {
                    var offset = _editor.CaretOffset;
                    var document = _editor.Document;
                    while (offset > 0 && IsIdentifierChar(document.GetCharAt(offset - 1)))
                        offset--;
                    startOffset = offset;
                    _completionWindow.StartOffset = startOffset;
                }

                stopwatch.Restart();
                foreach (var item in completionInfo.Items)
                {
                    _completionWindow.CompletionList.CompletionData.Add(new CompletionData(item));
                }
                var populateMs = stopwatch.ElapsedMilliseconds;

                stopwatch.Restart();
                _completionWindowVisible = true;
                _completionWindow.Show();
                var showMs = stopwatch.ElapsedMilliseconds;

                // Trigger initial filtering with already-typed text
                stopwatch.Restart();
                var typedText = _editor.Document.GetText(startOffset, _editor.CaretOffset - startOffset);
                if (!string.IsNullOrEmpty(typedText))
                {
                    _completionWindow.CompletionList.SelectItem(typedText);
                }
            });
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void ScheduleCompletion(
        string filePath,
        int line,
        int column,
        string documentText,
        CompletionTriggerKind triggerKind,
        char? triggerChar,
        CompletionProviderDelegate provider,
        int debounceMs)
    {
        _pendingCompletionAction = () => _ = Task.Run(() => ShowCompletionAsync(
            filePath, line, column, documentText, triggerKind, triggerChar, provider));

        if (_completionDebounceTimer is null)
        {
            _completionDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(debounceMs) };
            _completionDebounceTimer.Tick += OnCompletionDebounceTimerTick;
            _completionDebounceTimer.Start();
        }
        else
        {
            _completionDebounceTimer.Stop();
            _completionDebounceTimer.Interval = TimeSpan.FromMilliseconds(debounceMs);
            _completionDebounceTimer.Start();
        }
    }

    private void OnCompletionDebounceTimerTick(object? sender, EventArgs e)
    {
        // Stop the timer (it's a one-shot debounce)
        _completionDebounceTimer?.Stop();

        var action = _pendingCompletionAction;
        _pendingCompletionAction = null;
        action?.Invoke();
    }

    private void CloseCompletion()
    {
        _completionDebounceTimer?.Stop();
        _pendingCompletionAction = null;
        _pendingCompletionRequestId = null;
        _completionCts?.Cancel();
        if (_completionWindowVisible)
        {
            _completionWindowVisible = false;
            _completionWindow?.Close();
        }
        if (_currentCompletionSessionId.HasValue)
        {
            RoslynQueueService?.InvalidateCompletionSession(_currentCompletionSessionId.Value);
            _currentCompletionSessionId = null;
        }
        _lastFilterText = "";
    }

    private void ScheduleQueueCompletion(
        string filePath,
        CompletionTriggerKind triggerKind,
        char? triggerChar,
        int debounceMs)
    {
        if (RoslynQueueService is null || _editor is null) return;

        _pendingCompletionTriggerKind = triggerKind;
        _pendingCompletionAction = () =>
        {
            if (_editor is null) return;

            // Calculate start offset and filter text at request time (after debounce)
            var caretOffset = _editor.CaretOffset;
            var startOffset = caretOffset;
            if (triggerKind == CompletionTriggerKind.Invoked)
            {
                while (startOffset > 0 && IsIdentifierChar(_editor.Document.GetCharAt(startOffset - 1)))
                    startOffset--;
            }

            var filterText = _editor.Document.GetText(startOffset, caretOffset - startOffset);
            var location = _editor.Document.GetLocation(caretOffset);

            _pendingCompletionRequestId = RoslynQueueService.RequestCompletion(
                filePath, location.Line, location.Column, _editor.Document.Text,
                triggerKind, triggerChar, filterText, startOffset);
        };

        if (_completionDebounceTimer is null)
        {
            _completionDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(debounceMs) };
            _completionDebounceTimer.Tick += OnCompletionDebounceTimerTick;
            _completionDebounceTimer.Start();
        }
        else
        {
            _completionDebounceTimer.Stop();
            _completionDebounceTimer.Interval = TimeSpan.FromMilliseconds(debounceMs);
            _completionDebounceTimer.Start();
        }
    }

    private void OnCompletionReceived(object? sender, CompletionResultEventArgs e)
    {
        if (e.Result.RequestId != _pendingCompletionRequestId) return;
        if (_editor is null) return;

        if (!e.Result.Success || e.Result.Items is null || e.Result.Items.Count == 0)
        {
            if (_completionWindowVisible)
            {
                CloseCompletion();
            }
            return;
        }

        // Store session info from result (only update StartOffset for initial completion, not filters)
        if (_currentCompletionSessionId != e.Result.SessionId)
        {
            _currentCompletionSessionId = e.Result.SessionId;
            _completionStartOffset = e.Result.StartOffset;
        }
        _lastFilterText = e.Result.FilterText;

        // Check if user typed more while waiting
        var currentFilterText = _editor.Document.GetText(_completionStartOffset, _editor.CaretOffset - _completionStartOffset);

        if (currentFilterText != e.Result.FilterText)
        {
            // User typed more - request another filter
            _lastFilterText = currentFilterText;
            _pendingCompletionRequestId = RoslynQueueService!.RequestCompletionFilter(_currentCompletionSessionId.Value, currentFilterText);
            return;
        }

        // Filter matches current state - show/update window
        if (_completionWindowVisible)
        {
            ReplaceCompletionItems(e.Result.Items);
        }
        else
        {
            ShowCompletionWindow(e.Result.Items, e.Result.TotalCount);
        }
    }

    private void ShowCompletionWindow(IReadOnlyList<CompletionItem> items, int totalCount)
    {
        if (_editor is null) return;

        if (_completionWindow is null)
        {
            _completionWindow = new CompletionWindow(_editor.TextArea);
            _completionWindow.CompletionList.IsFiltering = false;
            _completionWindow.Closed += (_, _) =>
            {
                _completionWindowVisible = false;
                _completionWindow = null;

                // If we still have a session and there's typed text, request a filter
                // (the window may have closed because AvaloniaEdit thought nothing matched)
                if (_currentCompletionSessionId.HasValue && _editor is not null && RoslynQueueService is not null)
                {
                    var caretOffset = _editor.CaretOffset;
                    if (_completionStartOffset >= 0 && _completionStartOffset <= caretOffset && caretOffset <= _editor.Document.TextLength)
                    {
                        var currentFilterText = _editor.Document.GetText(_completionStartOffset, caretOffset - _completionStartOffset);
                        if (!string.IsNullOrEmpty(currentFilterText) && currentFilterText != _lastFilterText)
                        {
                            _lastFilterText = currentFilterText;
                            _pendingCompletionRequestId = RoslynQueueService.RequestCompletionFilter(
                                _currentCompletionSessionId.Value, currentFilterText);
                            return; // Don't invalidate session yet
                        }
                    }
                }

                // No text or filter already requested - invalidate session
                if (_currentCompletionSessionId.HasValue)
                {
                    RoslynQueueService?.InvalidateCompletionSession(_currentCompletionSessionId.Value);
                    _currentCompletionSessionId = null;
                }
            };
        }
        else
        {
            _completionWindow.CompletionList.CompletionData.Clear();
        }

        // Use startOffset from the result (stored in _completionStartOffset)
        _completionWindow.StartOffset = _completionStartOffset;

        foreach (var item in items)
        {
            _completionWindow.CompletionList.CompletionData.Add(new CompletionData(item));
        }

        _completionWindowVisible = true;
        _completionWindow.Show();

        SelectFirstCompletionItem();
    }

    private void ReplaceCompletionItems(IReadOnlyList<CompletionItem> items)
    {
        if (_completionWindow is null || _editor is null) return;

        if (items.Count == 0)
        {
            CloseCompletion();
            return;
        }

        var completionList = _completionWindow.CompletionList;
        completionList.CompletionData.Clear();

        foreach (var item in items)
        {
            completionList.CompletionData.Add(new CompletionData(item));
        }

        SelectFirstCompletionItem();
    }

    private void SelectFirstCompletionItem()
    {
        // Deferred to let ListBox sync with CompletionData
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                if (_completionWindow?.CompletionList is { } cl)
                {
                    var first = cl.CompletionData.FirstOrDefault();
                    if (first is not null)
                    {
                        // This may throw due to ListBox sync issues, but selection still works
                        cl.SelectedItem = first;
                    }
                }
            }
            catch (ArgumentOutOfRangeException)
            {
                // Ignore - selection state is updated before the exception
            }
        }, DispatcherPriority.Background);
    }

    private void RequestCompletionFilter()
    {
        if (_editor is null || RoslynQueueService is null || _currentCompletionSessionId is null) return;

        var caretOffset = _editor.CaretOffset;
        if (_completionStartOffset < 0 || _completionStartOffset > caretOffset || caretOffset > _editor.Document.TextLength)
        {
            return;
        }

        var filterText = _editor.Document.GetText(_completionStartOffset, caretOffset - _completionStartOffset);
        if (filterText == _lastFilterText) return;

        _lastFilterText = filterText;
        _pendingCompletionRequestId = RoslynQueueService.RequestCompletionFilter(_currentCompletionSessionId.Value, filterText);
    }

    private void OnSignatureHelpReceived(object? sender, SignatureHelpResultEventArgs e)
    {
        if (e.Result.RequestId != _pendingSignatureHelpRequestId) return;
        if (!e.Result.Success || e.Result.SignatureHelp is null || e.Result.SignatureHelp.Signatures.Count == 0)
        {
            CloseSignatureHelp();
            return;
        }

        ShowSignatureHelpWindowDirectly(e.Result.SignatureHelp);
    }

    private void ShowSignatureHelpWindowDirectly(SignatureHelpInfo signatureHelp)
    {
        if (_editor is null) return;

        if (_signatureHelpWindow is not null)
        {
            _signatureHelpWindow.Provider = new SignatureHelpOverloadProvider(signatureHelp);
        }
        else
        {
            _signatureHelpWindow = new OverloadInsightWindow(_editor.TextArea)
            {
                Provider = new SignatureHelpOverloadProvider(signatureHelp)
            };
            _signatureHelpWindow.Closed += (_, _) => _signatureHelpWindow = null;
            _signatureHelpWindow.Show();
        }
    }

    private static bool IsIdentifierChar(char c) => char.IsLetterOrDigit(c) || c == '_';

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

public sealed class ZoomRequestedEventArgs(int delta) : EventArgs
{
    public int Delta { get; } = delta;
}

public sealed class TextContentChangedEventArgs(
    string text,
    int offset,
    int removalLength,
    string insertedText) : EventArgs
{
    public string Text { get; } = text;
    public int Offset { get; } = offset;
    public int RemovalLength { get; } = removalLength;
    public string InsertedText { get; } = insertedText;
}
