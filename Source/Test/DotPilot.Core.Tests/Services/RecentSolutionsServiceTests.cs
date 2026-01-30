using System.IO.Abstractions;
using AwesomeAssertions;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Messaging;
using DotPilot.Services;
using DotPilot.Tests.Common;
using Moq;

namespace DotPilot.Core.Tests.Services;

public sealed class RecentSolutionsServiceTests
{
    private readonly Mock<IFileSystem> _fileSystem = new();
    private readonly Mock<IFile> _file = new();
    private readonly Mock<IPathService> _paths = new();
    private readonly TestMessenger _messenger = new();

    private const string TestRecentSolutionsPath = "/test/recent-solutions.json";

    public RecentSolutionsServiceTests()
    {
        _fileSystem.Setup(fs => fs.File).Returns(_file.Object);
        _paths.Setup(p => p.RecentSolutionsFile).Returns(TestRecentSolutionsPath);
    }

    private RecentSolutionsService CreateSut()
    {
        return new RecentSolutionsService(_fileSystem.Object, _paths.Object, _messenger);
    }

    #region Constructor/Load

    [Test]
    public void Constructor_WhenFileDoesNotExist_StartsWithEmptyList()
    {
        // Arrange
        _file.Setup(f => f.Exists(TestRecentSolutionsPath)).Returns(false);

        // Act
        var sut = CreateSut();

        // Assert
        sut.RecentSolutions.Should().BeEmpty();
    }

    [Test]
    public void Constructor_WhenFileExists_LoadsRecentSolutions()
    {
        // Arrange
        const string json = """
            {
              "solutions": [
                { "filePath": "/path/to/solution1.sln", "openedAt": "2024-01-15T10:30:00Z" },
                { "filePath": "/path/to/solution2.sln", "openedAt": "2024-01-14T09:00:00Z" }
              ]
            }
            """;

        _file.Setup(f => f.Exists(TestRecentSolutionsPath)).Returns(true);
        _file.Setup(f => f.ReadAllText(TestRecentSolutionsPath)).Returns(json);

        // Act
        var sut = CreateSut();

        // Assert
        sut.RecentSolutions.Should().HaveCount(2);
        sut.RecentSolutions[0].FilePath.Should().Be("/path/to/solution1.sln");
        sut.RecentSolutions[1].FilePath.Should().Be("/path/to/solution2.sln");
    }

    [Test]
    public void Constructor_WhenFileIsCorrupted_StartsWithEmptyList()
    {
        // Arrange
        const string invalidJson = "{ this is not valid json [[[";

        _file.Setup(f => f.Exists(TestRecentSolutionsPath)).Returns(true);
        _file.Setup(f => f.ReadAllText(TestRecentSolutionsPath)).Returns(invalidJson);

        // Act
        var sut = CreateSut();

        // Assert
        sut.RecentSolutions.Should().BeEmpty();
    }

    #endregion

    #region AddRecent

    [Test]
    public void AddRecent_AddsSolutionToBeginningOfList()
    {
        // Arrange
        const string json = """
            {
              "solutions": [
                { "filePath": "/path/to/existing.sln", "openedAt": "2024-01-15T10:30:00Z" }
              ]
            }
            """;

        _file.Setup(f => f.Exists(TestRecentSolutionsPath)).Returns(true);
        _file.Setup(f => f.ReadAllText(TestRecentSolutionsPath)).Returns(json);

        var sut = CreateSut();

        // Act
        sut.AddRecent("/path/to/new.sln");

        // Assert
        sut.RecentSolutions.Should().HaveCount(2);
        sut.RecentSolutions[0].FilePath.Should().Be("/path/to/new.sln");
        sut.RecentSolutions[1].FilePath.Should().Be("/path/to/existing.sln");
    }

    [Test]
    public void AddRecent_WhenDuplicateExists_RemovesDuplicateAndAddsToBeginning()
    {
        // Arrange
        const string json = """
            {
              "solutions": [
                { "filePath": "/path/to/first.sln", "openedAt": "2024-01-15T10:30:00Z" },
                { "filePath": "/path/to/second.sln", "openedAt": "2024-01-14T09:00:00Z" }
              ]
            }
            """;

        _file.Setup(f => f.Exists(TestRecentSolutionsPath)).Returns(true);
        _file.Setup(f => f.ReadAllText(TestRecentSolutionsPath)).Returns(json);

        var sut = CreateSut();

        // Act
        sut.AddRecent("/path/to/second.sln");

        // Assert
        sut.RecentSolutions.Should().HaveCount(2);
        sut.RecentSolutions[0].FilePath.Should().Be("/path/to/second.sln");
        sut.RecentSolutions[1].FilePath.Should().Be("/path/to/first.sln");
    }

    [Test]
    public void AddRecent_WhenListExceedsMax_TrimsOldestEntries()
    {
        // Arrange
        var solutions = Enumerable.Range(1, 11)
            .Select(i => $"{{ \"filePath\": \"/path/to/solution{i}.sln\", \"openedAt\": \"2024-01-{i:D2}T10:00:00Z\" }}")
            .ToList();
        var json = $"{{ \"solutions\": [{string.Join(", ", solutions)}] }}";

        _file.Setup(f => f.Exists(TestRecentSolutionsPath)).Returns(true);
        _file.Setup(f => f.ReadAllText(TestRecentSolutionsPath)).Returns(json);

        var sut = CreateSut();

        // Act
        sut.AddRecent("/path/to/new.sln");

        // Assert
        sut.RecentSolutions.Should().HaveCount(11);
        sut.RecentSolutions[0].FilePath.Should().Be("/path/to/new.sln");
        sut.RecentSolutions.Should().NotContain(s => s.FilePath == "/path/to/solution11.sln");
    }

    [Test]
    public void AddRecent_SavesAndSendsMessage()
    {
        // Arrange
        _file.Setup(f => f.Exists(TestRecentSolutionsPath)).Returns(false);

        var sut = CreateSut();
        var messageReceived = false;
        _messenger.Register<RecentSolutionsChangedMessage>(this, _ => messageReceived = true);

        // Act
        sut.AddRecent("/path/to/solution.sln");

        // Assert
        _paths.Verify(p => p.EnsureHomeExists(), Times.Once);
        _file.Verify(f => f.WriteAllText(TestRecentSolutionsPath, It.IsAny<string>()), Times.Once);
        messageReceived.Should().BeTrue();
    }

    #endregion

    #region Remove

    [Test]
    public void Remove_RemovesSolutionByPath()
    {
        // Arrange
        const string json = """
            {
              "solutions": [
                { "filePath": "/path/to/first.sln", "openedAt": "2024-01-15T10:30:00Z" },
                { "filePath": "/path/to/second.sln", "openedAt": "2024-01-14T09:00:00Z" }
              ]
            }
            """;

        _file.Setup(f => f.Exists(TestRecentSolutionsPath)).Returns(true);
        _file.Setup(f => f.ReadAllText(TestRecentSolutionsPath)).Returns(json);

        var sut = CreateSut();

        // Act
        sut.Remove("/path/to/first.sln");

        // Assert
        sut.RecentSolutions.Should().HaveCount(1);
        sut.RecentSolutions[0].FilePath.Should().Be("/path/to/second.sln");
    }

    [Test]
    public void Remove_WhenPathNotFound_DoesNotSaveOrSendMessage()
    {
        // Arrange
        const string json = """
            {
              "solutions": [
                { "filePath": "/path/to/solution.sln", "openedAt": "2024-01-15T10:30:00Z" }
              ]
            }
            """;

        _file.Setup(f => f.Exists(TestRecentSolutionsPath)).Returns(true);
        _file.Setup(f => f.ReadAllText(TestRecentSolutionsPath)).Returns(json);

        var sut = CreateSut();
        var messageReceived = false;
        _messenger.Register<RecentSolutionsChangedMessage>(this, _ => messageReceived = true);

        // Act
        sut.Remove("/path/to/nonexistent.sln");

        // Assert
        _paths.Verify(p => p.EnsureHomeExists(), Times.Never);
        _file.Verify(f => f.WriteAllText(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        messageReceived.Should().BeFalse();
    }

    [Test]
    public void Remove_WhenPathFound_SavesAndSendsMessage()
    {
        // Arrange
        const string json = """
            {
              "solutions": [
                { "filePath": "/path/to/solution.sln", "openedAt": "2024-01-15T10:30:00Z" }
              ]
            }
            """;

        _file.Setup(f => f.Exists(TestRecentSolutionsPath)).Returns(true);
        _file.Setup(f => f.ReadAllText(TestRecentSolutionsPath)).Returns(json);

        var sut = CreateSut();
        var messageReceived = false;
        _messenger.Register<RecentSolutionsChangedMessage>(this, _ => messageReceived = true);

        // Act
        sut.Remove("/path/to/solution.sln");

        // Assert
        _paths.Verify(p => p.EnsureHomeExists(), Times.Once);
        _file.Verify(f => f.WriteAllText(TestRecentSolutionsPath, It.IsAny<string>()), Times.Once);
        messageReceived.Should().BeTrue();
    }

    #endregion

    #region Clear

    [Test]
    public void Clear_RemovesAllSolutions()
    {
        // Arrange
        const string json = """
            {
              "solutions": [
                { "filePath": "/path/to/first.sln", "openedAt": "2024-01-15T10:30:00Z" },
                { "filePath": "/path/to/second.sln", "openedAt": "2024-01-14T09:00:00Z" }
              ]
            }
            """;

        _file.Setup(f => f.Exists(TestRecentSolutionsPath)).Returns(true);
        _file.Setup(f => f.ReadAllText(TestRecentSolutionsPath)).Returns(json);

        var sut = CreateSut();

        // Act
        sut.Clear();

        // Assert
        sut.RecentSolutions.Should().BeEmpty();
    }

    [Test]
    public void Clear_WhenAlreadyEmpty_DoesNotSaveOrSendMessage()
    {
        // Arrange
        _file.Setup(f => f.Exists(TestRecentSolutionsPath)).Returns(false);

        var sut = CreateSut();
        var messageReceived = false;
        _messenger.Register<RecentSolutionsChangedMessage>(this, _ => messageReceived = true);

        // Act
        sut.Clear();

        // Assert
        _paths.Verify(p => p.EnsureHomeExists(), Times.Never);
        _file.Verify(f => f.WriteAllText(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        messageReceived.Should().BeFalse();
    }

    [Test]
    public void Clear_WhenNotEmpty_SavesAndSendsMessage()
    {
        // Arrange
        const string json = """
            {
              "solutions": [
                { "filePath": "/path/to/solution.sln", "openedAt": "2024-01-15T10:30:00Z" }
              ]
            }
            """;

        _file.Setup(f => f.Exists(TestRecentSolutionsPath)).Returns(true);
        _file.Setup(f => f.ReadAllText(TestRecentSolutionsPath)).Returns(json);

        var sut = CreateSut();
        var messageReceived = false;
        _messenger.Register<RecentSolutionsChangedMessage>(this, _ => messageReceived = true);

        // Act
        sut.Clear();

        // Assert
        _paths.Verify(p => p.EnsureHomeExists(), Times.Once);
        _file.Verify(f => f.WriteAllText(TestRecentSolutionsPath, It.IsAny<string>()), Times.Once);
        messageReceived.Should().BeTrue();
    }

    #endregion
}
