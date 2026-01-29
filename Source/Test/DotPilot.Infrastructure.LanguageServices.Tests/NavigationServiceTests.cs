using System.Reflection;
using AwesomeAssertions;
using DotPilot.Abstractions.Models;
using DotPilot.Infrastructure.Workspace;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Extensions.Logging;
using Moq;
using ModelSymbolKind = DotPilot.Abstractions.Models.SymbolKind;

namespace DotPilot.Infrastructure.LanguageServices.Tests;

public sealed class NavigationServiceTests : IDisposable
{
    private readonly WorkspaceManager _workspaceManager;
    private readonly NavigationService _sut;
    private AdhocWorkspace? _adhocWorkspace;

    private const string TestDocumentPath = "/test/TestFile.cs";

    public NavigationServiceTests()
    {
        _workspaceManager = new WorkspaceManager(Mock.Of<ILogger<WorkspaceManager>>());
        _sut = new NavigationService(_workspaceManager, Mock.Of<ILogger<NavigationService>>());
    }

    public void Dispose()
    {
        _adhocWorkspace?.Dispose();
        _workspaceManager.Dispose();
    }

    private void SetupWorkspace(string sourceCode, string? documentPath = null)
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
            "TestFile.cs",
            filePath: documentPath ?? TestDocumentPath,
            loader: TextLoader.From(TextAndVersion.Create(SourceText.From(sourceCode), VersionStamp.Create())));

        _adhocWorkspace.AddDocument(documentInfo);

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

    private static (int line, int column) GetPositionAtMarker(string code, string marker)
    {
        var index = code.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0)
            throw new ArgumentException($"Marker '{marker}' not found in code");

        var lines = code[..index].Split('\n');
        var line = lines.Length;
        var column = lines[^1].Length + 1;
        return (line, column);
    }

    #region GoToDefinitionAsync

    [Test]
    public async Task GoToDefinitionAsync_ReturnsEmpty_WhenDocumentNotFound()
    {
        // Arrange
        SetupWorkspace("class Test { }");

        // Act
        var result = await _sut.GoToDefinitionAsync("/nonexistent/path.cs", 1, 1);

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task GoToDefinitionAsync_ReturnsEmpty_WhenNoSymbolAtPosition()
    {
        // Arrange
        const string code = """
            class Test
            {
                // whitespace position
            }
            """;
        SetupWorkspace(code);

        // Act
        var result = await _sut.GoToDefinitionAsync(TestDocumentPath, 3, 5);

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task GoToDefinitionAsync_ReturnsDefinition_ForLocalVariable()
    {
        // Arrange
        const string code = """
            class Test
            {
                void Method()
                {
                    int myVariable = 42;
                    var x = myVariable;
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAtMarker(code, "myVariable;");

        // Act
        var result = await _sut.GoToDefinitionAsync(TestDocumentPath, line, column);

        // Assert
        result.Should().HaveCount(1);
        result[0].FilePath.Should().Be(TestDocumentPath);
        result[0].StartLine.Should().Be(5);
    }

    [Test]
    public async Task GoToDefinitionAsync_ReturnsDefinition_ForMethod()
    {
        // Arrange
        const string code = """
            class Test
            {
                void TargetMethod() { }

                void Caller()
                {
                    TargetMethod();
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAtMarker(code, "TargetMethod();");

        // Act
        var result = await _sut.GoToDefinitionAsync(TestDocumentPath, line, column);

        // Assert
        result.Should().HaveCount(1);
        result[0].FilePath.Should().Be(TestDocumentPath);
        result[0].StartLine.Should().Be(3);
    }

    [Test]
    public async Task GoToDefinitionAsync_ReturnsDefinition_ForClass()
    {
        // Arrange
        const string code = """
            class MyClass { }

            class Test
            {
                void Method()
                {
                    MyClass instance;
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAtMarker(code, "MyClass instance");

        // Act
        var result = await _sut.GoToDefinitionAsync(TestDocumentPath, line, column);

        // Assert
        result.Should().HaveCount(1);
        result[0].FilePath.Should().Be(TestDocumentPath);
        result[0].StartLine.Should().Be(1);
    }

    #endregion

    #region FindReferencesAsync

    [Test]
    public async Task FindReferencesAsync_ReturnsEmpty_WhenDocumentNotFound()
    {
        // Arrange
        SetupWorkspace("class Test { }");

        // Act
        var result = await _sut.FindReferencesAsync("/nonexistent/path.cs", 1, 1);

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task FindReferencesAsync_ReturnsEmpty_WhenNoSymbolAtPosition()
    {
        // Arrange
        const string code = """
            class Test
            {
                // whitespace position
            }
            """;
        SetupWorkspace(code);

        // Act
        var result = await _sut.FindReferencesAsync(TestDocumentPath, 3, 5);

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task FindReferencesAsync_FindsAllReferences_ForLocalVariable()
    {
        // Arrange
        const string code = """
            class Test
            {
                void Method()
                {
                    int myVar = 1;
                    var a = myVar;
                    var b = myVar;
                    var c = myVar;
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAtMarker(code, "int myVar");

        // Act
        var result = await _sut.FindReferencesAsync(TestDocumentPath, line, column + 4);

        // Assert
        result.Should().HaveCount(3);
        result.Should().AllSatisfy(loc => loc.FilePath.Should().Be(TestDocumentPath));
    }

    [Test]
    public async Task FindReferencesAsync_FindsAllReferences_ForMethod()
    {
        // Arrange
        const string code = """
            class Test
            {
                void Target() { }

                void Caller1() { Target(); }
                void Caller2() { Target(); }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAtMarker(code, "void Target");

        // Act
        var result = await _sut.FindReferencesAsync(TestDocumentPath, line, column + 5);

        // Assert
        result.Should().HaveCount(2);
        result.Should().AllSatisfy(loc => loc.FilePath.Should().Be(TestDocumentPath));
    }

    #endregion

    #region FindImplementationsAsync

    [Test]
    public async Task FindImplementationsAsync_ReturnsEmpty_WhenDocumentNotFound()
    {
        // Arrange
        SetupWorkspace("class Test { }");

        // Act
        var result = await _sut.FindImplementationsAsync("/nonexistent/path.cs", 1, 1);

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task FindImplementationsAsync_FindsImplementingClasses_ForInterface()
    {
        // Arrange
        const string code = """
            interface IMyInterface
            {
                void DoWork();
            }

            class Implementation1 : IMyInterface
            {
                public void DoWork() { }
            }

            class Implementation2 : IMyInterface
            {
                public void DoWork() { }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAtMarker(code, "interface IMyInterface");

        // Act
        var result = await _sut.FindImplementationsAsync(TestDocumentPath, line, column + 10);

        // Assert
        result.Should().HaveCount(2);
        result.Should().AllSatisfy(loc => loc.FilePath.Should().Be(TestDocumentPath));
    }

    [Test]
    public async Task FindImplementationsAsync_FindsOverrides_ForVirtualMethod()
    {
        // Arrange
        const string code = """
            class BaseClass
            {
                public virtual void VirtualMethod() { }
            }

            class DerivedClass1 : BaseClass
            {
                public override void VirtualMethod() { }
            }

            class DerivedClass2 : BaseClass
            {
                public override void VirtualMethod() { }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAtMarker(code, "virtual void VirtualMethod");

        // Act
        var result = await _sut.FindImplementationsAsync(TestDocumentPath, line, column + 13);

        // Assert
        result.Should().HaveCount(2);
        result.Should().AllSatisfy(loc => loc.FilePath.Should().Be(TestDocumentPath));
    }

    #endregion

    #region GetDocumentSymbolsAsync

    [Test]
    public async Task GetDocumentSymbolsAsync_ReturnsEmpty_WhenDocumentNotFound()
    {
        // Arrange
        SetupWorkspace("class Test { }");

        // Act
        var result = await _sut.GetDocumentSymbolsAsync("/nonexistent/path.cs");

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task GetDocumentSymbolsAsync_ReturnsSymbols_ForDocument()
    {
        // Arrange
        const string code = """
            namespace TestNamespace
            {
                class TestClass
                {
                    private int _field;
                    public string Property { get; set; }
                    public void Method() { }
                }
            }
            """;
        SetupWorkspace(code);

        // Act
        var result = await _sut.GetDocumentSymbolsAsync(TestDocumentPath);

        // Assert
        result.Should().Contain(s => s.Name == "TestNamespace");
        result.Should().Contain(s => s.Name == "TestClass");
        result.Should().Contain(s => s.Name == "_field");
        result.Should().Contain(s => s.Name == "Property");
        result.Should().Contain(s => s.Name == "Method");
    }

    [Test]
    public async Task GetDocumentSymbolsAsync_MapsSymbolKinds_Correctly()
    {
        // Arrange
        const string code = """
            namespace TestNamespace
            {
                class TestClass
                {
                    private int _field;
                    public string Property { get; set; }
                    public void Method() { }
                }

                interface ITestInterface { }
                struct TestStruct { }
                enum TestEnum { Value1 }
            }
            """;
        SetupWorkspace(code);

        // Act
        var result = await _sut.GetDocumentSymbolsAsync(TestDocumentPath);

        // Assert
        result.First(s => s.Name == "TestNamespace").Kind.Should().Be(ModelSymbolKind.Namespace);
        result.First(s => s.Name == "TestClass").Kind.Should().Be(ModelSymbolKind.Class);
        result.First(s => s.Name == "_field").Kind.Should().Be(ModelSymbolKind.Field);
        result.First(s => s.Name == "Property").Kind.Should().Be(ModelSymbolKind.Property);
        result.First(s => s.Name == "Method").Kind.Should().Be(ModelSymbolKind.Method);
        result.First(s => s.Name == "ITestInterface").Kind.Should().Be(ModelSymbolKind.Interface);
        result.First(s => s.Name == "TestStruct").Kind.Should().Be(ModelSymbolKind.Struct);
        result.First(s => s.Name == "TestEnum").Kind.Should().Be(ModelSymbolKind.Enum);
    }

    #endregion

    #region SearchSymbolsAsync

    [Test]
    public async Task SearchSymbolsAsync_ReturnsEmpty_WhenNoSolution()
    {
        // Arrange - no workspace setup

        // Act
        var result = await _sut.SearchSymbolsAsync("Test");

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task SearchSymbolsAsync_FindsSymbols_ByPattern()
    {
        // Arrange
        const string code = """
            class TestClass { }
            class TestService { }
            class OtherClass { }
            """;
        SetupWorkspace(code);

        // Act
        var result = await _sut.SearchSymbolsAsync("Test");

        // Assert
        result.Should().HaveCount(2);
        result.Should().Contain(s => s.Name == "TestClass");
        result.Should().Contain(s => s.Name == "TestService");
        result.Should().NotContain(s => s.Name == "OtherClass");
    }

    #endregion

    #region GetDocumentHighlightsAsync

    [Test]
    public async Task GetDocumentHighlightsAsync_ReturnsEmpty_WhenDocumentNotFound()
    {
        // Arrange
        SetupWorkspace("class Test { }");

        // Act
        var result = await _sut.GetDocumentHighlightsAsync("/nonexistent/path.cs", 1, 1);

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task GetDocumentHighlightsAsync_HighlightsAllOccurrences_InDocument()
    {
        // Arrange
        const string code = """
            class Test
            {
                void Method()
                {
                    int myVar = 1;
                    var a = myVar;
                    var b = myVar;
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAtMarker(code, "int myVar");

        // Act
        var result = await _sut.GetDocumentHighlightsAsync(TestDocumentPath, line, column + 4);

        // Assert
        result.Should().HaveCount(3);
        result.Should().AllSatisfy(loc => loc.FilePath.Should().Be(TestDocumentPath));
        result.Should().Contain(loc => loc.StartLine == 5);
        result.Should().Contain(loc => loc.StartLine == 6);
        result.Should().Contain(loc => loc.StartLine == 7);
    }

    #endregion
}
