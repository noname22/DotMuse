using AwesomeAssertions;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Tests.Common;
using DotPilot.Ui.Models.Documents;
using Moq;

namespace DotPilot.Ui.Views.Tests.Dock;

public sealed class DotPilotDockFactoryTests : IDisposable
{
    private readonly Mock<IDocumentService> _documentService;
    private readonly TestMessenger _messenger;
    private readonly Mock<IRecentSolutionsService> _recentSolutionsService;
    private readonly TestableDotPilotDockFactory _sut;

    public DotPilotDockFactoryTests()
    {
        _documentService = new Mock<IDocumentService>();
        _messenger = new TestMessenger();
        _recentSolutionsService = new Mock<IRecentSolutionsService>();
        _recentSolutionsService.Setup(x => x.RecentSolutions).Returns([]);

        _sut = new TestableDotPilotDockFactory(
            _documentService.Object,
            _messenger,
            _recentSolutionsService.Object);

        _sut.CreateLayout();
        _sut.Initialize();
    }

    public void Dispose()
    {
    }

    private static CodeEditorDocumentModel CreateDocumentModel(string filePath)
    {
        return new CodeEditorDocumentModel(filePath, "test content");
    }

    #region Document Management

    [Test]
    public void OpenDocument_AddsDocumentToWrappers()
    {
        // Arrange
        var model = CreateDocumentModel("/path/to/file.cs");

        // Act
        _sut.OpenDocument(model);

        // Assert
        _sut.GetDocumentModel("/path/to/file.cs").Should().Be(model);
    }

    [Test]
    public void OpenDocument_ActivatesExistingDocument_WhenAlreadyOpen()
    {
        // Arrange
        var model = CreateDocumentModel("/path/to/file.cs");
        _sut.OpenDocument(model);

        var secondModel = CreateDocumentModel("/path/to/other.cs");
        _sut.OpenDocument(secondModel);

        // Act
        _sut.OpenDocument(model);

        // Assert
        var (filePath, _) = _sut.GetActiveItem();
        filePath.Should().Be("/path/to/file.cs");
        _sut.GetAllDocumentModels().Count().Should().Be(2);
    }

    [Test]
    public void OpenDocument_IsCaseInsensitive()
    {
        // Arrange
        var model = CreateDocumentModel("/path/to/File.cs");
        _sut.OpenDocument(model);

        // Act
        _sut.OpenDocument(model);

        // Assert
        _sut.GetDocumentModel("/path/to/FILE.CS").Should().Be(model);
        _sut.GetAllDocumentModels().Count().Should().Be(1);
    }

    [Test]
    public void CloseDocument_RemovesDocument()
    {
        // Arrange
        var model = CreateDocumentModel("/path/to/file.cs");
        _sut.OpenDocument(model);

        // Act
        _sut.CloseDocument("/path/to/file.cs");

        // Assert
        _sut.GetDocumentModel("/path/to/file.cs").Should().BeNull();
    }

    [Test]
    public void CloseDocument_DoesNothingWhenNotFound()
    {
        // Arrange & Act & Assert - no exception
        _sut.CloseDocument("/nonexistent/file.cs");
    }

    [Test]
    public void CloseAllDocuments_RemovesAllDocuments()
    {
        // Arrange
        _sut.OpenDocument(CreateDocumentModel("/path/to/file1.cs"));
        _sut.OpenDocument(CreateDocumentModel("/path/to/file2.cs"));
        _sut.OpenDocument(CreateDocumentModel("/path/to/file3.cs"));

        // Act
        _sut.CloseAllDocuments();

        // Assert
        _sut.GetAllDocumentModels().Should().BeEmpty();
    }

    [Test]
    public void GetActiveDocumentModel_ReturnsNull_WhenNoActive()
    {
        // Act
        var result = _sut.GetActiveDocumentModel();

        // Assert
        result.Should().BeNull();
    }

    [Test]
    public void GetActiveDocumentModel_ReturnsActiveModel()
    {
        // Arrange
        var model = CreateDocumentModel("/path/to/file.cs");
        _sut.OpenDocument(model);

        // Act
        var result = _sut.GetActiveDocumentModel();

        // Assert
        result.Should().Be(model);
    }

    [Test]
    public void GetDocumentModel_ReturnsNull_WhenNotFound()
    {
        // Act
        var result = _sut.GetDocumentModel("/nonexistent/file.cs");

        // Assert
        result.Should().BeNull();
    }

    [Test]
    public void GetDocumentModel_ReturnsModel_WhenFound()
    {
        // Arrange
        var model = CreateDocumentModel("/path/to/file.cs");
        _sut.OpenDocument(model);

        // Act
        var result = _sut.GetDocumentModel("/path/to/file.cs");

        // Assert
        result.Should().Be(model);
    }

    [Test]
    public void GetDocumentModel_IsCaseInsensitive()
    {
        // Arrange
        var model = CreateDocumentModel("/path/to/File.cs");
        _sut.OpenDocument(model);

        // Act
        var result = _sut.GetDocumentModel("/PATH/TO/FILE.CS");

        // Assert
        result.Should().Be(model);
    }

    [Test]
    public void GetAllDocumentModels_ReturnsEmpty_WhenNoDocuments()
    {
        // Act
        var result = _sut.GetAllDocumentModels();

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public void GetAllDocumentModels_ReturnsAllModels()
    {
        // Arrange
        var model1 = CreateDocumentModel("/path/to/file1.cs");
        var model2 = CreateDocumentModel("/path/to/file2.cs");
        _sut.OpenDocument(model1);
        _sut.OpenDocument(model2);

        // Act
        var result = _sut.GetAllDocumentModels().ToList();

        // Assert
        result.Should().HaveCount(2);
        result.Should().Contain(model1);
        result.Should().Contain(model2);
    }

    #endregion

    #region Window Management

    [Test]
    public void GetOpenWindowNames_ReturnsEmpty_WhenNoWelcome()
    {
        // Act
        var result = _sut.GetOpenWindowNames();

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public void GetOpenWindowNames_ReturnsWelcome_WhenWelcomeOpen()
    {
        // Arrange
        _sut.OpenWindow("welcome");

        // Act
        var result = _sut.GetOpenWindowNames().ToList();

        // Assert
        result.Should().Contain("welcome");
    }

    [Test]
    public void OpenWindow_OpensWelcome()
    {
        // Act
        _sut.OpenWindow("welcome");

        // Assert
        var (_, windowName) = _sut.GetActiveItem();
        windowName.Should().Be("welcome");
    }

    [Test]
    public void OpenWindow_ActivatesExistingWelcome_WhenAlreadyOpen()
    {
        // Arrange
        _sut.OpenWindow("welcome");
        var model = CreateDocumentModel("/path/to/file.cs");
        _sut.OpenDocument(model);

        // Act
        _sut.OpenWindow("welcome");

        // Assert
        var (_, windowName) = _sut.GetActiveItem();
        windowName.Should().Be("welcome");
        _sut.GetOpenWindowNames().Count().Should().Be(1);
    }

    [Test]
    public void CloseWindow_ClosesWelcome()
    {
        // Arrange
        _sut.OpenWindow("welcome");

        // Act
        _sut.CloseWindow("welcome");

        // Assert
        _sut.GetOpenWindowNames().Should().BeEmpty();
    }

    [Test]
    public void CloseWindow_DoesNothingForUnknownWindow()
    {
        // Act & Assert - no exception
        _sut.CloseWindow("unknown");
    }

    #endregion

    #region Active Item Management

    [Test]
    public void GetActiveItem_ReturnsNulls_WhenNoActive()
    {
        // Act
        var (filePath, windowName) = _sut.GetActiveItem();

        // Assert
        filePath.Should().BeNull();
        windowName.Should().BeNull();
    }

    [Test]
    public void GetActiveItem_ReturnsFilePath_ForCodeDocument()
    {
        // Arrange
        var model = CreateDocumentModel("/path/to/file.cs");
        _sut.OpenDocument(model);

        // Act
        var (filePath, windowName) = _sut.GetActiveItem();

        // Assert
        filePath.Should().Be("/path/to/file.cs");
        windowName.Should().BeNull();
    }

    [Test]
    public void GetActiveItem_ReturnsWindowName_ForWelcome()
    {
        // Arrange
        _sut.OpenWindow("welcome");

        // Act
        var (filePath, windowName) = _sut.GetActiveItem();

        // Assert
        filePath.Should().BeNull();
        windowName.Should().Be("welcome");
    }

    [Test]
    public void SetActiveItem_ActivatesDocument_ForSolutionFileUri()
    {
        // Arrange
        var model = CreateDocumentModel("/solution/path/to/file.cs");
        _sut.OpenDocument(model);
        _sut.OpenWindow("welcome");

        // Act
        _sut.SetActiveItem("dotpilot://solution/path/to/file.cs", "/solution");

        // Assert
        var (filePath, _) = _sut.GetActiveItem();
        filePath.Should().Be("/solution/path/to/file.cs");
    }

    [Test]
    public void SetActiveItem_ActivatesWelcome_ForWindowUri()
    {
        // Arrange
        var model = CreateDocumentModel("/path/to/file.cs");
        _sut.OpenDocument(model);
        _sut.OpenWindow("welcome");
        _sut.OpenDocument(model); // Activate document again

        // Act
        _sut.SetActiveItem("dotpilot://windows/welcome", "/solution");

        // Assert
        var (_, windowName) = _sut.GetActiveItem();
        windowName.Should().Be("welcome");
    }

    [Test]
    public void SetActiveItem_DoesNothing_ForInvalidUri()
    {
        // Arrange
        var model = CreateDocumentModel("/path/to/file.cs");
        _sut.OpenDocument(model);

        // Act & Assert - no exception
        _sut.SetActiveItem("invalid-uri", "/solution");

        var (filePath, _) = _sut.GetActiveItem();
        filePath.Should().Be("/path/to/file.cs");
    }

    #endregion

    #region Dockable Activation

    [Test]
    public void ActivateDockable_ActivatesDockable_WhenFound()
    {
        // Arrange
        var model = CreateDocumentModel("/path/to/file.cs");
        _sut.OpenDocument(model);
        _sut.OpenWindow("welcome");

        // Act
        _sut.ActivateDockable(model.Id);

        // Assert
        var (filePath, _) = _sut.GetActiveItem();
        filePath.Should().Be("/path/to/file.cs");
    }

    [Test]
    public void ActivateDockable_DoesNothing_WhenNotFound()
    {
        // Arrange
        var model = CreateDocumentModel("/path/to/file.cs");
        _sut.OpenDocument(model);

        // Act & Assert - no exception
        _sut.ActivateDockable("nonexistent-id");

        var (filePath, _) = _sut.GetActiveItem();
        filePath.Should().Be("/path/to/file.cs");
    }

    #endregion

    #region Message Handling

    [Test]
    public void ActiveDocumentChanged_SendsMessage()
    {
        // Arrange
        var messageReceived = false;
        _messenger.Register<ActiveDocumentChangedMessage>(this, _ => messageReceived = true);

        var model = CreateDocumentModel("/path/to/file.cs");
        _sut.OpenDocument(model);

        // Reset flag - message sent on OpenDocument
        messageReceived = false;

        // Act - Open another document to trigger active change
        var model2 = CreateDocumentModel("/path/to/file2.cs");
        _sut.OpenDocument(model2);

        // Assert
        messageReceived.Should().BeTrue();
    }

    [Test]
    public void RecentSolutionsChanged_UpdatesWelcomeModel()
    {
        // Arrange
        _sut.OpenWindow("welcome");
        var activeModel = _sut.GetActiveDocumentModel() as WelcomeDocumentModel;
        activeModel.Should().NotBeNull();

        var newEntries = new List<RecentSolutionEntry>
        {
            new("/path/to/solution.sln", DateTime.Now)
        };
        _recentSolutionsService.Setup(x => x.RecentSolutions).Returns(newEntries);

        // Act
        _messenger.Send(new RecentSolutionsChangedMessage());

        // Assert
        activeModel!.RecentSolutions.Should().HaveCount(1);
        activeModel.RecentSolutions[0].FilePath.Should().Be("/path/to/solution.sln");
    }

    #endregion

    #region RemoveDockable Override

    [Test]
    public async Task RemoveDockable_CallsCloseDocumentAsync_ForCodeEditor()
    {
        // Arrange
        var model = CreateDocumentModel("/path/to/file.cs");
        _sut.OpenDocument(model);
        var dockable = _sut.DocumentDock!.VisibleDockables![0];

        // Act
        _sut.RemoveDockable(dockable, false);

        // Assert
        await Assert.That(() => _documentService.Verify(x => x.CloseDocumentAsync(model.FilePath, default), Times.Once)).ThrowsNothing();
    }

    [Test]
    public void RemoveDockable_RemovesFromTracking_ForCodeEditor()
    {
        // Arrange
        var model = CreateDocumentModel("/path/to/file.cs");
        _sut.OpenDocument(model);
        var dockable = _sut.DocumentDock!.VisibleDockables![0];

        // Act
        _sut.RemoveDockable(dockable, false);

        // Assert
        _sut.GetDocumentModel("/path/to/file.cs").Should().BeNull();
    }

    #endregion
}
