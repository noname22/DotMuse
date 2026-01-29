using System.IO.Abstractions;
using AwesomeAssertions;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Infrastructure.Workspace;
using DotPilot.Tests.Common;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.Extensions.Logging;
using Moq;
using RoslynProjectInfo = Microsoft.CodeAnalysis.ProjectInfo;

namespace DotPilot.Infrastructure.Workspace.Tests;

public sealed class SolutionServiceTests
{
    private readonly Mock<IWorkspaceManager> _workspaceManager = new();
    private readonly Mock<IFileSystem> _fileSystem = new();
    private readonly Mock<IFile> _file = new();
    private readonly Mock<IDirectory> _directory = new();
    private readonly TestMessenger _messenger = new();
    private readonly Mock<ILogger<SolutionService>> _logger = new();
    private readonly SolutionService _sut;

    public SolutionServiceTests()
    {
        _fileSystem.Setup(fs => fs.File).Returns(_file.Object);
        _fileSystem.Setup(fs => fs.Directory).Returns(_directory.Object);

        _sut = new SolutionService(
            _workspaceManager.Object,
            _fileSystem.Object,
            _messenger,
            _logger.Object);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Workspace is retained by the Solution")]
    private static Solution CreateTestSolution(params (string name, string filePath)[] projects)
    {
        var host = MefHostServices.Create(MefHostServices.DefaultAssemblies);
        var workspace = new AdhocWorkspace(host);
        var solution = workspace.CurrentSolution;

        foreach (var (name, filePath) in projects)
        {
            var projectId = ProjectId.CreateNewId();
            var projectInfo = RoslynProjectInfo.Create(projectId, VersionStamp.Default, name, name, LanguageNames.CSharp)
                .WithFilePath(filePath);
            solution = solution.AddProject(projectInfo);
        }

        return solution;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Workspace is retained by the Solution")]
    private static Solution CreateTestSolutionWithDocument(
        string projectName,
        string projectFilePath,
        string documentFilePath,
        string documentName)
    {
        var host = MefHostServices.Create(MefHostServices.DefaultAssemblies);
        var workspace = new AdhocWorkspace(host);
        var solution = workspace.CurrentSolution;

        var projectId = ProjectId.CreateNewId();
        var projectInfo = RoslynProjectInfo.Create(projectId, VersionStamp.Default, projectName, projectName, LanguageNames.CSharp)
            .WithFilePath(projectFilePath);
        solution = solution.AddProject(projectInfo);

        var documentId = DocumentId.CreateNewId(projectId);
        solution = solution.AddDocument(documentId, documentName, string.Empty, filePath: documentFilePath);

        return solution;
    }

    #region Initial State

    [Test]
    public void CurrentSolution_IsNull_Initially()
    {
        // Assert
        _sut.CurrentSolution.Should().BeNull();
    }

    #endregion

    #region OpenSolutionAsync

    [Test]
    public async Task OpenSolutionAsync_SendsSolutionLoadingMessage()
    {
        // Arrange
        var loadingMessageReceived = false;
        _messenger.Register<SolutionLoadingMessage>(this, _ => loadingMessageReceived = true);

        var roslynSolution = CreateTestSolution();
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);

        // Act
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        // Assert
        loadingMessageReceived.Should().BeTrue();
    }

    [Test]
    public async Task OpenSolutionAsync_CallsWorkspaceManagerOpenSolution()
    {
        // Arrange
        var roslynSolution = CreateTestSolution();
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);

        const string solutionPath = "/path/to/Test.slnx";

        // Act
        await _sut.OpenSolutionAsync(solutionPath);

        // Assert
        _workspaceManager.Verify(wm => wm.OpenSolutionAsync(solutionPath, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task OpenSolutionAsync_SetsSolutionNameFromFileName()
    {
        // Arrange
        var roslynSolution = CreateTestSolution();
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);

        // Act
        var result = await _sut.OpenSolutionAsync("/path/to/MySolution.slnx");

        // Assert
        result.Name.Should().Be("MySolution");
    }

    [Test]
    public async Task OpenSolutionAsync_SendsSolutionLoadedMessage_WithSolutionInfo()
    {
        // Arrange
        SolutionLoadedMessage? receivedMessage = null;
        _messenger.Register<SolutionLoadedMessage>(this, msg => receivedMessage = msg);

        var roslynSolution = CreateTestSolution();
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);

        // Act
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        // Assert
        receivedMessage.Should().NotBeNull();
        receivedMessage!.Solution.Should().NotBeNull();
        receivedMessage.Solution.FilePath.Should().Be("/path/to/Test.slnx");
    }

    [Test]
    public async Task OpenSolutionAsync_ReturnsPopulatedSolutionInfo()
    {
        // Arrange
        var roslynSolution = CreateTestSolution(
            ("Project1", "/path/to/Project1/Project1.csproj"),
            ("Project2", "/path/to/Project2/Project2.csproj"));
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);

        // Act
        var result = await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        // Assert
        result.Should().NotBeNull();
        result.FilePath.Should().Be("/path/to/Test.slnx");
        result.Name.Should().Be("Test");
        result.Projects.Should().HaveCount(2);
        result.Projects.Should().Contain(p => p.Name == "Project1");
        result.Projects.Should().Contain(p => p.Name == "Project2");
    }

    [Test]
    public async Task OpenSolutionAsync_SetsCurrentSolution()
    {
        // Arrange
        var roslynSolution = CreateTestSolution();
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);

        // Act
        var result = await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        // Assert
        _sut.CurrentSolution.Should().BeSameAs(result);
    }

    #endregion

    #region CloseSolutionAsync

    [Test]
    public async Task CloseSolutionAsync_CallsWorkspaceManagerCloseSolution()
    {
        // Arrange
        var roslynSolution = CreateTestSolution();
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        // Act
        await _sut.CloseSolutionAsync();

        // Assert
        _workspaceManager.Verify(wm => wm.CloseSolutionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task CloseSolutionAsync_SetsCurrentSolutionToNull()
    {
        // Arrange
        var roslynSolution = CreateTestSolution();
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        // Act
        await _sut.CloseSolutionAsync();

        // Assert
        _sut.CurrentSolution.Should().BeNull();
    }

    [Test]
    public async Task CloseSolutionAsync_SendsSolutionClosedMessage()
    {
        // Arrange
        var closedMessageReceived = false;
        _messenger.Register<SolutionClosedMessage>(this, _ => closedMessageReceived = true);

        var roslynSolution = CreateTestSolution();
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        // Act
        await _sut.CloseSolutionAsync();

        // Assert
        closedMessageReceived.Should().BeTrue();
    }

    #endregion

    #region GetProjectAsync

    [Test]
    public async Task GetProjectAsync_ReturnsNull_WhenNoSolutionOpen()
    {
        // Act
        var result = await _sut.GetProjectAsync(Guid.NewGuid());

        // Assert
        result.Should().BeNull();
    }

    [Test]
    public async Task GetProjectAsync_ReturnsNull_WhenProjectNotFound()
    {
        // Arrange
        var roslynSolution = CreateTestSolution(("Project1", "/path/to/Project1/Project1.csproj"));
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        // Act
        var result = await _sut.GetProjectAsync(Guid.NewGuid());

        // Assert
        result.Should().BeNull();
    }

    [Test]
    public async Task GetProjectAsync_ReturnsProject_WhenFoundInRootProjects()
    {
        // Arrange
        var roslynSolution = CreateTestSolution(("Project1", "/path/to/Project1/Project1.csproj"));
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        var projectId = _sut.CurrentSolution!.Projects[0].Id;

        // Act
        var result = await _sut.GetProjectAsync(projectId);

        // Assert
        result.Should().NotBeNull();
        result!.Name.Should().Be("Project1");
    }

    #endregion

    #region GetDocumentAsync

    [Test]
    public async Task GetDocumentAsync_ReturnsNull_WhenNoSolutionOpen()
    {
        // Act
        var result = await _sut.GetDocumentAsync("/path/to/file.cs");

        // Assert
        result.Should().BeNull();
    }

    [Test]
    public async Task GetDocumentAsync_ReturnsNull_WhenDocumentNotFound()
    {
        // Arrange
        var roslynSolution = CreateTestSolutionWithDocument(
            "Project1",
            "/path/to/Project1/Project1.csproj",
            "/path/to/Project1/Class1.cs",
            "Class1.cs");
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        // Act
        var result = await _sut.GetDocumentAsync("/path/to/Project1/NonExistent.cs");

        // Assert
        result.Should().BeNull();
    }

    [Test]
    public async Task GetDocumentAsync_ReturnsDocument_WhenFound()
    {
        // Arrange
        var roslynSolution = CreateTestSolutionWithDocument(
            "Project1",
            "/path/to/Project1/Project1.csproj",
            "/path/to/Project1/Class1.cs",
            "Class1.cs");
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        // Act
        var result = await _sut.GetDocumentAsync("/path/to/Project1/Class1.cs");

        // Assert
        result.Should().NotBeNull();
        result!.Name.Should().Be("Class1.cs");
    }

    [Test]
    public async Task GetDocumentAsync_IsCaseInsensitive()
    {
        // Arrange
        var roslynSolution = CreateTestSolutionWithDocument(
            "Project1",
            "/path/to/Project1/Project1.csproj",
            "/path/to/Project1/Class1.cs",
            "Class1.cs");
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        // Act
        var result = await _sut.GetDocumentAsync("/PATH/TO/PROJECT1/CLASS1.CS");

        // Assert
        result.Should().NotBeNull();
        result!.Name.Should().Be("Class1.cs");
    }

    #endregion

    #region RemoveProjectFromSolutionAsync

    [Test]
    public async Task RemoveProjectFromSolutionAsync_ThrowsInvalidOperationException_WhenNoSolutionOpen()
    {
        // Act
        var act = () => _sut.RemoveProjectFromSolutionAsync(Guid.NewGuid());

        // Assert
        await act.Should().ThrowExactlyAsync<InvalidOperationException>()
            .WithMessage("No solution is currently open.");
    }

    [Test]
    public async Task RemoveProjectFromSolutionAsync_ThrowsInvalidOperationException_WhenProjectNotFound()
    {
        // Arrange
        var roslynSolution = CreateTestSolution(("Project1", "/path/to/Project1/Project1.csproj"));
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        var nonExistentId = Guid.NewGuid();

        // Act
        var act = () => _sut.RemoveProjectFromSolutionAsync(nonExistentId);

        // Assert
        await act.Should().ThrowExactlyAsync<InvalidOperationException>()
            .WithMessage($"Project with ID {nonExistentId} not found in solution.");
    }

    #endregion

    #region AddProjectToSolutionAsync

    [Test]
    public async Task AddProjectToSolutionAsync_ThrowsInvalidOperationException_WhenNoSolutionOpen()
    {
        // Act
        var act = () => _sut.AddProjectToSolutionAsync("/path/to/NewProject.csproj");

        // Assert
        await act.Should().ThrowExactlyAsync<InvalidOperationException>()
            .WithMessage("No solution is currently open.");
    }

    [Test]
    public async Task AddProjectToSolutionAsync_ThrowsFileNotFoundException_WhenProjectFileNotFound()
    {
        // Arrange
        var roslynSolution = CreateTestSolution();
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        _file.Setup(f => f.Exists("/path/to/NewProject.csproj")).Returns(false);

        // Act
        var act = () => _sut.AddProjectToSolutionAsync("/path/to/NewProject.csproj");

        // Assert
        await act.Should().ThrowExactlyAsync<FileNotFoundException>()
            .WithMessage("Project file not found: /path/to/NewProject.csproj");
    }

    #endregion

    #region RenameProjectAsync

    [Test]
    public async Task RenameProjectAsync_ThrowsInvalidOperationException_WhenNoSolutionOpen()
    {
        // Act
        var act = () => _sut.RenameProjectAsync(Guid.NewGuid(), "NewName");

        // Assert
        await act.Should().ThrowExactlyAsync<InvalidOperationException>()
            .WithMessage("No solution is currently open.");
    }

    [Test]
    public async Task RenameProjectAsync_ThrowsInvalidOperationException_WhenProjectNotFound()
    {
        // Arrange
        var roslynSolution = CreateTestSolution(("Project1", "/path/to/Project1/Project1.csproj"));
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        var nonExistentId = Guid.NewGuid();

        // Act
        var act = () => _sut.RenameProjectAsync(nonExistentId, "NewName");

        // Assert
        await act.Should().ThrowExactlyAsync<InvalidOperationException>()
            .WithMessage($"Project with ID {nonExistentId} not found in solution.");
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments(null)]
    public async Task RenameProjectAsync_ThrowsArgumentException_WhenNewNameIsEmpty(string? newName)
    {
        // Arrange
        var roslynSolution = CreateTestSolution(("Project1", "/path/to/Project1/Project1.csproj"));
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        var projectId = _sut.CurrentSolution!.Projects[0].Id;

        // Act
        var act = () => _sut.RenameProjectAsync(projectId, newName!);

        // Assert
        await act.Should().ThrowExactlyAsync<ArgumentException>()
            .WithMessage("New project name cannot be empty.*");
    }

    [Test]
    public async Task RenameProjectAsync_ThrowsArgumentException_WhenNewNameHasInvalidChars()
    {
        // Arrange
        var roslynSolution = CreateTestSolution(("Project1", "/path/to/Project1/Project1.csproj"));
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        var projectId = _sut.CurrentSolution!.Projects[0].Id;

        // Act
        var act = () => _sut.RenameProjectAsync(projectId, "Invalid/Name");

        // Assert
        await act.Should().ThrowExactlyAsync<ArgumentException>()
            .WithMessage("New project name contains invalid characters.*");
    }

    [Test]
    public async Task RenameProjectAsync_DoesNothing_WhenNewNameMatchesCurrentName()
    {
        // Arrange
        var roslynSolution = CreateTestSolution(("Project1", "/path/to/Project1/Project1.csproj"));
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        var projectId = _sut.CurrentSolution!.Projects[0].Id;

        // Act
        await _sut.RenameProjectAsync(projectId, "Project1");

        // Assert
        _file.Verify(f => f.Move(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        _directory.Verify(d => d.Move(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Test]
    public async Task RenameProjectAsync_ThrowsInvalidOperationException_WhenTargetDirectoryExists()
    {
        // Arrange
        var roslynSolution = CreateTestSolution(("Project1", "/path/to/Project1/Project1.csproj"));
        _workspaceManager.Setup(wm => wm.OpenSolutionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(roslynSolution);
        await _sut.OpenSolutionAsync("/path/to/Test.slnx");

        var projectId = _sut.CurrentSolution!.Projects[0].Id;

        _directory.Setup(d => d.Exists("/path/to/NewProject")).Returns(true);

        // Act
        var act = () => _sut.RenameProjectAsync(projectId, "NewProject");

        // Assert
        await act.Should().ThrowExactlyAsync<InvalidOperationException>()
            .WithMessage("A directory named 'NewProject' already exists.");
    }

    #endregion
}
