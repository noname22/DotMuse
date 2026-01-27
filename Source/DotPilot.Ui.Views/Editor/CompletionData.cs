using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit.CodeCompletion;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using DotPilot.Abstractions.Models;
using Material.Icons;
using Material.Icons.Avalonia;

namespace DotPilot.Ui.Views.Editor;

public sealed class CompletionData : ICompletionData
{
    public CompletionItem Item { get; }

    public CompletionData(CompletionItem item)
    {
        Item = item;
    }

    public object Content => CreateContent();

    public object? Description => Item.Documentation ?? Item.Detail;

    public IImage? Image => null;

    public double Priority => Item.SortPriority ?? 0;

    public string Text => Item.Label;

    public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs)
    {
        textArea.Document.Replace(completionSegment, Item.InsertText ?? Item.Label);
    }

    private object CreateContent()
    {
        var (iconKind, color) = GetIconForKind(Item.Kind);

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                new MaterialIcon
                {
                    Kind = iconKind,
                    Width = 16,
                    Height = 16,
                    Foreground = new SolidColorBrush(color)
                },
                new TextBlock { Text = Item.Label }
            }
        };
    }

    private static (MaterialIconKind IconKind, Color Color) GetIconForKind(CompletionItemKind kind)
    {
        var iconKind = kind switch
        {
            CompletionItemKind.Method => MaterialIconKind.CubeOutline,
            CompletionItemKind.Function => MaterialIconKind.Function,
            CompletionItemKind.Constructor => MaterialIconKind.CubeOutline,
            CompletionItemKind.Field => MaterialIconKind.CodeBracesBox,
            CompletionItemKind.Variable => MaterialIconKind.AlphaBBox,
            CompletionItemKind.Class => MaterialIconKind.AlphaCBox,
            CompletionItemKind.Interface => MaterialIconKind.AlphaIBox,
            CompletionItemKind.Module => MaterialIconKind.PackageVariantClosed,
            CompletionItemKind.Property => MaterialIconKind.Wrench,
            CompletionItemKind.Unit => MaterialIconKind.RulerSquare,
            CompletionItemKind.Value => MaterialIconKind.Numeric,
            CompletionItemKind.Enum => MaterialIconKind.AlphaEBox,
            CompletionItemKind.Keyword => MaterialIconKind.Key,
            CompletionItemKind.Snippet => MaterialIconKind.CodeBraces,
            CompletionItemKind.Color => MaterialIconKind.Palette,
            CompletionItemKind.File => MaterialIconKind.File,
            CompletionItemKind.Reference => MaterialIconKind.BookmarkBox,
            CompletionItemKind.Folder => MaterialIconKind.Folder,
            CompletionItemKind.EnumMember => MaterialIconKind.AlphaEBox,
            CompletionItemKind.Constant => MaterialIconKind.Pi,
            CompletionItemKind.Struct => MaterialIconKind.AlphaSBox,
            CompletionItemKind.Event => MaterialIconKind.LightningBolt,
            CompletionItemKind.Operator => MaterialIconKind.PlusMinusBox,
            CompletionItemKind.TypeParameter => MaterialIconKind.AlphaTBox,
            CompletionItemKind.Namespace => MaterialIconKind.CodeBraces,
            _ => MaterialIconKind.Text
        };

        var color = kind switch
        {
            CompletionItemKind.Method or CompletionItemKind.Function or CompletionItemKind.Constructor
                => Color.Parse("#DCDCAA"),
            CompletionItemKind.Class or CompletionItemKind.Struct or CompletionItemKind.Interface
                => Color.Parse("#4EC9B0"),
            CompletionItemKind.Enum or CompletionItemKind.EnumMember
                => Color.Parse("#B8D7A3"),
            CompletionItemKind.Property or CompletionItemKind.Field
                => Color.Parse("#9CDCFE"),
            CompletionItemKind.Variable or CompletionItemKind.Constant
                => Color.Parse("#9CDCFE"),
            CompletionItemKind.Keyword
                => Color.Parse("#569CD6"),
            CompletionItemKind.Namespace
                => Color.Parse("#4EC9B0"),
            CompletionItemKind.Event
                => Color.Parse("#C586C0"),
            _ => Color.Parse("#D4D4D4")
        };

        return (iconKind, color);
    }
}
