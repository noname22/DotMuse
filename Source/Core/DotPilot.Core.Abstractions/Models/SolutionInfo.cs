namespace DotPilot.Core.Abstractions.Models;

public sealed record SolutionInfo(
    string FilePath,
    string Name,
    IReadOnlyList<ProjectInfo> Projects,
    IReadOnlyList<SolutionFolder> Folders,
    IReadOnlyList<string> BuildTypes,
    IReadOnlyList<string> Platforms);

public sealed record SolutionFolder(
    string Name,
    IReadOnlyList<ProjectInfo> Projects,
    IReadOnlyList<SolutionFolder> SubFolders);

public sealed record ProjectInfo(
    Guid Id,
    string Name,
    string FilePath,
    ProjectKind Kind,
    IReadOnlyList<DocumentInfo> Documents,
    IReadOnlyList<ProjectReference> ProjectReferences,
    IReadOnlyList<PackageReference> PackageReferences);

public sealed record DocumentInfo(
    string FilePath,
    string Name,
    DocumentKind Kind,
    IReadOnlyList<string> Folders);

public sealed record ProjectReference(
    Guid ProjectId,
    string ProjectName);

public sealed record PackageReference(
    string PackageId,
    string Version);

public enum ProjectKind
{
    Unknown,
    ClassLibrary,
    Console,
    WebApplication,
    WinExe,
    Test
}

public enum DocumentKind
{
    Unknown,
    CSharp,
    Razor,
    Xaml,
    Json,
    Xml,
    Markdown,
    Text
}
