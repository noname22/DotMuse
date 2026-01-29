using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Infrastructure.LanguageServices;

namespace DotPilot.Ui.Views.Editor.Completion;

public sealed class CompletionHandler : IDisposable
{
    private readonly TextEditor _editor;
    private readonly CompletionScheduler _completionScheduler = new();

    private CompletionWindow? _completionWindow;
    private bool _completionWindowVisible;
    private Guid? _pendingRequestId;
    private Guid? _currentSessionId;
    private string _lastFilterText = "";
    private int _startOffset;
    private bool _disposed;

    public CompletionHandler(TextEditor editor)
    {
        _editor = editor;
    }

    public IRoslynBackgroundWorkService? BackgroundWorkService { get; set; }

    public bool IsWindowVisible => _completionWindowVisible;

    public int StartOffset => _completionWindow?.StartOffset ?? _startOffset;

    public void ScheduleViaQueue(string filePath, CompletionTriggerKind triggerKind, char? triggerChar, int debounceMs)
    {
        if (BackgroundWorkService is null) return;

        _completionScheduler.Schedule(() =>
        {
            var caretOffset = _editor.CaretOffset;
            var startOffset = caretOffset;
            if (triggerKind == CompletionTriggerKind.Invoked)
            {
                while (startOffset > 0 && IsIdentifierChar(_editor.Document.GetCharAt(startOffset - 1)))
                    startOffset--;
            }

            var filterText = _editor.Document.GetText(startOffset, caretOffset - startOffset);
            var location = _editor.Document.GetLocation(caretOffset);

            var request = new CompletionRequest(
                filePath, location.Line, location.Column, _editor.Document.Text,
                triggerKind, triggerChar, filterText, startOffset);
            _pendingRequestId = BackgroundWorkService.Request(request);
        }, debounceMs);
    }

    public void OnCompletionReceived(CompletionResult result)
    {
        if (result.RequestId != _pendingRequestId) return;

        if (!result.Success || result.Items is null || result.Items.Count == 0)
        {
            if (_completionWindowVisible)
            {
                Close();
            }
            return;
        }

        // Store session info (only update StartOffset for initial completion, not filters)
        if (_currentSessionId != result.SessionId)
        {
            _currentSessionId = result.SessionId;
            _startOffset = result.StartOffset;
        }
        _lastFilterText = result.FilterText;

        // Check if user typed more while waiting
        var currentFilterText = _editor.Document.GetText(_startOffset, _editor.CaretOffset - _startOffset);

        if (currentFilterText != result.FilterText)
        {
            // User typed more - request another filter
            _lastFilterText = currentFilterText;
            var request = new CompletionFilterRequest(_currentSessionId.Value, currentFilterText);
            _pendingRequestId = BackgroundWorkService!.Request(request);
            return;
        }

        // Filter matches current state - show/update window
        if (_completionWindowVisible)
        {
            ReplaceCompletionItems(result.Items);
        }
        else
        {
            ShowCompletionWindow(result.Items, result.TotalCount);
        }
    }

    public void OnDocumentChanged(int removalLength, int insertionLength)
    {
        if (_completionWindow is null) return;

        var caretOffset = _editor.CaretOffset;

        if (removalLength > 0)
        {
            // Close completion if backspacing past the start
            if (caretOffset <= _completionWindow.StartOffset)
            {
                Close();
            }
            else
            {
                var lineStart = _editor.Document.GetLineByOffset(caretOffset).Offset;
                var textBeforeCaret = _editor.Document.GetText(lineStart, caretOffset - lineStart);
                if (string.IsNullOrWhiteSpace(textBeforeCaret))
                {
                    Close();
                }
                else if (_completionWindowVisible && _currentSessionId is not null)
                {
                    RequestCompletionFilter();
                }
            }
        }
        else if (insertionLength > 0 && _completionWindowVisible && _currentSessionId is not null)
        {
            RequestCompletionFilter();
        }
    }

    public void Close()
    {
        _completionScheduler.Cancel();
        _pendingRequestId = null;
        if (_completionWindowVisible)
        {
            _completionWindowVisible = false;
            _completionWindow?.Close();
        }
        if (_currentSessionId.HasValue)
        {
            BackgroundWorkService?.InvalidateCompletionSession(_currentSessionId.Value);
            _currentSessionId = null;
        }
        _lastFilterText = "";
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Close();
        _completionScheduler.Dispose();
    }

    private void RequestCompletionFilter()
    {
        if (BackgroundWorkService is null || _currentSessionId is null) return;

        var caretOffset = _editor.CaretOffset;
        if (_startOffset < 0 || _startOffset > caretOffset || caretOffset > _editor.Document.TextLength)
        {
            return;
        }

        var filterText = _editor.Document.GetText(_startOffset, caretOffset - _startOffset);
        if (filterText == _lastFilterText) return;

        _lastFilterText = filterText;
        var request = new CompletionFilterRequest(_currentSessionId.Value, filterText);
        _pendingRequestId = BackgroundWorkService.Request(request);
    }

    private void ShowCompletionWindow(IReadOnlyList<CompletionItem> items, int totalCount)
    {
        if (_completionWindow is null)
        {
            _completionWindow = new CompletionWindow(_editor.TextArea);
            _completionWindow.Closed += (_, _) =>
            {
                _completionWindowVisible = false;
                _completionWindow = null;

                // Invalidate session when window closes
                if (_currentSessionId.HasValue)
                {
                    BackgroundWorkService?.InvalidateCompletionSession(_currentSessionId.Value);
                    _currentSessionId = null;
                }
            };
        }

        _completionWindow.StartOffset = _startOffset;

        var completionDataItems = items.Select(item => (ICompletionData)new CompletionData(item));
        _completionWindow.CompletionList.ReplaceItems(completionDataItems);
        _completionWindow.CompletionList.SelectFirst();
        _completionWindow.UpdateVisibility();

        _completionWindowVisible = true;
        _completionWindow.Show();
    }

    private void ReplaceCompletionItems(IReadOnlyList<CompletionItem> items)
    {
        if (_completionWindow is null) return;

        if (items.Count == 0)
        {
            Close();
            return;
        }

        var completionDataItems = items.Select(item => (ICompletionData)new CompletionData(item));
        _completionWindow.CompletionList.ReplaceItems(completionDataItems);
        _completionWindow.CompletionList.SelectFirst();
        _completionWindow.UpdateVisibility();
    }

    private static bool IsIdentifierChar(char c) => char.IsLetterOrDigit(c) || c == '_';
}
