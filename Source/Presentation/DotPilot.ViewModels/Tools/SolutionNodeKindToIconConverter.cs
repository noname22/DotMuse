using System.Globalization;
using Avalonia.Data.Converters;
using Material.Icons;

namespace DotPilot.ViewModels.Tools;

public class SolutionNodeKindToIconConverter : IValueConverter
{
    public static readonly SolutionNodeKindToIconConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not SolutionNodeKind kind)
            return MaterialIconKind.File;

        return kind switch
        {
            SolutionNodeKind.Solution => MaterialIconKind.ApplicationBracesOutline,
            SolutionNodeKind.Folder => MaterialIconKind.Folder,
            SolutionNodeKind.Project => MaterialIconKind.PackageVariantClosed,
            SolutionNodeKind.CSharpFile => MaterialIconKind.LanguageCsharp,
            SolutionNodeKind.RazorFile => MaterialIconKind.LanguageHtml5,
            SolutionNodeKind.XamlFile => MaterialIconKind.Xml,
            SolutionNodeKind.JsonFile => MaterialIconKind.CodeJson,
            SolutionNodeKind.XmlFile => MaterialIconKind.FileXmlBox,
            SolutionNodeKind.File => MaterialIconKind.File,
            _ => MaterialIconKind.File
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
