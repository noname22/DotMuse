using AwesomeAssertions;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Tests.Common;
using DotPilot.Ui.Abstractions;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Models;
using DotPilot.Ui.Presenters;
using Moq;

namespace DotPilot.Ui.Presenters.Tests.Presenters;

public class CallStackPresenterTests
{
    private readonly Mock<ICallStackView> _viewMock;
    private readonly Mock<IViewFactory> _viewFactoryMock;
    private readonly Mock<IDebugService> _debugServiceMock;
    private readonly TestMessenger _messenger;
    private readonly AppModel _appModel;
    private readonly CallStackPresenter _sut;

    public CallStackPresenterTests()
    {
        _viewMock = new Mock<ICallStackView>();
        _viewFactoryMock = new Mock<IViewFactory>();
        _viewFactoryMock.Setup(f => f.Create<ICallStackView>()).Returns(_viewMock.Object);

        _debugServiceMock = new Mock<IDebugService>();
        _debugServiceMock
            .Setup(s => s.GetStackFramesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<StackFrame>());

        _messenger = new TestMessenger();

        _appModel = new AppModel();

        _sut = new CallStackPresenter(
            _viewFactoryMock.Object,
            _debugServiceMock.Object,
            _messenger,
            _appModel);
    }

    #region Constructor Tests

    [Test]
    public void Constructor_CreatesViewViaFactory()
    {
        // Assert
        _viewFactoryMock.Verify(f => f.Create<ICallStackView>(), Times.Once);
    }

    [Test]
    public void Constructor_SetsModelAsViewDataContext()
    {
        // Assert
        _viewMock.VerifySet(v => v.DataContext = _sut.Model, Times.Once);
    }

    [Test]
    public void Constructor_SetsViewTitle()
    {
        // Assert
        _viewMock.VerifySet(v => v.Title = "Call Stack", Times.Once);
    }

    [Test]
    public void Constructor_SetsViewId()
    {
        // Assert
        _viewMock.VerifySet(v => v.Id = "CallStack", Times.Once);
    }

    #endregion

    #region OnFrameDoubleClicked Tests

    [Test]
    public void OnFrameDoubleClicked_SendsNavigateToLocationMessage_WhenFrameHasFilePathAndLine()
    {
        // Arrange
        var frame = CreateStackFrameModel(filePath: "/path/to/file.cs", line: 42, column: 10);
        NavigateToLocationMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<NavigateToLocationMessage>(recipient, msg => capturedMessage = msg);

        // Act
        RaiseFrameDoubleClicked(frame);

        // Assert
        capturedMessage.Should().NotBeNull();
        capturedMessage!.Location.FilePath.Should().Be("/path/to/file.cs");
        capturedMessage.Location.StartLine.Should().Be(42);
        capturedMessage.Location.StartColumn.Should().Be(10);
        capturedMessage.Location.EndLine.Should().Be(42);
        capturedMessage.Location.EndColumn.Should().Be(10);
    }

    [Test]
    public void OnFrameDoubleClicked_UsesColumnOne_WhenColumnIsNull()
    {
        // Arrange
        var frame = CreateStackFrameModel(filePath: "/path/to/file.cs", line: 42, column: null);
        NavigateToLocationMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<NavigateToLocationMessage>(recipient, msg => capturedMessage = msg);

        // Act
        RaiseFrameDoubleClicked(frame);

        // Assert
        capturedMessage.Should().NotBeNull();
        capturedMessage!.Location.StartColumn.Should().Be(1);
        capturedMessage.Location.EndColumn.Should().Be(1);
    }

    [Test]
    public void OnFrameDoubleClicked_DoesNotSendMessage_WhenFilePathIsNull()
    {
        // Arrange
        var frame = CreateStackFrameModel(filePath: null, line: 42);
        NavigateToLocationMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<NavigateToLocationMessage>(recipient, msg => capturedMessage = msg);

        // Act
        RaiseFrameDoubleClicked(frame);

        // Assert
        capturedMessage.Should().BeNull();
    }

    [Test]
    public void OnFrameDoubleClicked_DoesNotSendMessage_WhenLineIsNull()
    {
        // Arrange
        var frame = CreateStackFrameModel(filePath: "/path/to/file.cs", line: null);
        NavigateToLocationMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<NavigateToLocationMessage>(recipient, msg => capturedMessage = msg);

        // Act
        RaiseFrameDoubleClicked(frame);

        // Assert
        capturedMessage.Should().BeNull();
    }

    #endregion

    #region OnDebuggerStopped Tests

    [Test]
    public async Task OnDebuggerStopped_ClearsExistingFrames()
    {
        // Arrange
        var existingFrame = CreateStackFrameModel(filePath: "/old/file.cs", line: 1);
        _sut.Model.Frames.Add(existingFrame);
        _debugServiceMock
            .Setup(s => s.GetStackFramesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<StackFrame>());

        // Act
        _messenger.Send(new DebugStoppedMessage(StopReason.Breakpoint, 1, null));
        await Task.Yield();

        // Assert
        _sut.Model.Frames.Should().BeEmpty();
    }

    [Test]
    public async Task OnDebuggerStopped_CallsGetStackFramesAsync_WithThreadId()
    {
        // Arrange
        const int expectedThreadId = 42;

        // Act
        _messenger.Send(new DebugStoppedMessage(StopReason.Breakpoint, expectedThreadId, null));
        await Task.Yield();

        // Assert
        _debugServiceMock.Verify(s => s.GetStackFramesAsync(expectedThreadId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task OnDebuggerStopped_AddsFramesToModel()
    {
        // Arrange
        var frames = new[]
        {
            new StackFrame(1, "Method1", "/path/file1.cs", 10, 1, "Module1"),
            new StackFrame(2, "Method2", "/path/file2.cs", 20, 2, "Module2"),
        };
        _debugServiceMock
            .Setup(s => s.GetStackFramesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(frames);

        // Act
        _messenger.Send(new DebugStoppedMessage(StopReason.Breakpoint, 1, null));
        await Task.Yield();

        // Assert
        _sut.Model.Frames.Should().HaveCount(2);
        _sut.Model.Frames[0].Name.Should().Be("Method1");
        _sut.Model.Frames[1].Name.Should().Be("Method2");
    }

    [Test]
    public async Task OnDebuggerStopped_SelectsFirstFrame_WhenFramesExist()
    {
        // Arrange
        var frames = new[]
        {
            new StackFrame(1, "Method1", "/path/file1.cs", 10, 1, "Module1"),
            new StackFrame(2, "Method2", "/path/file2.cs", 20, 2, "Module2"),
        };
        _debugServiceMock
            .Setup(s => s.GetStackFramesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(frames);

        // Act
        _messenger.Send(new DebugStoppedMessage(StopReason.Breakpoint, 1, null));
        await Task.Yield();

        // Assert
        _sut.Model.SelectedFrame.Should().NotBeNull();
        _sut.Model.SelectedFrame!.Name.Should().Be("Method1");
    }

    [Test]
    public async Task OnDebuggerStopped_DoesNotSetSelectedFrame_WhenNoFrames()
    {
        // Arrange
        _debugServiceMock
            .Setup(s => s.GetStackFramesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<StackFrame>());
        _sut.Model.SelectedFrame = null;

        // Act
        _messenger.Send(new DebugStoppedMessage(StopReason.Breakpoint, 1, null));
        await Task.Yield();

        // Assert
        _sut.Model.SelectedFrame.Should().BeNull();
    }

    #endregion

    #region OnDebugStateChanged Tests

    [Test]
    public void OnDebugStateChanged_UpdatesWorkspaceDebugState_WhenWorkspaceExists()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();

        // Act
        _messenger.Send(new DebugStateChangedMessage(DebugState.Idle, DebugState.Running));

        // Assert
        _appModel.Workspace.Debug.State.Should().Be(DebugState.Running);
    }

    [Test]
    public void OnDebugStateChanged_DoesNotThrow_WhenWorkspaceIsNull()
    {
        // Arrange
        _appModel.Workspace = null;

        // Act & Assert
        var act = () => _messenger.Send(new DebugStateChangedMessage(DebugState.Idle, DebugState.Running));
        act.Should().NotThrow();
    }

    [Test]
    public void OnDebugStateChanged_ClearsFramesAndSelectedFrame_WhenStateIsIdle()
    {
        // Arrange
        var frame = CreateStackFrameModel(filePath: "/path/file.cs", line: 10);
        _sut.Model.Frames.Add(frame);
        _sut.Model.SelectedFrame = frame;

        // Act
        _messenger.Send(new DebugStateChangedMessage(DebugState.Running, DebugState.Idle));

        // Assert
        _sut.Model.Frames.Should().BeEmpty();
        _sut.Model.SelectedFrame.Should().BeNull();
    }

    #endregion

    #region Helper Methods

    private void RaiseFrameDoubleClicked(StackFrameModel frame)
    {
        _viewMock.Raise(v => v.FrameDoubleClicked += null, this, frame);
    }

    private static StackFrameModel CreateStackFrameModel(string? filePath, int? line, int? column = null)
    {
        return new StackFrameModel(new StackFrame(
            Id: 1,
            Name: "TestMethod",
            FilePath: filePath,
            Line: line,
            Column: column,
            ModuleName: "TestModule"));
    }

    #endregion
}
