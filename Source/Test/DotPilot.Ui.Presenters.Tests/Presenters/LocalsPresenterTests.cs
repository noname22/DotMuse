using AwesomeAssertions;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Views;
using DotPilot.Core.Messaging;
using DotPilot.Ui.Models;
using DotPilot.Ui.Presenters;
using Moq;

namespace DotPilot.Ui.Presenters.Tests.Presenters;

public class LocalsPresenterTests
{
    private readonly Mock<ILocalsView> _viewMock;
    private readonly Mock<IViewFactory> _viewFactoryMock;
    private readonly Mock<IDebugService> _debugServiceMock;
    private readonly TestMessenger _messenger;
    private readonly AppModel _appModel;
    private readonly LocalsPresenter _sut;

    public LocalsPresenterTests()
    {
        _viewMock = new Mock<ILocalsView>();
        _viewFactoryMock = new Mock<IViewFactory>();
        _viewFactoryMock.Setup(f => f.Create<ILocalsView>()).Returns(_viewMock.Object);

        _debugServiceMock = new Mock<IDebugService>();
        _debugServiceMock
            .Setup(s => s.GetStackFramesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<StackFrame>());
        _debugServiceMock
            .Setup(s => s.GetScopesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Variable>());
        _debugServiceMock
            .Setup(s => s.GetVariablesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Variable>());

        _messenger = new TestMessenger();
        _appModel = new AppModel();

        _sut = new LocalsPresenter(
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
        _viewFactoryMock.Verify(f => f.Create<ILocalsView>(), Times.Once);
    }

    [Test]
    public void Constructor_SetsViewDataContextToModel()
    {
        // Assert
        _viewMock.VerifySet(v => v.DataContext = _sut.Model, Times.Once);
    }

    [Test]
    public void Constructor_SetsViewTitle()
    {
        // Assert
        _viewMock.VerifySet(v => v.Title = "Locals", Times.Once);
    }

    [Test]
    public void Constructor_SetsViewId()
    {
        // Assert
        _viewMock.VerifySet(v => v.Id = "Locals", Times.Once);
    }

    #endregion

    #region OnDebuggerStopped Tests

    [Test]
    public async Task OnDebuggerStopped_GetsStackFramesWithThreadId()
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
    public async Task OnDebuggerStopped_GetsScopesForFirstFrame()
    {
        // Arrange
        var frames = new[]
        {
            new StackFrame(100, "Method1", "/path/file1.cs", 10, 1, "Module1"),
            new StackFrame(200, "Method2", "/path/file2.cs", 20, 2, "Module2"),
        };
        _debugServiceMock
            .Setup(s => s.GetStackFramesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(frames);

        // Act
        _messenger.Send(new DebugStoppedMessage(StopReason.Breakpoint, 1, null));
        await Task.Yield();

        // Assert
        _debugServiceMock.Verify(s => s.GetScopesAsync(100, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task OnDebuggerStopped_FetchesVariablesForScopesWithReference()
    {
        // Arrange
        var frames = new[] { new StackFrame(1, "Method", "/path/file.cs", 10, 1, "Module") };
        var scopes = new[]
        {
            CreateVariable("Locals", "", variablesReference: 10),
            CreateVariable("Arguments", "", variablesReference: 20),
        };
        _debugServiceMock
            .Setup(s => s.GetStackFramesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(frames);
        _debugServiceMock
            .Setup(s => s.GetScopesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(scopes);

        // Act
        _messenger.Send(new DebugStoppedMessage(StopReason.Breakpoint, 1, null));
        await Task.Yield();

        // Assert
        _debugServiceMock.Verify(s => s.GetVariablesAsync(10, It.IsAny<CancellationToken>()), Times.Once);
        _debugServiceMock.Verify(s => s.GetVariablesAsync(20, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task OnDebuggerStopped_PopulatesModelVariables()
    {
        // Arrange
        var frames = new[] { new StackFrame(1, "Method", "/path/file.cs", 10, 1, "Module") };
        var scopes = new[] { CreateVariable("Locals", "", variablesReference: 10) };
        var variables = new[]
        {
            CreateVariable("x", "42"),
            CreateVariable("name", "\"test\"", type: "string"),
        };
        _debugServiceMock
            .Setup(s => s.GetStackFramesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(frames);
        _debugServiceMock
            .Setup(s => s.GetScopesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(scopes);
        _debugServiceMock
            .Setup(s => s.GetVariablesAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(variables);

        // Act
        _messenger.Send(new DebugStoppedMessage(StopReason.Breakpoint, 1, null));
        await Task.Yield();

        // Assert
        _sut.Model.Variables.Should().HaveCount(2);
        _sut.Model.Variables[0].Name.Should().Be("x");
        _sut.Model.Variables[0].Value.Should().Be("42");
        _sut.Model.Variables[1].Name.Should().Be("name");
        _sut.Model.Variables[1].Value.Should().Be("\"test\"");
    }

    [Test]
    public async Task OnDebuggerStopped_SkipsScopesWithZeroReference()
    {
        // Arrange
        var frames = new[] { new StackFrame(1, "Method", "/path/file.cs", 10, 1, "Module") };
        var scopes = new[]
        {
            CreateVariable("EmptyScope", "", variablesReference: 0),
            CreateVariable("Locals", "", variablesReference: 10),
        };
        _debugServiceMock
            .Setup(s => s.GetStackFramesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(frames);
        _debugServiceMock
            .Setup(s => s.GetScopesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(scopes);

        // Act
        _messenger.Send(new DebugStoppedMessage(StopReason.Breakpoint, 1, null));
        await Task.Yield();

        // Assert
        _debugServiceMock.Verify(s => s.GetVariablesAsync(0, It.IsAny<CancellationToken>()), Times.Never);
        _debugServiceMock.Verify(s => s.GetVariablesAsync(10, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task OnDebuggerStopped_HandlesEmptyFramesList()
    {
        // Arrange
        _debugServiceMock
            .Setup(s => s.GetStackFramesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<StackFrame>());

        // Act
        _messenger.Send(new DebugStoppedMessage(StopReason.Breakpoint, 1, null));
        await Task.Yield();

        // Assert
        _debugServiceMock.Verify(s => s.GetScopesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        _sut.Model.Variables.Should().BeEmpty();
    }

    [Test]
    public async Task OnDebuggerStopped_ClearsExistingVariables()
    {
        // Arrange
        _sut.Model.Variables.Add(new VariableModel(CreateVariable("oldVar", "oldValue")));
        var frames = new[] { new StackFrame(1, "Method", "/path/file.cs", 10, 1, "Module") };
        var scopes = new[] { CreateVariable("Locals", "", variablesReference: 10) };
        var variables = new[] { CreateVariable("newVar", "newValue") };
        _debugServiceMock
            .Setup(s => s.GetStackFramesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(frames);
        _debugServiceMock
            .Setup(s => s.GetScopesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(scopes);
        _debugServiceMock
            .Setup(s => s.GetVariablesAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(variables);

        // Act
        _messenger.Send(new DebugStoppedMessage(StopReason.Breakpoint, 1, null));
        await Task.Yield();

        // Assert
        _sut.Model.Variables.Should().HaveCount(1);
        _sut.Model.Variables[0].Name.Should().Be("newVar");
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
    public void OnDebugStateChanged_ClearsVariables_WhenStateIsIdle()
    {
        // Arrange
        _sut.Model.Variables.Add(new VariableModel(CreateVariable("x", "42")));

        // Act
        _messenger.Send(new DebugStateChangedMessage(DebugState.Running, DebugState.Idle));

        // Assert
        _sut.Model.Variables.Should().BeEmpty();
    }

    [Test]
    public void OnDebugStateChanged_DoesNotClearVariables_WhenStateIsNotIdle()
    {
        // Arrange
        _sut.Model.Variables.Add(new VariableModel(CreateVariable("x", "42")));

        // Act
        _messenger.Send(new DebugStateChangedMessage(DebugState.Idle, DebugState.Running));

        // Assert
        _sut.Model.Variables.Should().HaveCount(1);
    }

    #endregion

    #region OnVariableExpanding Tests

    [Test]
    public async Task OnVariableExpanding_FetchesChildVariables()
    {
        // Arrange
        var variable = new VariableModel(CreateVariable("obj", "{...}", variablesReference: 50, hasChildren: true));

        // Act
        RaiseVariableExpanding(variable);
        await Task.Yield();

        // Assert
        _debugServiceMock.Verify(s => s.GetVariablesAsync(50, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task OnVariableExpanding_PopulatesChildrenCollection()
    {
        // Arrange
        var variable = new VariableModel(CreateVariable("obj", "{...}", variablesReference: 50, hasChildren: true));
        var children = new[]
        {
            CreateVariable("child1", "value1"),
            CreateVariable("child2", "value2"),
        };
        _debugServiceMock
            .Setup(s => s.GetVariablesAsync(50, It.IsAny<CancellationToken>()))
            .ReturnsAsync(children);

        // Act
        RaiseVariableExpanding(variable);
        await Task.Yield();

        // Assert
        variable.Children.Should().HaveCount(2);
        variable.Children[0].Name.Should().Be("child1");
        variable.Children[1].Name.Should().Be("child2");
    }

    [Test]
    public async Task OnVariableExpanding_SetsIsExpandedTrue()
    {
        // Arrange
        var variable = new VariableModel(CreateVariable("obj", "{...}", variablesReference: 50, hasChildren: true));
        _debugServiceMock
            .Setup(s => s.GetVariablesAsync(50, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Variable>());

        // Act
        RaiseVariableExpanding(variable);
        await Task.Yield();

        // Assert
        variable.IsExpanded.Should().BeTrue();
    }

    [Test]
    public async Task OnVariableExpanding_DoesNothing_WhenAlreadyExpanded()
    {
        // Arrange
        var variable = new VariableModel(CreateVariable("obj", "{...}", variablesReference: 50, hasChildren: true))
        {
            IsExpanded = true
        };

        // Act
        RaiseVariableExpanding(variable);
        await Task.Yield();

        // Assert
        _debugServiceMock.Verify(s => s.GetVariablesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task OnVariableExpanding_DoesNothing_WhenHasChildrenIsFalse()
    {
        // Arrange
        var variable = new VariableModel(CreateVariable("x", "42", variablesReference: 0, hasChildren: false));

        // Act
        RaiseVariableExpanding(variable);
        await Task.Yield();

        // Assert
        _debugServiceMock.Verify(s => s.GetVariablesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task OnVariableExpanding_ClearsExistingChildren()
    {
        // Arrange
        var variable = new VariableModel(CreateVariable("obj", "{...}", variablesReference: 50, hasChildren: true));
        variable.Children.Add(new VariableModel(CreateVariable("oldChild", "oldValue")));
        var newChildren = new[] { CreateVariable("newChild", "newValue") };
        _debugServiceMock
            .Setup(s => s.GetVariablesAsync(50, It.IsAny<CancellationToken>()))
            .ReturnsAsync(newChildren);

        // Act
        RaiseVariableExpanding(variable);
        await Task.Yield();

        // Assert
        variable.Children.Should().HaveCount(1);
        variable.Children[0].Name.Should().Be("newChild");
    }

    #endregion

    #region Helper Methods

    private void RaiseVariableExpanding(VariableModel variable)
    {
        _viewMock.Raise(v => v.VariableExpanding += null, this, variable);
    }

    private static Variable CreateVariable(
        string name = "var",
        string value = "value",
        string type = "int",
        int variablesReference = 0,
        bool hasChildren = false) => new(name, value, type, variablesReference, hasChildren);

    #endregion
}
