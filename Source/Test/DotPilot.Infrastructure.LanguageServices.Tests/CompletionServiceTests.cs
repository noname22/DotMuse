using System.Reflection;
using AwesomeAssertions;
using DotPilot.Abstractions.Models;
using DotPilot.Infrastructure.LanguageServices;
using DotPilot.Infrastructure.Workspace;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Extensions.Logging;
using Moq;

namespace DotPilot.Infrastructure.LanguageServices.Tests;

public sealed class CompletionServiceTests : IDisposable
{
    private readonly WorkspaceManager _workspaceManager;
    private readonly CompletionService _sut;
    private AdhocWorkspace? _adhocWorkspace;

    private const string TestDocumentPath = "/test/TestFile.cs";

    public CompletionServiceTests()
    {
        _workspaceManager = new WorkspaceManager(Mock.Of<ILogger<WorkspaceManager>>());
        _sut = new CompletionService(_workspaceManager, Mock.Of<ILogger<CompletionService>>());
    }

    public void Dispose()
    {
        _adhocWorkspace?.Dispose();
        _workspaceManager.Dispose();
    }

    private void SetupWorkspace(string sourceCode)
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
            filePath: TestDocumentPath,
            loader: TextLoader.From(TextAndVersion.Create(SourceText.From(sourceCode), VersionStamp.Create())));

        _adhocWorkspace.AddDocument(documentInfo);

        // Set _solution via reflection to inject the test workspace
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

    private static (int line, int column) GetPositionAfterMarker(string code, string marker)
    {
        var index = code.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0)
            throw new ArgumentException($"Marker '{marker}' not found in code");

        var position = index + marker.Length;
        var lines = code[..position].Split('\n');
        var line = lines.Length;
        var column = lines[^1].Length + 1;
        return (line, column);
    }

    #region GetCompletionsAsync

    [Test]
    public async Task GetCompletionsAsync_ReturnsEmpty_WhenDocumentNotFound()
    {
        // Arrange
        SetupWorkspace("class Test { }");

        // Act
        var result = await _sut.GetCompletionsAsync(
            "/nonexistent/path.cs",
            1, 1,
            "class Test { }");

        // Assert
        result.Items.Should().BeEmpty();
    }

    [Test]
    public async Task GetCompletionsAsync_ReturnsCompletions_ForValidPosition()
    {
        // Arrange
        const string code = """
            using System;
            using System.Text;

            class Test
            {
                void Method()
                {
                    var sb = new StringBuilder();
                    sb.
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAfterMarker(code, "sb.");

        // Act
        var result = await _sut.GetCompletionsAsync(
            TestDocumentPath,
            line, column,
            code);

        // Assert
        result.Items.Should().NotBeEmpty();
        result.Items.Should().Contain(item => item.Label == "Append");
        result.Items.Should().Contain(item => item.Label == "ToString");
    }

    [Test]
    public async Task GetCompletionsAsync_MapsMethodKind_Correctly()
    {
        // Arrange
        const string code = """
            using System;
            using System.Text;

            class Test
            {
                void Method()
                {
                    var sb = new StringBuilder();
                    sb.
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAfterMarker(code, "sb.");

        // Act
        var result = await _sut.GetCompletionsAsync(
            TestDocumentPath,
            line, column,
            code);

        // Assert
        var appendItem = result.Items.FirstOrDefault(i => i.Label == "Append");
        appendItem.Should().NotBeNull();
        appendItem!.Kind.Should().Be(CompletionItemKind.Method);
    }

    [Test]
    public async Task GetCompletionsAsync_MapsPropertyKind_Correctly()
    {
        // Arrange
        const string code = """
            using System;
            using System.Text;

            class Test
            {
                void Method()
                {
                    var sb = new StringBuilder();
                    sb.
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAfterMarker(code, "sb.");

        // Act
        var result = await _sut.GetCompletionsAsync(
            TestDocumentPath,
            line, column,
            code);

        // Assert
        var lengthItem = result.Items.FirstOrDefault(i => i.Label == "Length");
        lengthItem.Should().NotBeNull();
        lengthItem!.Kind.Should().Be(CompletionItemKind.Property);
    }

    [Test]
    public async Task GetCompletionsAsync_MapsClassKind_Correctly()
    {
        // Arrange
        const string code = """
            using System;

            class Test
            {
                void Method()
                {
                    Str
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAfterMarker(code, "Str");

        // Act
        var result = await _sut.GetCompletionsAsync(
            TestDocumentPath,
            line, column,
            code);

        // Assert
        var stringItem = result.Items.FirstOrDefault(i => i.Label == "String");
        stringItem.Should().NotBeNull();
        stringItem!.Kind.Should().Be(CompletionItemKind.Class);
    }

    [Test]
    public async Task GetCompletionsAsync_IncludesKeywords_AfterPartialStatement()
    {
        // Arrange
        const string code = """
            class Test
            {
                void Method()
                {
                    v
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAfterMarker(code, "v\n");
        // Position after the 'v' character
        line = 5;
        column = 10;

        // Act
        var result = await _sut.GetCompletionsAsync(
            TestDocumentPath,
            line, column,
            code);

        // Assert
        var varItem = result.Items.FirstOrDefault(i => i.Label == "var");
        varItem.Should().NotBeNull();
        varItem!.Kind.Should().Be(CompletionItemKind.Keyword);
    }

    #endregion

    #region GetSignatureHelpAsync

    [Test]
    public async Task GetSignatureHelpAsync_ReturnsNull_WhenDocumentNotFound()
    {
        // Arrange
        SetupWorkspace("class Test { }");

        // Act
        var result = await _sut.GetSignatureHelpAsync(
            "/nonexistent/path.cs",
            1, 1,
            "class Test { }");

        // Assert
        result.Should().BeNull();
    }

    [Test]
    public async Task GetSignatureHelpAsync_ReturnsNull_WhenNotInArgumentList()
    {
        // Arrange
        const string code = """
            using System;

            class Test
            {
                void Method()
                {
                    Console.WriteLine("test");
                    var x = 1;
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAfterMarker(code, "var x = 1");

        // Act
        var result = await _sut.GetSignatureHelpAsync(
            TestDocumentPath,
            line, column,
            code);

        // Assert
        result.Should().BeNull();
    }

    [Test]
    public async Task GetSignatureHelpAsync_ReturnsSignatures_ForMethodCall()
    {
        // Arrange
        const string code = """
            using System;

            class Test
            {
                void Method()
                {
                    Console.WriteLine(
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAfterMarker(code, "Console.WriteLine(");

        // Act
        var result = await _sut.GetSignatureHelpAsync(
            TestDocumentPath,
            line, column,
            code);

        // Assert
        result.Should().NotBeNull();
        result!.Signatures.Should().NotBeEmpty();
    }

    [Test]
    public async Task GetSignatureHelpAsync_ReturnsSignatures_ForConstructorCall()
    {
        // Arrange
        const string code = """
            using System;
            using System.Text;

            class Test
            {
                void Method()
                {
                    var sb = new StringBuilder(
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAfterMarker(code, "new StringBuilder(");

        // Act
        var result = await _sut.GetSignatureHelpAsync(
            TestDocumentPath,
            line, column,
            code);

        // Assert
        result.Should().NotBeNull();
        result!.Signatures.Should().NotBeEmpty();
        // StringBuilder has multiple constructors
        result.Signatures.Count.Should().BeGreaterThan(1);
    }

    [Test]
    public async Task GetSignatureHelpAsync_CalculatesActiveParameter_Correctly()
    {
        // Arrange
        const string code = """
            using System;

            class Test
            {
                void Method()
                {
                    Math.Max(1,
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAfterMarker(code, "Math.Max(1,");

        // Act
        var result = await _sut.GetSignatureHelpAsync(
            TestDocumentPath,
            line, column,
            code);

        // Assert
        result.Should().NotBeNull();
        // After the comma, we're on the second parameter (index 1)
        result!.ActiveParameter.Should().Be(1);
    }

    [Test]
    public async Task GetSignatureHelpAsync_SelectsBestSignature_ByParameterCount()
    {
        // Arrange
        const string code = """
            class Test
            {
                void Overloaded() { }
                void Overloaded(int x) { }
                void Overloaded(int x, string y) { }

                void Method()
                {
                    Overloaded(1,
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAfterMarker(code, "Overloaded(1,");

        // Act
        var result = await _sut.GetSignatureHelpAsync(
            TestDocumentPath,
            line, column,
            code);

        // Assert
        result.Should().NotBeNull();
        result!.Signatures.Should().NotBeEmpty();
        // With 2 parameters (comma means we're on param 1), should select the 2-param overload
        var selectedSignature = result.Signatures[result.ActiveSignature];
        selectedSignature.Parameters.Count.Should().BeGreaterThanOrEqualTo(2);
    }

    #endregion

    #region GetHoverInfoAsync

    [Test]
    public async Task GetHoverInfoAsync_ReturnsNull_WhenDocumentNotFound()
    {
        // Arrange
        SetupWorkspace("class Test { }");

        // Act
        var result = await _sut.GetHoverInfoAsync(
            "/nonexistent/path.cs",
            1, 1);

        // Assert
        result.Should().BeNull();
    }

    [Test]
    public async Task GetHoverInfoAsync_ReturnsNull_WhenNoSymbolAtPosition()
    {
        // Arrange
        const string code = """
            class Test
            {

            }
            """;
        SetupWorkspace(code);
        // Position on empty line
        var line = 3;
        var column = 1;

        // Act
        var result = await _sut.GetHoverInfoAsync(
            TestDocumentPath,
            line, column);

        // Assert
        result.Should().BeNull();
    }

    [Test]
    public async Task GetHoverInfoAsync_ReturnsTypeInfo_ForClassName()
    {
        // Arrange
        const string code = """
            using System;
            using System.Text;

            class Test
            {
                void Method()
                {
                    StringBuilder sb;
                }
            }
            """;
        SetupWorkspace(code);
        var (line, column) = GetPositionAfterMarker(code, "String");
        // Position at the start of "StringBuilder"
        line = 8;
        column = 9;

        // Act
        var result = await _sut.GetHoverInfoAsync(
            TestDocumentPath,
            line, column);

        // Assert
        result.Should().NotBeNull();
        result.Should().Contain("StringBuilder");
    }

    [Test]
    public async Task GetHoverInfoAsync_ReturnsMethodInfo_ForMethodName()
    {
        // Arrange
        const string code = """
            using System;

            class Test
            {
                void Method()
                {
                    Console.WriteLine("test");
                }
            }
            """;
        SetupWorkspace(code);
        // Position on "WriteLine"
        var line = 7;
        var column = 17;

        // Act
        var result = await _sut.GetHoverInfoAsync(
            TestDocumentPath,
            line, column);

        // Assert
        result.Should().NotBeNull();
        result.Should().Contain("WriteLine");
    }

    #endregion
}
