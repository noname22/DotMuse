using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace DotPilot.Ui.Views.Editor;

public sealed class BracketMatchingRenderer : HighlightRenderer
{
    private static readonly Dictionary<char, char> OpeningBrackets = new()
    {
        ['('] = ')', ['['] = ']', ['{'] = '}'
    };

    private static readonly Dictionary<char, char> ClosingBrackets = new()
    {
        [')'] = '(', [']'] = '[', ['}'] = '{'
    };

    private readonly TextEditor _textEditor;

    public BracketMatchingRenderer(TextView textView, TextEditor textEditor)
        : base(textView, textEditor)
    {
        _textEditor = textEditor;
    }

    public void UpdateHighlight()
    {
        if (_textEditor.Document is null) return;

        var (open, close) = FindMatchingBrackets(_textEditor.CaretOffset);
        if (open.HasValue && close.HasValue)
            SetSegments((open.Value, open.Value + 1), (close.Value, close.Value + 1));
        else
            ClearHighlights();
    }

    private (int? open, int? close) FindMatchingBrackets(int caretOffset)
    {
        var doc = _textEditor.Document;
        if (doc.TextLength == 0) return (null, null);

        // Check character at caret and before caret
        int? bracketOffset = null;
        char bracketChar = '\0';

        if (caretOffset < doc.TextLength)
        {
            var ch = doc.GetCharAt(caretOffset);
            if (OpeningBrackets.ContainsKey(ch) || ClosingBrackets.ContainsKey(ch))
            {
                bracketOffset = caretOffset;
                bracketChar = ch;
            }
        }

        if (bracketOffset is null && caretOffset > 0)
        {
            var ch = doc.GetCharAt(caretOffset - 1);
            if (OpeningBrackets.ContainsKey(ch) || ClosingBrackets.ContainsKey(ch))
            {
                bracketOffset = caretOffset - 1;
                bracketChar = ch;
            }
        }

        if (bracketOffset is null) return (null, null);

        // Find matching bracket
        if (OpeningBrackets.TryGetValue(bracketChar, out var closeChar))
        {
            var matchOffset = FindClosingBracket(doc, bracketOffset.Value, bracketChar, closeChar);
            return matchOffset.HasValue ? (bracketOffset, matchOffset) : (null, null);
        }
        else if (ClosingBrackets.TryGetValue(bracketChar, out var openChar))
        {
            var matchOffset = FindOpeningBracket(doc, bracketOffset.Value, openChar, bracketChar);
            return matchOffset.HasValue ? (matchOffset, bracketOffset) : (null, null);
        }

        return (null, null);
    }

    private static int? FindClosingBracket(TextDocument doc, int openPos, char open, char close)
    {
        int depth = 1;
        for (int i = openPos + 1; i < doc.TextLength; i++)
        {
            var ch = doc.GetCharAt(i);
            if (ch == open) depth++;
            else if (ch == close) { depth--; if (depth == 0) return i; }
        }
        return null;
    }

    private static int? FindOpeningBracket(TextDocument doc, int closePos, char open, char close)
    {
        int depth = 1;
        for (int i = closePos - 1; i >= 0; i--)
        {
            var ch = doc.GetCharAt(i);
            if (ch == close) depth++;
            else if (ch == open) { depth--; if (depth == 0) return i; }
        }
        return null;
    }
}
