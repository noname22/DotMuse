using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.SolutionPersistence;
using Microsoft.VisualStudio.SolutionPersistence.Model;
using Microsoft.VisualStudio.SolutionPersistence.Serializer;

namespace DotPilot.Infrastructure.Workspace;

#pragma warning disable CS0067 // Event is never used
public sealed class SolutionService : ISolutionService
{
    private readonly WorkspaceManager _workspaceManager;
    private readonly IFileSystemService _fileSystemService;
    private readonly ILogger<SolutionService> _logger;
    private SolutionInfo? _currentSolution;

    public SolutionInfo? CurrentSolution => _currentSolution;

    public event EventHandler? SolutionLoading;
    public event EventHandler<SolutionOpenedEventArgs>? SolutionOpened;
    public event EventHandler<EventArgs>? SolutionClosed;
    public event EventHandler<ProjectChangedEventArgs>? ProjectChanged;
#pragma warning restore CS0067

    public SolutionService(
        WorkspaceManager workspaceManager,
        IFileSystemService fileSystemService,
        ILogger<SolutionService> logger)
    {
        _workspaceManager = workspaceManager;
        _fileSystemService = fileSystemService;
        _logger = logger;
    }

    public async Task<SolutionInfo> OpenSolutionAsync(string filePath, CancellationToken cancellationToken = default)
    {
        SolutionLoading?.Invoke(this, EventArgs.Empty);

        _logger.LogInformation("Opening solution: {FilePath}", filePath);

        var roslynSolution = await _workspaceManager.OpenSolutionAsync(filePath, cancellationToken);
        var solutionModel = await ParseSolutionFileAsync(filePath, cancellationToken);

        var projects = new List<ProjectInfo>();
        var folders = new List<SolutionFolder>();

        if (solutionModel is not null)
        {
            folders.AddRange(BuildSolutionFolders(solutionModel, roslynSolution));
        }

        foreach (var roslynProject in roslynSolution.Projects)
        {
            if (!IsInFolder(solutionModel, roslynProject.FilePath))
            {
                projects.Add(BuildProjectInfo(roslynProject));
            }
        }

        var buildTypes = solutionModel?.BuildTypes.ToList() ?? ["Debug", "Release"];
        var platforms = solutionModel?.Platforms.ToList() ?? ["Any CPU"];

        _currentSolution = new SolutionInfo(
            filePath,
            Path.GetFileNameWithoutExtension(filePath),
            projects,
            folders,
            buildTypes,
            platforms);

        SolutionOpened?.Invoke(this, new SolutionOpenedEventArgs(_currentSolution));

        return _currentSolution;
    }

    public async Task CloseSolutionAsync(CancellationToken cancellationToken = default)
    {
        await _workspaceManager.CloseSolutionAsync(cancellationToken).ConfigureAwait(false);
        _currentSolution = null;

        SolutionClosed?.Invoke(this, EventArgs.Empty);
    }

    public Task<ProjectInfo?> GetProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var project = FindProjectInSolution(_currentSolution, projectId);
        return Task.FromResult(project);
    }

    public Task<DocumentInfo?> GetDocumentAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (_currentSolution is null) return Task.FromResult<DocumentInfo?>(null);

        var document = FindDocumentInSolution(_currentSolution, filePath);
        return Task.FromResult(document);
    }

    public async Task RemoveProjectFromSolutionAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        if (_currentSolution is null)
            throw new InvalidOperationException("No solution is currently open.");

        var project = FindProjectInSolution(_currentSolution, projectId);
        if (project is null)
            throw new InvalidOperationException($"Project with ID {projectId} not found in solution.");

        _logger.LogInformation("Removing project {ProjectName} from solution", project.Name);

        var solutionFilePath = _currentSolution.FilePath;
        var solutionModel = await ParseSolutionFileAsync(solutionFilePath, cancellationToken);
        if (solutionModel is null)
            throw new InvalidOperationException("Failed to parse solution file.");

        var projectFileName = Path.GetFileName(project.FilePath);
        var solutionProject = solutionModel.SolutionProjects
            .FirstOrDefault(p => p.FilePath?.EndsWith(projectFileName, StringComparison.OrdinalIgnoreCase) == true);

        if (solutionProject is not null)
        {
            solutionModel.RemoveProject(solutionProject);

            var serializer = GetSerializerForFile(solutionFilePath);
            if (serializer is not null)
            {
                await serializer.SaveAsync(solutionFilePath, solutionModel, cancellationToken);
            }
        }

        _currentSolution = RebuildSolutionWithoutProject(_currentSolution, projectId);

        ProjectChanged?.Invoke(this, new ProjectChangedEventArgs(project, ProjectChangeKind.Removed));
    }

    public async Task AddProjectToSolutionAsync(string projectPath, CancellationToken cancellationToken = default)
    {
        if (_currentSolution is null)
            throw new InvalidOperationException("No solution is currently open.");

        if (!File.Exists(projectPath))
            throw new FileNotFoundException($"Project file not found: {projectPath}");

        _logger.LogInformation("Adding project {ProjectPath} to solution", projectPath);

        var solutionFilePath = _currentSolution.FilePath;
        var solutionModel = await ParseSolutionFileAsync(solutionFilePath, cancellationToken);
        if (solutionModel is null)
            throw new InvalidOperationException("Failed to parse solution file.");

        var solutionDir = Path.GetDirectoryName(solutionFilePath)!;
        var relativePath = Path.GetRelativePath(solutionDir, projectPath);

        solutionModel.AddProject(relativePath);

        var serializer = GetSerializerForFile(solutionFilePath);
        if (serializer is not null)
        {
            await serializer.SaveAsync(solutionFilePath, solutionModel, cancellationToken);
        }

        await OpenSolutionAsync(solutionFilePath, cancellationToken);

        var addedProject = FindProjectByPath(_currentSolution, projectPath);
        if (addedProject is not null)
        {
            ProjectChanged?.Invoke(this, new ProjectChangedEventArgs(addedProject, ProjectChangeKind.Added));
        }
    }

    public async Task RenameProjectAsync(Guid projectId, string newName, CancellationToken cancellationToken = default)
    {
        if (_currentSolution is null)
            throw new InvalidOperationException("No solution is currently open.");

        var project = FindProjectInSolution(_currentSolution, projectId);
        if (project is null)
            throw new InvalidOperationException($"Project with ID {projectId} not found in solution.");

        if (string.IsNullOrWhiteSpace(newName))
            throw new ArgumentException("New project name cannot be empty.", nameof(newName));

        var invalidChars = Path.GetInvalidFileNameChars();
        if (newName.IndexOfAny(invalidChars) >= 0)
            throw new ArgumentException("New project name contains invalid characters.", nameof(newName));

        if (project.Name == newName)
            return;

        _logger.LogInformation("Renaming project {OldName} to {NewName}", project.Name, newName);

        var oldProjectDir = Path.GetDirectoryName(project.FilePath)!;
        var oldProjectDirName = Path.GetFileName(oldProjectDir);
        var parentDir = Path.GetDirectoryName(oldProjectDir)!;
        var oldCsprojName = Path.GetFileName(project.FilePath);
        var oldProjectName = Path.GetFileNameWithoutExtension(oldCsprojName);

        // Determine new paths
        var newCsprojName = newName + Path.GetExtension(project.FilePath);
        var shouldRenameDir = string.Equals(oldProjectDirName, oldProjectName, StringComparison.OrdinalIgnoreCase);
        var newProjectDir = shouldRenameDir ? Path.Combine(parentDir, newName) : oldProjectDir;
        var newProjectPath = Path.Combine(newProjectDir, newCsprojName);

        // Check if target directory/file already exists
        if (shouldRenameDir && _fileSystemService.DirectoryExists(newProjectDir))
            throw new InvalidOperationException($"A directory named '{newName}' already exists.");

        if (!shouldRenameDir && _fileSystemService.FileExists(newProjectPath))
            throw new InvalidOperationException($"A project file named '{newCsprojName}' already exists.");

        // Step 1: Update project references in other projects
        await UpdateProjectReferencesAsync(project.FilePath, newProjectPath, cancellationToken);

        // Step 2: Rename directory if it matches the project name
        if (shouldRenameDir)
        {
            _fileSystemService.MoveDirectory(oldProjectDir, newProjectDir);
        }

        // Step 3: Rename the .csproj file
        var tempCsprojPath = Path.Combine(newProjectDir, oldCsprojName);
        if (_fileSystemService.FileExists(tempCsprojPath))
        {
            _fileSystemService.MoveFile(tempCsprojPath, newProjectPath);
        }

        // Step 4: Update the solution file
        await UpdateSolutionFileProjectPathAsync(project.FilePath, newProjectPath, cancellationToken);

        // Step 5: Reload the solution
        var solutionFilePath = _currentSolution.FilePath;
        await OpenSolutionAsync(solutionFilePath, cancellationToken);
    }

    private async Task UpdateProjectReferencesAsync(
        string oldProjectPath,
        string newProjectPath,
        CancellationToken cancellationToken)
    {
        if (_currentSolution is null)
            return;

        var allProjects = GetAllProjects(_currentSolution);
        var oldProjectFileName = Path.GetFileName(oldProjectPath);

        foreach (var proj in allProjects)
        {
            if (string.Equals(proj.FilePath, oldProjectPath, StringComparison.OrdinalIgnoreCase))
                continue;

            if (!_fileSystemService.FileExists(proj.FilePath))
                continue;

            var projContent = await File.ReadAllTextAsync(proj.FilePath, cancellationToken);
            if (!projContent.Contains(oldProjectFileName, StringComparison.OrdinalIgnoreCase))
                continue;

            // Calculate the relative path from this project to the old and new project
            var projDir = Path.GetDirectoryName(proj.FilePath)!;
            var oldRelativePath = Path.GetRelativePath(projDir, oldProjectPath);
            var newRelativePath = Path.GetRelativePath(projDir, newProjectPath);

            // Replace references (handle both forward and backward slashes)
            var updatedContent = projContent
                .Replace(oldRelativePath, newRelativePath, StringComparison.OrdinalIgnoreCase)
                .Replace(oldRelativePath.Replace('\\', '/'), newRelativePath.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);

            if (updatedContent != projContent)
            {
                await File.WriteAllTextAsync(proj.FilePath, updatedContent, cancellationToken);
                _logger.LogDebug("Updated project reference in {ProjectPath}", proj.FilePath);
            }
        }
    }

    private async Task UpdateSolutionFileProjectPathAsync(
        string oldProjectPath,
        string newProjectPath,
        CancellationToken cancellationToken)
    {
        if (_currentSolution is null)
            return;

        var solutionFilePath = _currentSolution.FilePath;
        var solutionDir = Path.GetDirectoryName(solutionFilePath)!;

        var oldRelativePath = Path.GetRelativePath(solutionDir, oldProjectPath);
        var newRelativePath = Path.GetRelativePath(solutionDir, newProjectPath);

        var solutionContent = await File.ReadAllTextAsync(solutionFilePath, cancellationToken);

        // Replace the project path in the solution file
        var updatedContent = solutionContent
            .Replace(oldRelativePath, newRelativePath, StringComparison.OrdinalIgnoreCase)
            .Replace(oldRelativePath.Replace('\\', '/'), newRelativePath.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);

        if (updatedContent != solutionContent)
        {
            await File.WriteAllTextAsync(solutionFilePath, updatedContent, cancellationToken);
            _logger.LogDebug("Updated solution file with new project path");
        }
    }

    private static IEnumerable<ProjectInfo> GetAllProjects(SolutionInfo solution)
    {
        foreach (var project in solution.Projects)
            yield return project;

        foreach (var folder in solution.Folders)
        {
            foreach (var project in GetAllProjectsInFolder(folder))
                yield return project;
        }
    }

    private static IEnumerable<ProjectInfo> GetAllProjectsInFolder(SolutionFolder folder)
    {
        foreach (var project in folder.Projects)
            yield return project;

        foreach (var subFolder in folder.SubFolders)
        {
            foreach (var project in GetAllProjectsInFolder(subFolder))
                yield return project;
        }
    }

    private static ProjectInfo? FindProjectByPath(SolutionInfo? solution, string projectPath)
    {
        if (solution is null) return null;

        var project = solution.Projects.FirstOrDefault(p =>
            string.Equals(p.FilePath, projectPath, StringComparison.OrdinalIgnoreCase));
        if (project is not null) return project;

        foreach (var folder in solution.Folders)
        {
            project = FindProjectByPathInFolder(folder, projectPath);
            if (project is not null) return project;
        }

        return null;
    }

    private static ProjectInfo? FindProjectByPathInFolder(SolutionFolder folder, string projectPath)
    {
        var project = folder.Projects.FirstOrDefault(p =>
            string.Equals(p.FilePath, projectPath, StringComparison.OrdinalIgnoreCase));
        if (project is not null) return project;

        foreach (var subFolder in folder.SubFolders)
        {
            project = FindProjectByPathInFolder(subFolder, projectPath);
            if (project is not null) return project;
        }

        return null;
    }

    private static ISolutionSerializer? GetSerializerForFile(string filePath)
    {
        return Path.GetExtension(filePath).ToLowerInvariant() switch
        {
            ".sln" => SolutionSerializers.SlnFileV12,
            ".slnx" => SolutionSerializers.SlnXml,
            _ => null
        };
    }

    private static SolutionInfo RebuildSolutionWithoutProject(SolutionInfo solution, Guid projectId)
    {
        var projects = solution.Projects.Where(p => p.Id != projectId).ToList();
        var folders = solution.Folders.Select(f => RebuildFolderWithoutProject(f, projectId)).ToList();

        return new SolutionInfo(solution.FilePath, solution.Name, projects, folders, solution.BuildTypes, solution.Platforms);
    }

    private static SolutionFolder RebuildFolderWithoutProject(SolutionFolder folder, Guid projectId)
    {
        var projects = folder.Projects.Where(p => p.Id != projectId).ToList();
        var subFolders = folder.SubFolders.Select(f => RebuildFolderWithoutProject(f, projectId)).ToList();

        return new SolutionFolder(folder.Name, projects, subFolders);
    }

    private static async Task<SolutionModel?> ParseSolutionFileAsync(string filePath, CancellationToken cancellationToken)
    {
        try
        {
            ISolutionSerializer? serializer = Path.GetExtension(filePath).ToLowerInvariant() switch
            {
                ".sln" => SolutionSerializers.SlnFileV12,
                ".slnx" => SolutionSerializers.SlnXml,
                _ => null
            };

            if (serializer is null) return null;

            return await serializer.OpenAsync(filePath, cancellationToken);
        }
        catch
        {
            return null;
        }
    }

    private static IEnumerable<SolutionFolder> BuildSolutionFolders(
        SolutionModel solutionModel,
        Microsoft.CodeAnalysis.Solution roslynSolution)
    {
        var result = new List<SolutionFolder>();

        foreach (var folder in solutionModel.SolutionFolders ?? [])
        {
            var subFolders = new List<SolutionFolder>();
            var projects = new List<ProjectInfo>();

            foreach (var item in folder.Files ?? [])
            {
                var roslynProject = roslynSolution.Projects
                    .FirstOrDefault(p => p.FilePath?.EndsWith(item, StringComparison.OrdinalIgnoreCase) == true);

                if (roslynProject is not null)
                {
                    projects.Add(BuildProjectInfo(roslynProject));
                }
            }

            result.Add(new SolutionFolder(folder.Path ?? "Unknown", projects, subFolders));
        }

        return result;
    }

    private static bool IsInFolder(SolutionModel? solutionModel, string? projectPath)
    {
        if (solutionModel is null || projectPath is null) return false;

        return solutionModel.SolutionFolders?
            .SelectMany(f => f.Files ?? [])
            .Any(f => projectPath.EndsWith(f, StringComparison.OrdinalIgnoreCase)) == true;
    }

    private static ProjectInfo BuildProjectInfo(Microsoft.CodeAnalysis.Project roslynProject)
    {
        var roslynDocuments = roslynProject.Documents
            .Concat(roslynProject.AdditionalDocuments)
            .Select(d => new DocumentInfo(
                d.FilePath ?? string.Empty,
                d.Name,
                GetDocumentKind(d.FilePath ?? string.Empty),
                d.Folders.ToList()))
            .ToList();

        // Scan file system for files not tracked by Roslyn
        var documents = AddUntrackedFiles(roslynDocuments, roslynProject.FilePath);

        var projectRefs = roslynProject.ProjectReferences
            .Select(r => new ProjectReference(r.ProjectId.Id, roslynProject.Solution.GetProject(r.ProjectId)?.Name ?? "Unknown"))
            .ToList();

        var packageRefs = roslynProject.MetadataReferences
            .OfType<Microsoft.CodeAnalysis.PortableExecutableReference>()
            .Where(r => r.FilePath?.Contains("nuget", StringComparison.OrdinalIgnoreCase) == true)
            .Select(r => new PackageReference(
                Path.GetFileNameWithoutExtension(r.FilePath ?? "Unknown"),
                "Unknown"))
            .ToList();

        return new ProjectInfo(
            roslynProject.Id.Id,
            roslynProject.Name,
            roslynProject.FilePath ?? string.Empty,
            GetProjectKind(roslynProject),
            documents,
            projectRefs,
            packageRefs);
    }

    private static ProjectKind GetProjectKind(Microsoft.CodeAnalysis.Project project)
    {
        var outputKind = project.CompilationOptions?.OutputKind;
        return outputKind switch
        {
            Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary => ProjectKind.ClassLibrary,
            Microsoft.CodeAnalysis.OutputKind.ConsoleApplication => ProjectKind.Console,
            Microsoft.CodeAnalysis.OutputKind.WindowsApplication => ProjectKind.WinExe,
            _ => ProjectKind.Unknown
        };
    }

    private static DocumentKind GetDocumentKind(string filePath)
    {
        var extension = Path.GetExtension(filePath).ToLowerInvariant();
        return extension switch
        {
            ".cs" => DocumentKind.CSharp,
            ".razor" or ".cshtml" => DocumentKind.Razor,
            ".xaml" or ".axaml" => DocumentKind.Xaml,
            ".json" => DocumentKind.Json,
            ".xml" or ".csproj" or ".props" or ".targets" => DocumentKind.Xml,
            ".md" or ".markdown" => DocumentKind.Markdown,
            _ => DocumentKind.Text
        };
    }

    private static List<DocumentInfo> AddUntrackedFiles(List<DocumentInfo> roslynDocuments, string? projectFilePath)
    {
        if (string.IsNullOrEmpty(projectFilePath))
            return roslynDocuments;

        var projectDir = Path.GetDirectoryName(projectFilePath);
        if (string.IsNullOrEmpty(projectDir) || !Directory.Exists(projectDir))
            return roslynDocuments;

        var trackedPaths = new HashSet<string>(
            roslynDocuments.Select(d => d.FilePath),
            StringComparer.OrdinalIgnoreCase);

        var excludedDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "bin", "obj", ".git", ".vs", ".idea", "node_modules"
        };

        var result = new List<DocumentInfo>(roslynDocuments);

        foreach (var filePath in Directory.EnumerateFiles(projectDir, "*", SearchOption.AllDirectories))
        {
            // Skip if already tracked by Roslyn
            if (trackedPaths.Contains(filePath))
                continue;

            // Skip files in excluded directories
            var relativePath = Path.GetRelativePath(projectDir, filePath);
            var pathParts = relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (pathParts.Any(part => excludedDirs.Contains(part)))
                continue;

            // Skip the project file itself
            if (string.Equals(filePath, projectFilePath, StringComparison.OrdinalIgnoreCase))
                continue;

            // Compute folders (relative path segments excluding the file name)
            var folders = pathParts.Length > 1
                ? pathParts.Take(pathParts.Length - 1).ToList()
                : new List<string>();

            result.Add(new DocumentInfo(
                filePath,
                Path.GetFileName(filePath),
                GetDocumentKind(filePath),
                folders));
        }

        return result;
    }

    private static ProjectInfo? FindProjectInSolution(SolutionInfo? solution, Guid projectId)
    {
        if (solution is null) return null;

        var project = solution.Projects.FirstOrDefault(p => p.Id == projectId);
        if (project is not null) return project;

        foreach (var folder in solution.Folders)
        {
            project = FindProjectInFolder(folder, projectId);
            if (project is not null) return project;
        }

        return null;
    }

    private static ProjectInfo? FindProjectInFolder(SolutionFolder folder, Guid projectId)
    {
        var project = folder.Projects.FirstOrDefault(p => p.Id == projectId);
        if (project is not null) return project;

        foreach (var subFolder in folder.SubFolders)
        {
            project = FindProjectInFolder(subFolder, projectId);
            if (project is not null) return project;
        }

        return null;
    }

    private static DocumentInfo? FindDocumentInSolution(SolutionInfo solution, string filePath)
    {
        foreach (var project in solution.Projects)
        {
            var doc = project.Documents.FirstOrDefault(d =>
                string.Equals(d.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
            if (doc is not null) return doc;
        }

        foreach (var folder in solution.Folders)
        {
            var doc = FindDocumentInFolder(folder, filePath);
            if (doc is not null) return doc;
        }

        return null;
    }

    private static DocumentInfo? FindDocumentInFolder(SolutionFolder folder, string filePath)
    {
        foreach (var project in folder.Projects)
        {
            var doc = project.Documents.FirstOrDefault(d =>
                string.Equals(d.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
            if (doc is not null) return doc;
        }

        foreach (var subFolder in folder.SubFolders)
        {
            var doc = FindDocumentInFolder(subFolder, filePath);
            if (doc is not null) return doc;
        }

        return null;
    }
}
