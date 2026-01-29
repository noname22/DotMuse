using System.Globalization;
using Avalonia.Data.Converters;
using DotPilot.Abstractions.Models;
using Material.Icons;

namespace DotPilot.Ui.Views.Converters;

public class SolutionNodeKindToIconConverter : IValueConverter
{
    public static readonly SolutionNodeKindToIconConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null)
            return MaterialIconKind.File;

        // Support both MVVM (SolutionNodeKind from VM) and MVP (SolutionNodeKind from Model)
        var kind = value switch
        {
            SolutionNodeKind mvpKind => mvpKind,
            _ when value.GetType().Name == "SolutionNodeKind" => MapLegacyKind(value),
            _ => (SolutionNodeKind?)null
        };

        if (kind is null)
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

    private static SolutionNodeKind MapLegacyKind(object value)
    {
        var name = value.ToString();
        return name switch
        {
            "Solution" => SolutionNodeKind.Solution,
            "Folder" => SolutionNodeKind.Folder,
            "Project" => SolutionNodeKind.Project,
            "CSharpFile" => SolutionNodeKind.CSharpFile,
            "RazorFile" => SolutionNodeKind.RazorFile,
            "XamlFile" => SolutionNodeKind.XamlFile,
            "JsonFile" => SolutionNodeKind.JsonFile,
            "XmlFile" => SolutionNodeKind.XmlFile,
            _ => SolutionNodeKind.File
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
