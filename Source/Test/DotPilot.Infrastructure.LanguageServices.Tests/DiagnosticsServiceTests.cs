using System.Reflection;
using AwesomeAssertions;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Infrastructure.Workspace;
using DotPilot.Tests.Common;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Extensions.Logging;
using Moq;
using DiagnosticSeverity = DotPilot.Abstractions.Models.DiagnosticSeverity;

namespace DotPilot.Infrastructure.LanguageServices.Tests;

public sealed class DiagnosticsServiceTests : IDisposable
{
    private readonly WorkspaceManager _workspaceManager;
    private readonly Mock<IDocumentService> _documentService;
    private readonly TestMessenger _messenger;
    private readonly DiagnosticsService _sut;
    private AdhocWorkspace? _adhocWorkspace;

    private const string TestDocumentPath = "/test/TestFile.cs";

    public DiagnosticsServiceTests()
    {
        _workspaceManager = new WorkspaceManager(Mock.Of<ILogger<WorkspaceManager>>());
        _documentService = new Mock<IDocumentService>();
        _documentService.Setup(d => d.OpenDocuments).Returns([]);
        _messenger = new TestMessenger();
        _sut = new DiagnosticsService(
            _workspaceManager,
            _documentService.Object,
            _messenger,
            Mock.Of<ILogger<DiagnosticsService>>());
    }

    public void Dispose()
    {
        _sut.Dispose();
        _adhocWorkspace?.Dispose();
        _workspaceManager.Dispose();
    }

    private void SetupWorkspace(string sourceCode, string filePath = TestDocumentPath)
    {
        var host = MefHostServices.Create(MefHostServices.DefaultAssemblies);
        _adhocWorkspace = new AdhocWorkspace(host);

        var projectId = ProjectId.CreateNewId();
        var projectInfo = Microsoft.CodeAnalysis.ProjectInfo.Create(
            projectId,
            VersionStamp.Create(),
            "TestProject",
            "TestProject",
            LanguageNames.CSharp)
            .WithMetadataReferences(GetMetadataReferences())
            .WithCompilationOptions(new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary));

        _adhocWorkspace.AddProject(projectInfo);

        var documentInfo = Microsoft.CodeAnalysis.DocumentInfo.Create(
            DocumentId.CreateNewId(projectId),
            Path.GetFileName(filePath),
            filePath: filePath,
            loader: TextLoader.From(TextAndVersion.Create(SourceText.From(sourceCode), VersionStamp.Create())));

        _adhocWorkspace.AddDocument(documentInfo);

        typeof(WorkspaceManager)
            .GetField("_solution", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(_workspaceManager, _adhocWorkspace.CurrentSolution);
    }

    private void SetupWorkspaceWithMultipleProjects(params (string code, string path)[] documents)
    {
        var host = MefHostServices.Create(MefHostServices.DefaultAssemblies);
        _adhocWorkspace = new AdhocWorkspace(host);

        foreach (var (code, path) in documents)
        {
            var projectId = ProjectId.CreateNewId();
            var projectInfo = Microsoft.CodeAnalysis.ProjectInfo.Create(
                projectId,
                VersionStamp.Create(),
                $"TestProject_{Path.GetFileNameWithoutExtension(path)}",
                $"TestProject_{Path.GetFileNameWithoutExtension(path)}",
                LanguageNames.CSharp)
                .WithMetadataReferences(GetMetadataReferences())
                .WithCompilationOptions(new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(
                    OutputKind.DynamicallyLinkedLibrary));

            _adhocWorkspace.AddProject(projectInfo);

            var documentInfo = Microsoft.CodeAnalysis.DocumentInfo.Create(
                DocumentId.CreateNewId(projectId),
                Path.GetFileName(path),
                filePath: path,
                loader: TextLoader.From(TextAndVersion.Create(SourceText.From(code), VersionStamp.Create())));

            _adhocWorkspace.AddDocument(documentInfo);
        }

        typeof(WorkspaceManager)
            .GetField("_solution", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(_workspaceManager, _adhocWorkspace.CurrentSolution);
    }

    private static IEnumerable<MetadataReference> GetMetadataReferences()
    {
        var runtimeDirectory = System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory();

        yield return MetadataReference.CreateFromFile(typeof(object).Assembly.Location);
        yield return MetadataReference.CreateFromFile(typeof(Console).Assembly.Location);
        yield return MetadataReference.CreateFromFile(typeof(System.Text.StringBuilder).Assembly.Location);
        yield return MetadataReference.CreateFromFile(typeof(System.Linq.Enumerable).Assembly.Location);
        yield return MetadataReference.CreateFromFile(typeof(System.Collections.Generic.List<>).Assembly.Location);
        yield return MetadataReference.CreateFromFile(Path.Combine(runtimeDirectory, "System.Runtime.dll"));
    }

    private void SimulateBuildStarted()
    {
        _messenger.Send(new BuildStartedMessage("/test/project.csproj", "build"));
    }

    private void SimulateBuildCompleted(params DiagnosticInfo[] diagnostics)
    {
        var result = new BuildResult(
            Success: diagnostics.Length == 0 || diagnostics.All(d => d.Severity != DiagnosticSeverity.Error),
            Diagnostics: diagnostics,
            Duration: TimeSpan.FromSeconds(1),
            Output: "Build output");
        _messenger.Send(new BuildCompletedMessage(result, "build"));
    }

    private static DiagnosticInfo CreateBuildDiagnostic(
        string id = "CS0001",
        string message = "Test error",
        DiagnosticSeverity severity = DiagnosticSeverity.Error,
        string filePath = TestDocumentPath,
        bool visible = true)
    {
        return new DiagnosticInfo(
            id,
            message,
            severity,
            filePath,
            StartLine: 1,
            StartColumn: 1,
            EndLine: 1,
            EndColumn: 10,
            ProjectName: "TestProject",
            OriginalLine: $"{filePath}(1,1): error {id}: {message}",
            Source: DiagnosticSource.Build,
            Visible: visible);
    }

    #region GetDiagnosticsAsync

    [Test]
    public async Task GetDiagnosticsAsync_ReturnsEmpty_WhenDocumentNotFound()
    {
        // Arrange
        SetupWorkspace("class Test { }");

        // Act
        var result = await _sut.GetDiagnosticsAsync("/nonexistent/path.cs");

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task GetDiagnosticsAsync_ReturnsEmpty_WhenNoErrors()
    {
        // Arrange
        const string code = """
            class Test { void M() { System.Console.WriteLine("ok"); } }
            """;
        SetupWorkspace(code);

        // Act
        var result = await _sut.GetDiagnosticsAsync(TestDocumentPath);

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task GetDiagnosticsAsync_ReturnsDiagnostics_WhenCodeHasErrors()
    {
        // Arrange
        const string code = """
            class Test { void M() { UndefinedType x; } }
            """;
        SetupWorkspace(code);

        // Act
        var result = await _sut.GetDiagnosticsAsync(TestDocumentPath);

        // Assert
        result.Should().NotBeEmpty();
        result.Should().Contain(d => d.Id == "CS0246"); // The type or namespace name 'UndefinedType' could not be found
    }

    [Test]
    public async Task GetDiagnosticsAsync_ReturnsDiagnostics_WhenCodeHasWarnings()
    {
        // Arrange
        const string code = """
            #pragma warning disable CS8321
            class Test { void M() { int unused = 42; } }
            """;
        SetupWorkspace(code);

        // Act
        var result = await _sut.GetDiagnosticsAsync(TestDocumentPath);

        // Assert
        result.Should().NotBeEmpty();
        result.Should().Contain(d => d.Id == "CS0219"); // The variable 'unused' is assigned but its value is never used
    }

    [Test]
    [Arguments(DiagnosticSeverity.Error, "CS0246")]
    [Arguments(DiagnosticSeverity.Warning, "CS0219")]
    public async Task GetDiagnosticsAsync_MapsCorrectSeverity(DiagnosticSeverity expectedSeverity, string diagnosticId)
    {
        // Arrange
        var code = expectedSeverity == DiagnosticSeverity.Error
            ? "class Test { void M() { UndefinedType x; } }"
            : "#pragma warning disable CS8321\nclass Test { void M() { int unused = 42; } }";
        SetupWorkspace(code);

        // Act
        var result = await _sut.GetDiagnosticsAsync(TestDocumentPath);

        // Assert
        var diagnostic = result.FirstOrDefault(d => d.Id == diagnosticId);
        diagnostic.Should().NotBeNull();
        diagnostic!.Severity.Should().Be(expectedSeverity);
    }

    [Test]
    public async Task GetDiagnosticsAsync_SetsCorrectLocation()
    {
        // Arrange
        const string code = """
            class Test
            {
                void M() { UndefinedType x; }
            }
            """;
        SetupWorkspace(code);

        // Act
        var result = await _sut.GetDiagnosticsAsync(TestDocumentPath);

        // Assert
        var diagnostic = result.FirstOrDefault(d => d.Id == "CS0246");
        diagnostic.Should().NotBeNull();
        diagnostic!.StartLine.Should().Be(3);
        diagnostic.StartColumn.Should().BeGreaterThan(0);
        diagnostic.EndLine.Should().Be(3);
        diagnostic.EndColumn.Should().BeGreaterThan(diagnostic.StartColumn);
    }

    [Test]
    public async Task GetDiagnosticsAsync_SetsSourceToLiveAnalysis()
    {
        // Arrange
        const string code = """
            class Test { void M() { UndefinedType x; } }
            """;
        SetupWorkspace(code);

        // Act
        var result = await _sut.GetDiagnosticsAsync(TestDocumentPath);

        // Assert
        result.Should().AllSatisfy(d => d.Source.Should().Be(DiagnosticSource.LiveAnalysis));
    }

    [Test]
    public async Task GetDiagnosticsAsync_SetsFilePath()
    {
        // Arrange
        const string code = """
            class Test { void M() { UndefinedType x; } }
            """;
        SetupWorkspace(code);

        // Act
        var result = await _sut.GetDiagnosticsAsync(TestDocumentPath);

        // Assert
        result.Should().AllSatisfy(d => d.FilePath.Should().Be(TestDocumentPath));
    }

    #endregion

    #region GetAllDiagnosticsAsync

    [Test]
    public async Task GetAllDiagnosticsAsync_ReturnsEmpty_WhenNoSolution()
    {
        // Arrange - no workspace set up

        // Act
        var result = await _sut.GetAllDiagnosticsAsync();

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task GetAllDiagnosticsAsync_ReturnsDiagnostics_FromAllProjects()
    {
        // Arrange
        SetupWorkspaceWithMultipleProjects(
            ("class Test1 { void M() { UndefinedType1 x; } }", "/test/File1.cs"),
            ("class Test2 { void M() { UndefinedType2 y; } }", "/test/File2.cs"));

        // Act
        var result = await _sut.GetAllDiagnosticsAsync();

        // Assert
        result.Should().HaveCountGreaterThanOrEqualTo(2);
        result.Should().Contain(d => d.FilePath == "/test/File1.cs");
        result.Should().Contain(d => d.FilePath == "/test/File2.cs");
    }

    [Test]
    public async Task GetAllDiagnosticsAsync_SendsDiagnosticsChangedMessage()
    {
        // Arrange
        SetupWorkspace("class Test { void M() { UndefinedType x; } }");
        DiagnosticsChangedMessage? receivedMessage = null;
        _messenger.Register<DiagnosticsChangedMessage>(this, msg => receivedMessage = msg);

        // Act
        await _sut.GetAllDiagnosticsAsync();

        // Assert
        receivedMessage.Should().NotBeNull();
        receivedMessage!.FilePath.Should().BeNull();
    }

    [Test]
    public async Task GetAllDiagnosticsAsync_AssignsSequenceNumbers()
    {
        // Arrange
        SetupWorkspaceWithMultipleProjects(
            ("class Test1 { void M() { UndefinedType1 x; } }", "/test/File1.cs"),
            ("class Test2 { void M() { UndefinedType2 y; } }", "/test/File2.cs"));

        // Act
        var result = await _sut.GetAllDiagnosticsAsync();

        // Assert
        var sequenceNumbers = result.Select(d => d.SequenceNumber).ToList();
        sequenceNumbers.Should().OnlyHaveUniqueItems();
    }

    #endregion

    #region GetDiagnosticsForFile

    [Test]
    public void GetDiagnosticsForFile_ReturnsEmpty_WhenNoDiagnostics()
    {
        // Arrange - no diagnostics added

        // Act
        var result = _sut.GetDiagnosticsForFile(TestDocumentPath);

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task GetDiagnosticsForFile_ReturnsDiagnostics_WhenExist()
    {
        // Arrange
        SetupWorkspace("class Test { void M() { UndefinedType x; } }");
        await _sut.GetAllDiagnosticsAsync();

        // Act
        var result = _sut.GetDiagnosticsForFile(TestDocumentPath);

        // Assert
        result.Should().NotBeEmpty();
    }

    [Test]
    public void GetDiagnosticsForFile_FiltersInvisibleDiagnostics()
    {
        // Arrange
        var visibleDiagnostic = CreateBuildDiagnostic(id: "CS0001", visible: true);
        var invisibleDiagnostic = CreateBuildDiagnostic(id: "CS0002", visible: false);
        SimulateBuildStarted();
        SimulateBuildCompleted(visibleDiagnostic, invisibleDiagnostic);

        // Act
        var result = _sut.GetDiagnosticsForFile(TestDocumentPath);

        // Assert
        result.Should().Contain(d => d.Id == "CS0001");
        result.Should().NotContain(d => d.Id == "CS0002");
    }

    #endregion

    #region CurrentDiagnostics

    [Test]
    public void CurrentDiagnostics_ReturnsOnlyVisibleDiagnostics()
    {
        // Arrange
        var visibleDiagnostic = CreateBuildDiagnostic(id: "CS0001", visible: true);
        var invisibleDiagnostic = CreateBuildDiagnostic(id: "CS0002", visible: false);
        SimulateBuildStarted();
        SimulateBuildCompleted(visibleDiagnostic, invisibleDiagnostic);

        // Act
        var result = _sut.CurrentDiagnostics;

        // Assert
        result.Should().Contain(d => d.Id == "CS0001");
        result.Should().NotContain(d => d.Id == "CS0002");
    }

    #endregion

    #region Build Message Handling

    [Test]
    public void OnBuildStarted_SetsIsBuildActiveToTrue()
    {
        // Arrange
        _sut.IsBuildActive.Should().BeFalse();

        // Act
        SimulateBuildStarted();

        // Assert
        _sut.IsBuildActive.Should().BeTrue();
    }

    [Test]
    public async Task OnBuildStarted_ClearsAllDiagnostics()
    {
        // Arrange
        SetupWorkspace("class Test { void M() { UndefinedType x; } }");
        await _sut.GetAllDiagnosticsAsync();
        _sut.CurrentDiagnostics.Should().NotBeEmpty();

        // Act
        SimulateBuildStarted();

        // Assert
        _sut.CurrentDiagnostics.Should().BeEmpty();
    }

    [Test]
    public void OnBuildStarted_SendsDiagnosticsClearedMessage()
    {
        // Arrange
        DiagnosticsClearedMessage? receivedMessage = null;
        _messenger.Register<DiagnosticsClearedMessage>(this, msg => receivedMessage = msg);

        // Act
        SimulateBuildStarted();

        // Assert
        receivedMessage.Should().NotBeNull();
    }

    [Test]
    public void OnBuildCompleted_SetsIsBuildActiveToFalse()
    {
        // Arrange
        SimulateBuildStarted();
        _sut.IsBuildActive.Should().BeTrue();

        // Act
        SimulateBuildCompleted();

        // Assert
        _sut.IsBuildActive.Should().BeFalse();
    }

    [Test]
    public void OnBuildCompleted_AddsBuildDiagnostics()
    {
        // Arrange
        var diagnostic = CreateBuildDiagnostic();
        SimulateBuildStarted();

        // Act
        SimulateBuildCompleted(diagnostic);

        // Assert
        _sut.CurrentDiagnostics.Should().Contain(d => d.Id == diagnostic.Id);
    }

    [Test]
    public void OnBuildCompleted_SendsDiagnosticsChangedMessage()
    {
        // Arrange
        SimulateBuildStarted();
        DiagnosticsChangedMessage? receivedMessage = null;
        _messenger.Register<DiagnosticsChangedMessage>(this, msg => receivedMessage = msg);

        // Act
        SimulateBuildCompleted(CreateBuildDiagnostic());

        // Assert
        receivedMessage.Should().NotBeNull();
    }

    [Test]
    public void OnBuildCompleted_AssignsSequenceNumbersToBuildDiagnostics()
    {
        // Arrange
        var diagnostic1 = CreateBuildDiagnostic(id: "CS0001");
        var diagnostic2 = CreateBuildDiagnostic(id: "CS0002");
        SimulateBuildStarted();

        // Act
        SimulateBuildCompleted(diagnostic1, diagnostic2);

        // Assert
        var diagnostics = _sut.CurrentDiagnostics;
        var sequenceNumbers = diagnostics.Select(d => d.SequenceNumber).ToList();
        sequenceNumbers.Should().OnlyHaveUniqueItems();
    }

    #endregion

    #region InvalidateDocument

    [Test]
    public void InvalidateDocument_DoesNothingWhenBuildIsActive()
    {
        // Arrange
        SetupWorkspace("class Test { void M() { UndefinedType x; } }");
        SimulateBuildStarted();
        var initialCount = _sut.CurrentDiagnostics.Count;

        // Act
        _sut.InvalidateDocument(TestDocumentPath);

        // Assert - no immediate change since debouncing would normally schedule analysis
        // but build being active should prevent any analysis from being scheduled
        _sut.CurrentDiagnostics.Count.Should().Be(initialCount);
    }

    #endregion
}
