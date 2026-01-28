using AwesomeAssertions;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Threading;
using DotPilot.Abstractions.Views;
using DotPilot.Ui.Models;
using DotPilot.Ui.Presenters;
using Moq;

namespace DotPilot.Ui.Presenters.Tests.Presenters;

public class DebugOutputPresenterTests
{
    private readonly Mock<IOutputView> _viewMock;
    private readonly Mock<IViewFactory> _viewFactoryMock;
    private readonly Mock<IDebugService> _debugServiceMock;
    private readonly Mock<IDispatcher> _dispatcherMock;
    private readonly AppModel _appModel;
    private readonly DebugOutputPresenter _sut;

    public DebugOutputPresenterTests()
    {
        _viewMock = new Mock<IOutputView>();
        _viewFactoryMock = new Mock<IViewFactory>();
        _viewFactoryMock.Setup(f => f.Create<IOutputView>()).Returns(_viewMock.Object);

        _debugServiceMock = new Mock<IDebugService>();

        _dispatcherMock = new Mock<IDispatcher>();
        _dispatcherMock.Setup(d => d.Post(It.IsAny<Action>())).Callback<Action>(action => action());

        _appModel = new AppModel();

        _sut = new DebugOutputPresenter(
            _viewFactoryMock.Object,
            _debugServiceMock.Object,
            _dispatcherMock.Object,
            _appModel);
    }

    [Test]
    public void Constructor_CreatesViewViaFactory()
    {
        // Assert
        _viewFactoryMock.Verify(f => f.Create<IOutputView>(), Times.Once);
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
        _sut.Model.AddLine("some line");
        _sut.Model.Lines.Should().NotBeEmpty();

        // Act
        _viewMock.Raise(v => v.ClearRequested += null, EventArgs.Empty);

        // Assert
        _sut.Model.Lines.Should().BeEmpty();
    }

    [Test]
    public void OnDebugOutput_AddsLineToModel()
    {
        // Act
        RaiseDebugOutput("Debug message from application");

        // Assert
        _sut.Model.Lines.Should().Contain("Debug message from application");
    }

    [Test]
    public void OnDebugOutput_CallsScrollToEnd()
    {
        // Act
        RaiseDebugOutput("some output");

        // Assert
        _viewMock.Verify(v => v.ScrollToEnd(), Times.Once);
    }

    [Test]
    public void OnDebugOutput_AppendsMultipleLines()
    {
        // Act
        RaiseDebugOutput("Line 1");
        RaiseDebugOutput("Line 2");
        RaiseDebugOutput("Line 3");

        // Assert
        _sut.Model.Lines.Should().ContainInConsecutiveOrder("Line 1", "Line 2", "Line 3");
    }

    [Test]
    public void OnDebugStateChanged_UpdatesWorkspaceDebugState_WhenWorkspaceExists()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();

        // Act
        RaiseDebugStateChanged(DebugState.Idle, DebugState.Running);

        // Assert
        _appModel.Workspace.Debug.State.Should().Be(DebugState.Running);
    }

    [Test]
    public void OnDebugStateChanged_DoesNotThrow_WhenWorkspaceIsNull()
    {
        // Arrange
        _appModel.Workspace = null;

        // Act & Assert
        var act = () => RaiseDebugStateChanged(DebugState.Idle, DebugState.Running);
        act.Should().NotThrow();
    }

    private void RaiseDebugOutput(string message)
    {
        _debugServiceMock.Raise(s => s.Output += null,
            new DebugOutputEventArgs(message));
    }

    private void RaiseDebugStateChanged(DebugState oldState, DebugState newState)
    {
        _debugServiceMock.Raise(s => s.StateChanged += null,
            new DebugStateChangedEventArgs(oldState, newState));
    }
}
