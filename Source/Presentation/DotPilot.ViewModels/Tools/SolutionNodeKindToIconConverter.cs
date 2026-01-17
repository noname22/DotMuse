using System.Globalization;
using Avalonia.Data.Converters;

namespace DotPilot.ViewModels.Tools;

public class SolutionNodeKindToIconConverter : IValueConverter
{
    public static readonly SolutionNodeKindToIconConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not SolutionNodeKind kind) return "📄";

        return kind switch
        {
            SolutionNodeKind.Solution => "🏠",
            SolutionNodeKind.Folder => "📁",
            SolutionNodeKind.Project => "📦",
            SolutionNodeKind.CSharpFile => "📜",
            SolutionNodeKind.RazorFile => "⚡",
            SolutionNodeKind.XamlFile => "🎨",
            SolutionNodeKind.JsonFile => "📋",
            SolutionNodeKind.XmlFile => "📋",
            SolutionNodeKind.File => "📄",
            _ => "📄"
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
