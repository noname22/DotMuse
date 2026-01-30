using AwesomeAssertions;
using DotPilot.Abstractions.Messaging;
using DotPilot.Models;
using DotPilot.Models.Extensions;
using DotPilot.Tests.Common;
using DotPilot.Abstractions.Views;
using DotPilot.Presenters;
using Moq;

namespace DotPilot.Presenters.Tests.Presenters;

public class DebugOutputPresenterTests
{
    private readonly Mock<IOutputView> _viewMock;
    private readonly TestMessenger _messenger;
    private readonly AppModel _appModel;
    private readonly OutputModel _model;
    private readonly DebugOutputPresenter _sut;

    public DebugOutputPresenterTests()
    {
        _viewMock = new Mock<IOutputView>();
        _messenger = new TestMessenger();
        _appModel = new AppModel();
        _model = new OutputModel();

        _sut = new DebugOutputPresenter(
            _viewMock.Object,
            _messenger,
            _appModel,
            _model);
    }

    [Test]
    public void Constructor_SetsModelAsViewDataContext()
    {
        // Assert
        _viewMock.VerifySet(v => v.DataContext = _model, Times.Once);
    }

    [Test]
    public void Constructor_SetsViewTitle()
    {
        // Assert
        _viewMock.VerifySet(v => v.Title = "Debug Output", Times.Once);
    }

    [Test]
    public void Constructor_SetsViewId()
    {
        // Assert
        _viewMock.VerifySet(v => v.Id = "DebugOutput", Times.Once);
    }

    [Test]
    public void ClearRequested_ClearsModelLines()
    {
        // Arrange
        _model.AddLine("some line");
        _model.Lines.Should().NotBeEmpty();

        // Act
        _viewMock.Raise(v => v.ClearRequested += null, EventArgs.Empty);

        // Assert
        _model.Lines.Should().BeEmpty();
    }

    [Test]
    public void OnDebugOutput_AddsLineToModel()
    {
        // Act
        _messenger.Send(new DebugOutputMessage("Debug message from application", OutputCategory.Console));

        // Assert
        _model.Lines.Should().Contain("Debug message from application");
    }

    [Test]
    public void OnDebugOutput_CallsScrollToEnd()
    {
        // Act
        _messenger.Send(new DebugOutputMessage("some output", OutputCategory.Console));

        // Assert
        _viewMock.Verify(v => v.ScrollToEnd(), Times.Once);
    }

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
}
