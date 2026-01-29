using System.ComponentModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using AvaloniaEdit.CodeCompletion;
using DotPilot.Abstractions.Models;

namespace DotPilot.Ui.Views.Editor;

public sealed class SignatureHelpOverloadProvider : IOverloadProvider, INotifyPropertyChanged
{
    private static readonly FontFamily MonospaceFont = new("avares://DotPilot.Resources/Fonts#JetBrains Mono");

    private readonly SignatureHelpInfo _signatureHelp;
    private int _selectedIndex;

    public SignatureHelpOverloadProvider(SignatureHelpInfo signatureHelp)
    {
        _signatureHelp = signatureHelp;
        _selectedIndex = signatureHelp.ActiveSignature;
    }

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (_selectedIndex == value) return;
            _selectedIndex = value;
            OnPropertyChanged(nameof(SelectedIndex));
            OnPropertyChanged(nameof(CurrentIndexText));
            OnPropertyChanged(nameof(CurrentHeader));
            OnPropertyChanged(nameof(CurrentContent));
        }
    }

    public int Count => _signatureHelp.Signatures.Count;

    public string CurrentIndexText
    {
        get
        {
            var width = Count.ToString(CultureInfo.InvariantCulture).Length;
            return $"{(_selectedIndex + 1).ToString(CultureInfo.InvariantCulture).PadLeft(width)} of {Count}";
        }
    }

    public object? CurrentHeader
    {
        get
        {
            if (_selectedIndex < 0 || _selectedIndex >= _signatureHelp.Signatures.Count)
                return null;

            var signature = _signatureHelp.Signatures[_selectedIndex];
            return CreateHeaderTextBlock(signature, _signatureHelp.ActiveParameter);
        }
    }

    public object? CurrentContent
    {
        get
        {
            if (_selectedIndex < 0 || _selectedIndex >= _signatureHelp.Signatures.Count)
                return null;

            var signature = _signatureHelp.Signatures[_selectedIndex];
            var content = signature.Documentation ?? string.Empty;

            if (_signatureHelp.ActiveParameter >= 0 &&
                _signatureHelp.ActiveParameter < signature.Parameters.Count)
            {
                var param = signature.Parameters[_signatureHelp.ActiveParameter];
                if (!string.IsNullOrEmpty(param.Documentation))
                {
                    if (!string.IsNullOrEmpty(content))
                        content += "\n\n";
                    content += $"{param.Label}: {param.Documentation}";
                }
            }

            return string.IsNullOrEmpty(content) ? null : content;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private static TextBlock CreateHeaderTextBlock(SignatureInfo signature, int activeParameter)
    {
        var textBlock = new TextBlock
        {
            FontFamily = MonospaceFont,
            TextWrapping = TextWrapping.Wrap
        };

        if (signature.Parameters.Count == 0)
        {
            textBlock.Text = signature.Label;
            return textBlock;
        }

        var label = signature.Label;
        var openParen = label.IndexOf('(');
        var closeParen = label.LastIndexOf(')');

        if (openParen < 0 || closeParen < 0)
        {
            textBlock.Text = signature.Label;
            return textBlock;
        }

        // Add prefix (method name and opening paren)
        textBlock.Inlines!.Add(new Run(label[..(openParen + 1)]));

        // Add parameters with highlighting for active parameter
        for (var i = 0; i < signature.Parameters.Count; i++)
        {
            if (i > 0)
                textBlock.Inlines.Add(new Run(", "));

            var param = signature.Parameters[i].Label;
            var run = new Run(param);

            if (i == activeParameter)
            {
                run.FontWeight = FontWeight.Bold;
                run.FontStyle = FontStyle.Italic;
            }

            textBlock.Inlines.Add(run);
        }

        // Add closing paren and return type
        textBlock.Inlines.Add(new Run(label[closeParen..]));

        return textBlock;
    }
}
