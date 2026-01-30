using System.IO.Abstractions;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using DotPilot.Abstractions.Services;
using DotPilot.Services;
using Moq;

namespace DotPilot.Core.Tests.Services;

public sealed class WorkspaceStateServiceTests : IDisposable
{
    private readonly Mock<IFileSystem> _fileSystem = new();
    private readonly Mock<IFile> _file = new();
    private readonly Mock<IDirectory> _directory = new();
    private readonly Mock<IPathService> _paths = new();
    private readonly List<IDisposable> _disposables = [];

    private const string TestWorkspacesDirectory = "/test/workspaces";
    private const string TestSolutionPath = "/path/to/MySolution.sln";
    private const string TestSolutionDir = "/path/to";

    public WorkspaceStateServiceTests()
    {
        _fileSystem.Setup(fs => fs.File).Returns(_file.Object);
        _fileSystem.Setup(fs => fs.Directory).Returns(_directory.Object);
        _paths.Setup(p => p.WorkspacesDirectory).Returns(TestWorkspacesDirectory);
    }

    public void Dispose()
    {
        foreach (var disposable in _disposables)
            disposable.Dispose();
    }

    private WorkspaceStateService CreateSut()
    {
        var sut = new WorkspaceStateService(_fileSystem.Object, _paths.Object);
        _disposables.Add(sut);
        return sut;
    }

    private static FileSystemStream CreateMockStream(MemoryStream memoryStream)
    {
        var mock = new Mock<FileSystemStream>(new NonDisposingStream(memoryStream), "test", false) { CallBase = true };
        return mock.Object;
    }

    private static async Task<string> ReadStreamContentAsync(MemoryStream memoryStream)
    {
        memoryStream.Position = 0;
        using var reader = new StreamReader(memoryStream, leaveOpen: true);
        return await reader.ReadToEndAsync();
    }

    private sealed class NonDisposingStream(MemoryStream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => inner.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
        public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => inner.ReadAsync(buffer, cancellationToken);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
            => inner.WriteAsync(buffer, cancellationToken);
    }

    #region GetWorkspaceDirectory

    [Test]
    public void GetWorkspaceDirectory_ReturnsConsistentPath_ForSameSolutionPath()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var path1 = sut.GetWorkspaceDirectory(TestSolutionPath);
        var path2 = sut.GetWorkspaceDirectory(TestSolutionPath);

        // Assert
        path1.Should().Be(path2);
    }

    [Test]
    public void GetWorkspaceDirectory_ReturnsDifferentPaths_ForDifferentSolutionPaths()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var path1 = sut.GetWorkspaceDirectory("/path/to/Solution1.sln");
        var path2 = sut.GetWorkspaceDirectory("/path/to/Solution2.sln");

        // Assert
        path1.Should().NotBe(path2);
    }

    [Test]
    public void GetWorkspaceDirectory_IncludesSolutionNameInPath()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        var path = sut.GetWorkspaceDirectory(TestSolutionPath);

        // Assert
        path.Should().Contain("MySolution.");
    }

    #endregion

    #region LoadStateAsync

    [Test]
    public async Task LoadStateAsync_ReturnsEmptyState_WhenFileDoesNotExist()
    {
        // Arrange
        _file.Setup(f => f.Exists(It.IsAny<string>())).Returns(false);
        var sut = CreateSut();

        // Act
        var state = await sut.LoadStateAsync(TestSolutionPath);

        // Assert
        state.OpenDocuments.Should().BeEmpty();
        state.OpenWindows.Should().BeEmpty();
        state.ActiveItem.Should().BeNull();
    }

    [Test]
    public async Task LoadStateAsync_ReturnsEmptyState_WhenJsonIsCorrupted()
    {
        // Arrange
        const string invalidJson = "{ not valid json [[[";
        var jsonBytes = Encoding.UTF8.GetBytes(invalidJson);
        var memoryStream = new MemoryStream(jsonBytes);
        var stream = CreateMockStream(memoryStream);

        _file.Setup(f => f.Exists(It.IsAny<string>())).Returns(true);
        _file.Setup(f => f.OpenRead(It.IsAny<string>())).Returns(stream);

        var sut = CreateSut();

        // Act
        var state = await sut.LoadStateAsync(TestSolutionPath);

        // Assert
        state.OpenDocuments.Should().BeEmpty();
        state.OpenWindows.Should().BeEmpty();
        state.ActiveItem.Should().BeNull();
    }

    [Test]
    public async Task LoadStateAsync_ReturnsPopulatedState_WhenValidJsonExists()
    {
        // Arrange
        const string json = """
            {
              "OpenItems": [
                "dotpilot://solution/src/Program.cs?caret-line=10&caret-column=5&scroll-line=1&scroll-column=0",
                "dotpilot://windows/SolutionExplorer"
              ],
              "ActiveItem": "dotpilot://solution/src/Program.cs"
            }
            """;
        var jsonBytes = Encoding.UTF8.GetBytes(json);
        var memoryStream = new MemoryStream(jsonBytes);
        var stream = CreateMockStream(memoryStream);

        _file.Setup(f => f.Exists(It.IsAny<string>())).Returns(true);
        _file.Setup(f => f.OpenRead(It.IsAny<string>())).Returns(stream);

        var expectedFilePath = Path.GetFullPath(Path.Combine(TestSolutionDir, "src/Program.cs"));
        _file.Setup(f => f.Exists(expectedFilePath)).Returns(true);

        var sut = CreateSut();

        // Act
        var state = await sut.LoadStateAsync(TestSolutionPath);

        // Assert
        state.OpenDocuments.Should().HaveCount(1);
        state.OpenDocuments[0].FilePath.Should().Be(expectedFilePath);
        state.OpenDocuments[0].CaretLine.Should().Be(10);
        state.OpenDocuments[0].CaretColumn.Should().Be(5);
        state.OpenDocuments[0].ScrollLine.Should().Be(1);
        state.OpenDocuments[0].ScrollColumn.Should().Be(0);
        state.OpenWindows.Should().HaveCount(1);
        state.OpenWindows[0].Should().Be("SolutionExplorer");
        state.ActiveItem.Should().Be("dotpilot://solution/src/Program.cs");
    }

    [Test]
    public async Task LoadStateAsync_FiltersOutNonExistentFiles()
    {
        // Arrange
        const string json = """
            {
              "OpenItems": [
                "dotpilot://solution/src/Exists.cs",
                "dotpilot://solution/src/DoesNotExist.cs"
              ],
              "ActiveItem": null
            }
            """;
        var jsonBytes = Encoding.UTF8.GetBytes(json);
        var memoryStream = new MemoryStream(jsonBytes);
        var stream = CreateMockStream(memoryStream);

        var existingFilePath = Path.GetFullPath(Path.Combine(TestSolutionDir, "src/Exists.cs"));
        var nonExistingFilePath = Path.GetFullPath(Path.Combine(TestSolutionDir, "src/DoesNotExist.cs"));

        _file.Setup(f => f.Exists(It.Is<string>(s => s.EndsWith("open-documents.json")))).Returns(true);
        _file.Setup(f => f.OpenRead(It.IsAny<string>())).Returns(stream);
        _file.Setup(f => f.Exists(existingFilePath)).Returns(true);
        _file.Setup(f => f.Exists(nonExistingFilePath)).Returns(false);

        var sut = CreateSut();

        // Act
        var state = await sut.LoadStateAsync(TestSolutionPath);

        // Assert
        state.OpenDocuments.Should().HaveCount(1);
        state.OpenDocuments[0].FilePath.Should().Be(existingFilePath);
    }

    [Test]
    public async Task LoadStateAsync_ParsesActiveItem()
    {
        // Arrange
        const string json = """
            {
              "OpenItems": [],
              "ActiveItem": "dotpilot://windows/Output"
            }
            """;
        var jsonBytes = Encoding.UTF8.GetBytes(json);
        var memoryStream = new MemoryStream(jsonBytes);
        var stream = CreateMockStream(memoryStream);

        _file.Setup(f => f.Exists(It.IsAny<string>())).Returns(true);
        _file.Setup(f => f.OpenRead(It.IsAny<string>())).Returns(stream);

        var sut = CreateSut();

        // Act
        var state = await sut.LoadStateAsync(TestSolutionPath);

        // Assert
        state.ActiveItem.Should().Be("dotpilot://windows/Output");
    }

    #endregion

    #region SaveImmediateAsync

    [Test]
    public async Task SaveImmediateAsync_CreatesWorkspaceDirectory()
    {
        // Arrange
        var memoryStream = new MemoryStream();
        var stream = CreateMockStream(memoryStream);
        _file.Setup(f => f.Create(It.IsAny<string>())).Returns(stream);

        var sut = CreateSut();

        // Act
        await sut.SaveImmediateAsync(TestSolutionPath, [], [], ActiveItemState.None);

        // Assert
        _directory.Verify(d => d.CreateDirectory(It.Is<string>(s => s.Contains("MySolution."))), Times.Once);
    }

    [Test]
    public async Task SaveImmediateAsync_SavesDocumentStatesAsUris()
    {
        // Arrange
        var memoryStream = new MemoryStream();
        var stream = CreateMockStream(memoryStream);
        _file.Setup(f => f.Create(It.IsAny<string>())).Returns(stream);

        var absolutePath = Path.GetFullPath(Path.Combine(TestSolutionDir, "src/Test.cs"));
        var documentStates = new[]
        {
            new DocumentState(absolutePath, CaretLine: 15, CaretColumn: 8, ScrollLine: 10, ScrollColumn: 0)
        };

        var sut = CreateSut();

        // Act
        await sut.SaveImmediateAsync(TestSolutionPath, documentStates, [], ActiveItemState.None);

        // Assert
        var savedJson = await ReadStreamContentAsync(memoryStream);
        var doc = JsonDocument.Parse(savedJson);

        var openItems = doc.RootElement.GetProperty("OpenItems").EnumerateArray().ToList();
        openItems.Should().HaveCount(1);

        var uri = openItems[0].GetString()!;
        uri.Should().Contain("dotpilot://solution/");
        uri.Should().Contain("src/Test.cs");
        uri.Should().Contain("caret-line=15");
        uri.Should().Contain("caret-column=8");
        uri.Should().Contain("scroll-line=10");
    }

    [Test]
    public async Task SaveImmediateAsync_SavesWindowNamesAsUris()
    {
        // Arrange
        var memoryStream = new MemoryStream();
        var stream = CreateMockStream(memoryStream);
        _file.Setup(f => f.Create(It.IsAny<string>())).Returns(stream);

        var openWindows = new[] { "SolutionExplorer", "Output" };

        var sut = CreateSut();

        // Act
        await sut.SaveImmediateAsync(TestSolutionPath, [], openWindows, ActiveItemState.None);

        // Assert
        var savedJson = await ReadStreamContentAsync(memoryStream);
        var doc = JsonDocument.Parse(savedJson);

        var openItems = doc.RootElement.GetProperty("OpenItems").EnumerateArray().ToList();
        openItems.Should().HaveCount(2);
        openItems[0].GetString().Should().Be("dotpilot://windows/SolutionExplorer");
        openItems[1].GetString().Should().Be("dotpilot://windows/Output");
    }

    [Test]
    public async Task SaveImmediateAsync_SavesActiveItemUri_ForFile()
    {
        // Arrange
        var memoryStream = new MemoryStream();
        var stream = CreateMockStream(memoryStream);
        _file.Setup(f => f.Create(It.IsAny<string>())).Returns(stream);

        var absolutePath = Path.GetFullPath(Path.Combine(TestSolutionDir, "src/Active.cs"));
        var activeItem = new ActiveItemState(FilePath: absolutePath, WindowName: null);

        var sut = CreateSut();

        // Act
        await sut.SaveImmediateAsync(TestSolutionPath, [], [], activeItem);

        // Assert
        var savedJson = await ReadStreamContentAsync(memoryStream);
        var doc = JsonDocument.Parse(savedJson);

        var activeItemUri = doc.RootElement.GetProperty("ActiveItem").GetString();
        activeItemUri.Should().Contain("dotpilot://solution/");
        activeItemUri.Should().Contain("src/Active.cs");
    }

    [Test]
    public async Task SaveImmediateAsync_SavesActiveItemUri_ForWindow()
    {
        // Arrange
        var memoryStream = new MemoryStream();
        var stream = CreateMockStream(memoryStream);
        _file.Setup(f => f.Create(It.IsAny<string>())).Returns(stream);

        var activeItem = new ActiveItemState(FilePath: null, WindowName: "ErrorList");

        var sut = CreateSut();

        // Act
        await sut.SaveImmediateAsync(TestSolutionPath, [], [], activeItem);

        // Assert
        var savedJson = await ReadStreamContentAsync(memoryStream);
        var doc = JsonDocument.Parse(savedJson);

        var activeItemUri = doc.RootElement.GetProperty("ActiveItem").GetString();
        activeItemUri.Should().Be("dotpilot://windows/ErrorList");
    }

    [Test]
    public async Task SaveImmediateAsync_HandlesEmptyDocumentStates()
    {
        // Arrange
        var memoryStream = new MemoryStream();
        var stream = CreateMockStream(memoryStream);
        _file.Setup(f => f.Create(It.IsAny<string>())).Returns(stream);

        var sut = CreateSut();

        // Act
        await sut.SaveImmediateAsync(TestSolutionPath, [], [], ActiveItemState.None);

        // Assert
        var savedJson = await ReadStreamContentAsync(memoryStream);
        var doc = JsonDocument.Parse(savedJson);

        var openItems = doc.RootElement.GetProperty("OpenItems").EnumerateArray().ToList();
        openItems.Should().BeEmpty();

        var activeItem = doc.RootElement.GetProperty("ActiveItem");
        activeItem.ValueKind.Should().Be(JsonValueKind.Null);
    }

    #endregion

    #region StartTracking / StopTrackingAsync

    [Test]
    public async Task StopTrackingAsync_DoesNothing_WhenNotTracking()
    {
        // Arrange
        var sut = CreateSut();

        // Act
        await sut.StopTrackingAsync();

        // Assert
        _file.Verify(f => f.Create(It.IsAny<string>()), Times.Never);
    }

    [Test]
    public async Task StopTrackingAsync_SavesStateBeforeStopping()
    {
        // Arrange
        var memoryStream = new MemoryStream();
        var stream = CreateMockStream(memoryStream);
        _file.Setup(f => f.Create(It.IsAny<string>())).Returns(stream);

        var absolutePath = Path.GetFullPath(Path.Combine(TestSolutionDir, "src/File.cs"));
        var documentStates = new List<DocumentState>
        {
            new(absolutePath, 1, 0, 0, 0)
        };
        var openWindows = new List<string> { "Output" };

        var sut = CreateSut();
        sut.StartTracking(
            TestSolutionPath,
            () => documentStates,
            () => openWindows,
            () => new ActiveItemState(absolutePath, null));

        // Act
        await sut.StopTrackingAsync();

        // Assert
        _file.Verify(f => f.Create(It.IsAny<string>()), Times.Once);

        var savedJson = await ReadStreamContentAsync(memoryStream);
        var doc = JsonDocument.Parse(savedJson);

        var openItems = doc.RootElement.GetProperty("OpenItems").EnumerateArray().ToList();
        openItems.Should().HaveCount(2);
    }

    [Test]
    public async Task StartTracking_StopsExistingTracking()
    {
        // Arrange
        var firstMemoryStream = new MemoryStream();
        var firstStream = CreateMockStream(firstMemoryStream);
        var secondMemoryStream = new MemoryStream();
        var secondStream = CreateMockStream(secondMemoryStream);
        var callCount = 0;
        _file.Setup(f => f.Create(It.IsAny<string>()))
            .Returns(() => callCount++ == 0 ? firstStream : secondStream);

        var sut = CreateSut();

        sut.StartTracking(
            TestSolutionPath,
            () => [],
            () => [],
            () => ActiveItemState.None);

        // Act
        sut.StartTracking(
            "/path/to/Another.sln",
            () => [],
            () => [],
            () => ActiveItemState.None);

        // Assert
        await Task.Delay(50);
        _file.Verify(f => f.Create(It.IsAny<string>()), Times.Once);
    }

    #endregion
}
