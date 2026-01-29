using System.IO.Abstractions;
using AwesomeAssertions;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Services;
using Moq;

namespace DotPilot.Core.Tests.Services;

public sealed class DocumentServiceTests
{
    private readonly Mock<IFileSystem> _fileSystem = new();
    private readonly Mock<IFile> _file = new();
    private readonly DocumentService _sut;

    private const string TestFilePath = "/path/to/document.cs";
    private const string TestFilePath2 = "/path/to/other.cs";
    private const string TestFilePath3 = "/path/to/third.cs";

    public DocumentServiceTests()
    {
        _fileSystem.Setup(fs => fs.File).Returns(_file.Object);
        _sut = new DocumentService(_fileSystem.Object);
    }

    #region Initial State

    [Test]
    public void OpenDocuments_IsEmptyInitially()
    {
        // Assert
        _sut.OpenDocuments.Should().BeEmpty();
    }

    [Test]
    public void ActiveDocument_IsNullInitially()
    {
        // Assert
        _sut.ActiveDocument.Should().BeNull();
    }

    #endregion

    #region OpenDocumentAsync

    [Test]
    public async Task OpenDocumentAsync_CreatesNewDocument()
    {
        // Act
        var document = await _sut.OpenDocumentAsync(TestFilePath);

        // Assert
        _sut.OpenDocuments.Should().HaveCount(1);
        _sut.OpenDocuments[0].Should().BeSameAs(document);
        document.FilePath.Should().Be(TestFilePath);
    }

    [Test]
    public async Task OpenDocumentAsync_ReturnsExistingDocument_WhenAlreadyOpen()
    {
        // Arrange
        var firstDocument = await _sut.OpenDocumentAsync(TestFilePath);

        // Act
        var secondDocument = await _sut.OpenDocumentAsync(TestFilePath);

        // Assert
        secondDocument.Should().BeSameAs(firstDocument);
        _sut.OpenDocuments.Should().HaveCount(1);
    }

    [Test]
    public async Task OpenDocumentAsync_SetsActiveDocument()
    {
        // Act
        var document = await _sut.OpenDocumentAsync(TestFilePath);

        // Assert
        _sut.ActiveDocument.Should().BeSameAs(document);
    }

    [Test]
    public async Task OpenDocumentAsync_RaisesDocumentOpenedEvent()
    {
        // Arrange
        DocumentOpenedEventArgs? eventArgs = null;
        _sut.DocumentOpened += (_, args) => eventArgs = args;

        // Act
        var document = await _sut.OpenDocumentAsync(TestFilePath);

        // Assert
        eventArgs.Should().NotBeNull();
        eventArgs!.Document.Should().BeSameAs(document);
    }

    [Test]
    public async Task OpenDocumentAsync_RaisesActiveDocumentChangedEvent()
    {
        // Arrange
        ActiveDocumentChangedEventArgs? eventArgs = null;
        _sut.ActiveDocumentChanged += (_, args) => eventArgs = args;

        // Act
        var document = await _sut.OpenDocumentAsync(TestFilePath);

        // Assert
        eventArgs.Should().NotBeNull();
        eventArgs!.Document.Should().BeSameAs(document);
    }

    [Test]
    public async Task OpenDocumentAsync_DoesNotRaiseDocumentOpenedEvent_WhenAlreadyOpen()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);
        var eventRaised = false;
        _sut.DocumentOpened += (_, _) => eventRaised = true;

        // Act
        await _sut.OpenDocumentAsync(TestFilePath);

        // Assert
        eventRaised.Should().BeFalse();
    }

    #endregion

    #region CloseDocumentAsync

    [Test]
    public async Task CloseDocumentAsync_RemovesDocument()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);

        // Act
        await _sut.CloseDocumentAsync(TestFilePath);

        // Assert
        _sut.OpenDocuments.Should().BeEmpty();
    }

    [Test]
    public async Task CloseDocumentAsync_DoesNothing_WhenNotFound()
    {
        // Act
        await _sut.CloseDocumentAsync(TestFilePath);

        // Assert
        _sut.OpenDocuments.Should().BeEmpty();
    }

    [Test]
    public async Task CloseDocumentAsync_RaisesDocumentClosedEvent()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);
        DocumentClosedEventArgs? eventArgs = null;
        _sut.DocumentClosed += (_, args) => eventArgs = args;

        // Act
        await _sut.CloseDocumentAsync(TestFilePath);

        // Assert
        eventArgs.Should().NotBeNull();
        eventArgs!.FilePath.Should().Be(TestFilePath);
    }

    [Test]
    public async Task CloseDocumentAsync_SetsActiveToLastDocument_WhenClosingActive()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);
        await _sut.OpenDocumentAsync(TestFilePath2);
        await _sut.OpenDocumentAsync(TestFilePath3);
        _sut.SetActiveDocument(TestFilePath3);

        // Act
        await _sut.CloseDocumentAsync(TestFilePath3);

        // Assert
        _sut.ActiveDocument!.FilePath.Should().Be(TestFilePath2);
    }

    [Test]
    public async Task CloseDocumentAsync_SetsActiveToNull_WhenClosingLastDocument()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);

        // Act
        await _sut.CloseDocumentAsync(TestFilePath);

        // Assert
        _sut.ActiveDocument.Should().BeNull();
    }

    [Test]
    public async Task CloseDocumentAsync_RaisesActiveDocumentChangedEvent_WhenClosingActive()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);
        ActiveDocumentChangedEventArgs? eventArgs = null;
        _sut.ActiveDocumentChanged += (_, args) => eventArgs = args;

        // Act
        await _sut.CloseDocumentAsync(TestFilePath);

        // Assert
        eventArgs.Should().NotBeNull();
        eventArgs!.Document.Should().BeNull();
    }

    [Test]
    public async Task CloseDocumentAsync_DoesNotChangeActive_WhenClosingNonActive()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);
        var activeDocument = await _sut.OpenDocumentAsync(TestFilePath2);
        var eventRaised = false;
        _sut.ActiveDocumentChanged += (_, _) => eventRaised = true;

        // Act
        await _sut.CloseDocumentAsync(TestFilePath);

        // Assert
        _sut.ActiveDocument.Should().BeSameAs(activeDocument);
        eventRaised.Should().BeFalse();
    }

    #endregion

    #region SaveDocumentAsync

    [Test]
    public async Task SaveDocumentAsync_WritesToFileSystem()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);
        const string content = "file content";

        // Act
        await _sut.SaveDocumentAsync(TestFilePath, content);

        // Assert
        _file.Verify(f => f.WriteAllTextAsync(TestFilePath, content, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task SaveDocumentAsync_DoesNothing_WhenNotFound()
    {
        // Act
        await _sut.SaveDocumentAsync(TestFilePath, "content");

        // Assert
        _file.Verify(f => f.WriteAllTextAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task SaveDocumentAsync_RaisesDocumentSavedEvent()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);
        DocumentSavedEventArgs? eventArgs = null;
        _sut.DocumentSaved += (_, args) => eventArgs = args;

        // Act
        await _sut.SaveDocumentAsync(TestFilePath, "content");

        // Assert
        eventArgs.Should().NotBeNull();
        eventArgs!.FilePath.Should().Be(TestFilePath);
    }

    #endregion

    #region SaveAllDocumentsAsync

    [Test]
    public async Task SaveAllDocumentsAsync_SavesDirtyDocuments()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);
        await _sut.OpenDocumentAsync(TestFilePath2);

        string ContentProvider(string path) => $"content for {path}";
        bool IsDirtyProvider(string path) => path == TestFilePath;

        // Act
        await _sut.SaveAllDocumentsAsync(ContentProvider, IsDirtyProvider);

        // Assert
        _file.Verify(f => f.WriteAllTextAsync(TestFilePath, "content for " + TestFilePath, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task SaveAllDocumentsAsync_SkipsNonDirtyDocuments()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);
        await _sut.OpenDocumentAsync(TestFilePath2);

        string ContentProvider(string path) => "content";
        bool IsDirtyProvider(string _) => false;

        // Act
        await _sut.SaveAllDocumentsAsync(ContentProvider, IsDirtyProvider);

        // Assert
        _file.Verify(f => f.WriteAllTextAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task SaveAllDocumentsAsync_SkipsNullContent()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);

        string? ContentProvider(string _) => null;
        bool IsDirtyProvider(string _) => true;

        // Act
        await _sut.SaveAllDocumentsAsync(ContentProvider, IsDirtyProvider);

        // Assert
        _file.Verify(f => f.WriteAllTextAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task SaveAllDocumentsAsync_RaisesDocumentSavedEvent_ForEachSave()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);
        await _sut.OpenDocumentAsync(TestFilePath2);

        var savedPaths = new List<string>();
        _sut.DocumentSaved += (_, args) => savedPaths.Add(args.FilePath);

        string ContentProvider(string _) => "content";
        bool IsDirtyProvider(string _) => true;

        // Act
        await _sut.SaveAllDocumentsAsync(ContentProvider, IsDirtyProvider);

        // Assert
        savedPaths.Should().HaveCount(2);
        savedPaths.Should().Contain(TestFilePath);
        savedPaths.Should().Contain(TestFilePath2);
    }

    #endregion

    #region SetActiveDocument

    [Test]
    public async Task SetActiveDocument_ChangesActiveDocument()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);
        var secondDocument = await _sut.OpenDocumentAsync(TestFilePath2);
        _sut.SetActiveDocument(TestFilePath);

        // Act
        _sut.SetActiveDocument(TestFilePath2);

        // Assert
        _sut.ActiveDocument.Should().BeSameAs(secondDocument);
    }

    [Test]
    public void SetActiveDocument_DoesNothing_WhenNotFound()
    {
        // Arrange
        var eventRaised = false;
        _sut.ActiveDocumentChanged += (_, _) => eventRaised = true;

        // Act
        _sut.SetActiveDocument(TestFilePath);

        // Assert
        _sut.ActiveDocument.Should().BeNull();
        eventRaised.Should().BeFalse();
    }

    [Test]
    public async Task SetActiveDocument_DoesNothing_WhenAlreadyActive()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);
        var eventRaised = false;
        _sut.ActiveDocumentChanged += (_, _) => eventRaised = true;

        // Act
        _sut.SetActiveDocument(TestFilePath);

        // Assert
        eventRaised.Should().BeFalse();
    }

    [Test]
    public async Task SetActiveDocument_RaisesActiveDocumentChangedEvent()
    {
        // Arrange
        await _sut.OpenDocumentAsync(TestFilePath);
        var secondDocument = await _sut.OpenDocumentAsync(TestFilePath2);
        _sut.SetActiveDocument(TestFilePath);

        ActiveDocumentChangedEventArgs? eventArgs = null;
        _sut.ActiveDocumentChanged += (_, args) => eventArgs = args;

        // Act
        _sut.SetActiveDocument(TestFilePath2);

        // Assert
        eventArgs.Should().NotBeNull();
        eventArgs!.Document.Should().BeSameAs(secondDocument);
    }

    #endregion
}
