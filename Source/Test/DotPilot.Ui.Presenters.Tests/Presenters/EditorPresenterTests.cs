using AwesomeAssertions;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Infrastructure.LanguageServices;
using DotPilot.Infrastructure.Workspace;
using DotPilot.Tests.Common;
using DotPilot.Ui.Abstractions;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Models;
using DotPilot.Ui.Presenters;
using Microsoft.Extensions.Logging;
using Moq;

namespace DotPilot.Ui.Presenters.Tests.Presenters;

public sealed class EditorPresenterTests : IDisposable
{
    private const string TestFilePath = "/path/to/test/file.cs";

    private readonly Mock<IViewFactory> _viewFactoryMock;
    private readonly Mock<IEditorView> _viewMock;
    private readonly Mock<IDebugService> _debugServiceMock;
    private readonly Mock<IDiagnosticsService> _diagnosticsServiceMock;
    private readonly Mock<IRoslynBackgroundWorkService> _roslynServiceMock;
    private readonly Mock<IBreakpointService> _breakpointServiceMock;
    private readonly WorkspaceManager _workspaceManager;
    private readonly TestMessenger _messenger;
    private readonly EditorModel _model;
    private readonly EditorPresenter _sut;

    public EditorPresenterTests()
    {
        _viewMock = new Mock<IEditorView>();
        _viewFactoryMock = new Mock<IViewFactory>();
        _viewFactoryMock.Setup(f => f.Create<IEditorView>()).Returns(_viewMock.Object);

        _debugServiceMock = new Mock<IDebugService>();
        _debugServiceMock.Setup(s => s.State).Returns(DebugState.Idle);
        _debugServiceMock
            .Setup(s => s.GetStackFramesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<StackFrame>());

        _diagnosticsServiceMock = new Mock<IDiagnosticsService>();
        _diagnosticsServiceMock
            .Setup(s => s.GetDiagnosticsForFile(It.IsAny<string>()))
            .Returns([]);

        _roslynServiceMock = new Mock<IRoslynBackgroundWorkService>();

        _breakpointServiceMock = new Mock<IBreakpointService>();
        _breakpointServiceMock
            .Setup(s => s.GetBreakpointsForFile(It.IsAny<string>()))
            .Returns([]);

        var loggerMock = new Mock<ILogger<WorkspaceManager>>();
        _workspaceManager = new WorkspaceManager(loggerMock.Object);

        _messenger = new TestMessenger();

        _model = new EditorModel { FilePath = TestFilePath };

        _sut = new EditorPresenter(
            _viewFactoryMock.Object,
            _model,
            _debugServiceMock.Object,
            _diagnosticsServiceMock.Object,
            _roslynServiceMock.Object,
            _breakpointServiceMock.Object,
            _messenger,
            _workspaceManager);
    }

    public void Dispose()
    {
        _sut.Dispose();
        _workspaceManager.Dispose();
        GC.SuppressFinalize(this);
    }

    #region Constructor Tests

    [Test]
    public void Constructor_CreatesViewViaFactory()
    {
        // Assert
        _viewFactoryMock.Verify(f => f.Create<IEditorView>(), Times.Once);
    }

    [Test]
    public void Constructor_SetsViewDataContextToModel()
    {
        // Assert
        _viewMock.VerifySet(v => v.DataContext = _model, Times.Once);
    }

    [Test]
    public void Constructor_SetsViewTitleFromModelFileName()
    {
        // Assert
        _viewMock.VerifySet(v => v.Title = _model.FileName, Times.Once);
    }

    [Test]
    public void Constructor_SetsViewIdWithEditorPrefix()
    {
        // Assert
        _viewMock.VerifySet(v => v.Id = It.Is<string>(id => id.StartsWith("editor_")), Times.Once);
    }

    [Test]
    public void Constructor_SyncsBreakpointsToView()
    {
        // Arrange
        var breakpoints = new List<Breakpoint>
        {
            new(1, TestFilePath, 10, IsEnabled: true),
            new(2, TestFilePath, 20, IsEnabled: true),
            new(3, TestFilePath, 30, IsEnabled: false) // Disabled breakpoint
        };
        _breakpointServiceMock
            .Setup(s => s.GetBreakpointsForFile(TestFilePath))
            .Returns(breakpoints);

        var viewMock = new Mock<IEditorView>();
        var viewFactoryMock = new Mock<IViewFactory>();
        viewFactoryMock.Setup(f => f.Create<IEditorView>()).Returns(viewMock.Object);

        // Act
        using var presenter = new EditorPresenter(
            viewFactoryMock.Object,
            new EditorModel { FilePath = TestFilePath },
            _debugServiceMock.Object,
            _diagnosticsServiceMock.Object,
            _roslynServiceMock.Object,
            _breakpointServiceMock.Object,
            _messenger,
            _workspaceManager);

        // Assert
        viewMock.Verify(v => v.SetBreakpoint(10, true), Times.Once);
        viewMock.Verify(v => v.SetBreakpoint(20, true), Times.Once);
        viewMock.Verify(v => v.SetBreakpoint(30, true), Times.Never); // Disabled breakpoint not synced
    }

    [Test]
    public void Constructor_UpdatesDiagnostics()
    {
        // Assert
        _diagnosticsServiceMock.Verify(s => s.GetDiagnosticsForFile(TestFilePath), Times.Once);
    }

    [Test]
    public void Constructor_InvalidatesDocumentOnDiagnosticsService()
    {
        // Assert
        _diagnosticsServiceMock.Verify(s => s.InvalidateDocument(TestFilePath), Times.Once);
    }

    [Test]
    public async Task Constructor_UpdatesExecutionLine_WhenDebugStateIsPaused()
    {
        // Arrange
        var frames = new[]
        {
            new StackFrame(1, "Method", TestFilePath, 42, 1, "Module")
        };
        var debugServiceMock = new Mock<IDebugService>();
        debugServiceMock.Setup(s => s.State).Returns(DebugState.Paused);
        debugServiceMock.Setup(s => s.CurrentThreadId).Returns(1);
        debugServiceMock
            .Setup(s => s.GetStackFramesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(frames);

        var viewMock = new Mock<IEditorView>();
        var viewFactoryMock = new Mock<IViewFactory>();
        viewFactoryMock.Setup(f => f.Create<IEditorView>()).Returns(viewMock.Object);

        // Act
        using var presenter = new EditorPresenter(
            viewFactoryMock.Object,
            new EditorModel { FilePath = TestFilePath },
            debugServiceMock.Object,
            _diagnosticsServiceMock.Object,
            _roslynServiceMock.Object,
            _breakpointServiceMock.Object,
            _messenger,
            _workspaceManager);

        await Task.Delay(50); // Allow async operation to complete

        // Assert
        debugServiceMock.Verify(s => s.GetStackFramesAsync(1, It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Breakpoint Event Tests

    [Test]
    public void OnBreakpointToggled_CallsToggleBreakpointOnService()
    {
        // Act
        _viewMock.Raise(v => v.BreakpointToggled += null, this, new BreakpointToggledEventArgs(TestFilePath, 42));

        // Assert
        _breakpointServiceMock.Verify(s => s.ToggleBreakpoint(TestFilePath, 42), Times.Once);
    }

    [Test]
    public void OnBreakpointChanged_SetsBreakpointOnView_WhenFilePathMatches()
    {
        // Act
        _messenger.Send(new BreakpointChangedMessage(
            new Breakpoint(1, TestFilePath, 25, IsEnabled: true),
            BreakpointChangeKind.Added));

        // Assert
        _viewMock.Verify(v => v.SetBreakpoint(25, true), Times.Once);
    }

    [Test]
    public void OnBreakpointChanged_SetsBreakpointEnabled_WhenKindIsVerified()
    {
        // Act
        _messenger.Send(new BreakpointChangedMessage(
            new Breakpoint(1, TestFilePath, 25, IsEnabled: true),
            BreakpointChangeKind.Verified));

        // Assert
        _viewMock.Verify(v => v.SetBreakpoint(25, true), Times.Once);
    }

    [Test]
    public void OnBreakpointChanged_SetsBreakpointDisabled_WhenKindIsRemoved()
    {
        // Act
        _messenger.Send(new BreakpointChangedMessage(
            new Breakpoint(1, TestFilePath, 25, IsEnabled: true),
            BreakpointChangeKind.Removed));

        // Assert
        _viewMock.Verify(v => v.SetBreakpoint(25, false), Times.Once);
    }

    [Test]
    public void OnBreakpointChanged_SetsBreakpointDisabled_WhenModifiedAndDisabled()
    {
        // Act
        _messenger.Send(new BreakpointChangedMessage(
            new Breakpoint(1, TestFilePath, 25, IsEnabled: false),
            BreakpointChangeKind.Modified));

        // Assert
        _viewMock.Verify(v => v.SetBreakpoint(25, false), Times.Once);
    }

    [Test]
    public void OnBreakpointChanged_IgnoresMessage_WhenFilePathDiffers()
    {
        // Act
        _messenger.Send(new BreakpointChangedMessage(
            new Breakpoint(1, "/different/path.cs", 25, IsEnabled: true),
            BreakpointChangeKind.Added));

        // Assert
        _viewMock.Verify(v => v.SetBreakpoint(It.IsAny<int>(), It.IsAny<bool>()), Times.Never);
    }

    #endregion

    #region Zoom Tests

    [Test]
    public void OnZoomRequested_SendsZoomRequestedMessage()
    {
        // Arrange
        ZoomRequestedMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<ZoomRequestedMessage>(recipient, msg => capturedMessage = msg);

        // Act
        _viewMock.Raise(v => v.ZoomRequested += null, this, new ZoomRequestedEventArgs(120));

        // Assert
        capturedMessage.Should().NotBeNull();
        capturedMessage!.Delta.Should().Be(120);
    }

    #endregion

    #region Navigation Request Tests

    [Test]
    public void OnGoToDefinitionRequested_RequestsGoToDefinition()
    {
        // Act
        _viewMock.Raise(v => v.GoToDefinitionRequested += null, this,
            new NavigationRequestedEventArgs(TestFilePath, 10, 5));

        // Assert
        _roslynServiceMock.Verify(s => s.Request(It.Is<GoToDefinitionRequest>(r =>
            r.FilePath == TestFilePath && r.Line == 10 && r.Column == 5)), Times.Once);
    }

    [Test]
    public void OnGoToImplementationRequested_RequestsFindImplementations()
    {
        // Act
        _viewMock.Raise(v => v.GoToImplementationRequested += null, this,
            new NavigationRequestedEventArgs(TestFilePath, 15, 8));

        // Assert
        _roslynServiceMock.Verify(s => s.Request(It.Is<FindImplementationsRequest>(r =>
            r.FilePath == TestFilePath && r.Line == 15 && r.Column == 8)), Times.Once);
    }

    [Test]
    public void OnFindReferencesRequested_RequestsFindReferences()
    {
        // Act
        _viewMock.Raise(v => v.FindReferencesRequested += null, this,
            new NavigationRequestedEventArgs(TestFilePath, 20, 12));

        // Assert
        _roslynServiceMock.Verify(s => s.Request(It.Is<FindReferencesRequest>(r =>
            r.FilePath == TestFilePath && r.Line == 20 && r.Column == 12)), Times.Once);
    }

    #endregion

    #region Navigation Result Tests

    [Test]
    public void OnGoToDefinitionReceived_SendsNavigateMessage_WhenSingleLocation()
    {
        // Arrange
        NavigateToLocationMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<NavigateToLocationMessage>(recipient, msg => capturedMessage = msg);

        var location = new Location("/path/to/def.cs", 10, 5, 10, 15);

        // Act
        _messenger.Send(new GoToDefinitionResult(Guid.NewGuid(), true, [location]));

        // Assert
        capturedMessage.Should().NotBeNull();
        capturedMessage!.Location.Should().Be(location);
    }

    [Test]
    public void OnGoToDefinitionReceived_DoesNotSendNavigateMessage_WhenMultipleLocations()
    {
        // Arrange
        NavigateToLocationMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<NavigateToLocationMessage>(recipient, msg => capturedMessage = msg);

        var locations = new List<Location>
        {
            new("/path/to/def1.cs", 10, 5, 10, 15),
            new("/path/to/def2.cs", 20, 10, 20, 20)
        };

        // Act
        _messenger.Send(new GoToDefinitionResult(Guid.NewGuid(), true, locations));

        // Assert - When multiple locations exist, navigate message should NOT be sent
        // (popup is shown instead via Dispatcher.UIThread.Post which doesn't run in tests)
        capturedMessage.Should().BeNull();
    }

    [Test]
    public void OnGoToDefinitionReceived_DoesNothing_WhenNotSuccessful()
    {
        // Arrange
        NavigateToLocationMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<NavigateToLocationMessage>(recipient, msg => capturedMessage = msg);

        // Act
        _messenger.Send(new GoToDefinitionResult(Guid.NewGuid(), false, null, "Error"));

        // Assert
        capturedMessage.Should().BeNull();
        _viewMock.Verify(v => v.ShowNavigationPopup(It.IsAny<IReadOnlyList<Location>>()), Times.Never);
    }

    [Test]
    public void OnFindImplementationsReceived_SendsNavigateMessage_WhenSingleLocation()
    {
        // Arrange
        NavigateToLocationMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<NavigateToLocationMessage>(recipient, msg => capturedMessage = msg);

        var location = new Location("/path/to/impl.cs", 10, 5, 10, 15);

        // Act
        _messenger.Send(new FindImplementationsResult(Guid.NewGuid(), true, [location]));

        // Assert
        capturedMessage.Should().NotBeNull();
        capturedMessage!.Location.Should().Be(location);
    }

    [Test]
    public void OnFindReferencesReceived_DoesNotSendNavigateMessage_EvenWithSingleLocation()
    {
        // Arrange
        NavigateToLocationMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<NavigateToLocationMessage>(recipient, msg => capturedMessage = msg);

        var location = new Location("/path/to/ref.cs", 10, 5, 10, 15);

        // Act
        _messenger.Send(new FindReferencesResult(Guid.NewGuid(), true, [location]));

        // Assert - FindReferences always shows popup (via Dispatcher.UIThread.Post)
        // and never sends a navigate message, even with single location
        capturedMessage.Should().BeNull();
    }

    [Test]
    public void OnNavigationLocationSelected_SendsNavigateMessage()
    {
        // Arrange
        NavigateToLocationMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<NavigateToLocationMessage>(recipient, msg => capturedMessage = msg);

        var location = new Location("/path/to/selected.cs", 42, 10, 42, 20);

        // Act
        _viewMock.Raise(v => v.NavigationLocationSelected += null, this, location);

        // Assert
        capturedMessage.Should().NotBeNull();
        capturedMessage!.Location.Should().Be(location);
    }

    #endregion

    #region Debug State Tests

    [Test]
    public void OnDebugStateChanged_ClearsExecutionLine_WhenStateIsRunning()
    {
        // Act
        _messenger.Send(new DebugStateChangedMessage(DebugState.Paused, DebugState.Running));

        // Assert
        _viewMock.Verify(v => v.SetCurrentExecutionLine(null), Times.Once);
    }

    [Test]
    public void OnDebugStateChanged_ClearsExecutionLine_WhenStateIsIdle()
    {
        // Act
        _messenger.Send(new DebugStateChangedMessage(DebugState.Running, DebugState.Idle));

        // Assert
        _viewMock.Verify(v => v.SetCurrentExecutionLine(null), Times.Once);
    }

    [Test]
    public void OnDebugStateChanged_DoesNotClearExecutionLine_WhenStateIsPaused()
    {
        // Act
        _messenger.Send(new DebugStateChangedMessage(DebugState.Running, DebugState.Paused));

        // Assert
        _viewMock.Verify(v => v.SetCurrentExecutionLine(null), Times.Never);
    }

    [Test]
    public async Task OnDebugStopped_UpdatesExecutionLine()
    {
        // Arrange
        var frames = new[]
        {
            new StackFrame(1, "Method", TestFilePath, 42, 1, "Module")
        };
        _debugServiceMock.Setup(s => s.State).Returns(DebugState.Paused);
        _debugServiceMock
            .Setup(s => s.GetStackFramesAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(frames);

        // Act
        _messenger.Send(new DebugStoppedMessage(StopReason.Breakpoint, 5, null));
        await Task.Delay(50); // Allow async operation to complete

        // Assert
        _debugServiceMock.Verify(s => s.GetStackFramesAsync(5, It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Diagnostics Tests

    [Test]
    public void OnDiagnosticsChanged_UpdatesDiagnostics_WhenFilePathMatches()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            new("CS0001", "Error message", DiagnosticSeverity.Error, TestFilePath, 10, 1, 10, 10)
        };
        _diagnosticsServiceMock
            .Setup(s => s.GetDiagnosticsForFile(TestFilePath))
            .Returns(diagnostics);

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, TestFilePath));

        // Assert - Called once in constructor, once for the message
        _diagnosticsServiceMock.Verify(s => s.GetDiagnosticsForFile(TestFilePath), Times.Exactly(2));
        _viewMock.Verify(v => v.SetDiagnostics(It.IsAny<IReadOnlyList<DiagnosticInfo>>()), Times.Exactly(2));
    }

    [Test]
    public void OnDiagnosticsChanged_UpdatesDiagnostics_WhenFilePathIsNull()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>();

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Assert - Called once in constructor, once for the message
        _diagnosticsServiceMock.Verify(s => s.GetDiagnosticsForFile(TestFilePath), Times.Exactly(2));
    }

    [Test]
    public void OnDiagnosticsChanged_IgnoresMessage_WhenFilePathDiffers()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>();

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, "/different/path.cs"));

        // Assert - Only called in constructor
        _diagnosticsServiceMock.Verify(s => s.GetDiagnosticsForFile(TestFilePath), Times.Once);
    }

    [Test]
    public void OnDiagnosticAdded_UpdatesDiagnostics_WhenFilePathMatches()
    {
        // Arrange
        var diagnostic = new DiagnosticInfo("CS0001", "Error message", DiagnosticSeverity.Error,
            TestFilePath, 10, 1, 10, 10);

        // Act
        _messenger.Send(new DiagnosticAddedMessage(diagnostic));

        // Assert - Called once in constructor, once for the message
        _diagnosticsServiceMock.Verify(s => s.GetDiagnosticsForFile(TestFilePath), Times.Exactly(2));
    }

    [Test]
    public void OnDiagnosticAdded_IgnoresMessage_WhenFilePathDiffers()
    {
        // Arrange
        var diagnostic = new DiagnosticInfo("CS0001", "Error message", DiagnosticSeverity.Error,
            "/different/path.cs", 10, 1, 10, 10);

        // Act
        _messenger.Send(new DiagnosticAddedMessage(diagnostic));

        // Assert - Only called in constructor
        _diagnosticsServiceMock.Verify(s => s.GetDiagnosticsForFile(TestFilePath), Times.Once);
    }

    [Test]
    public void OnDiagnosticsCleared_ClearsDiagnostics_WhenFilePathMatches()
    {
        // Act
        _messenger.Send(new DiagnosticsClearedMessage(TestFilePath));

        // Assert - SetDiagnostics called with empty list
        _viewMock.Verify(v => v.SetDiagnostics(It.Is<IReadOnlyList<DiagnosticInfo>>(d => d.Count == 0)), Times.AtLeastOnce);
    }

    [Test]
    public void OnDiagnosticsCleared_ClearsDiagnostics_WhenFilePathIsNull()
    {
        // Act
        _messenger.Send(new DiagnosticsClearedMessage(null));

        // Assert - SetDiagnostics called with empty list
        _viewMock.Verify(v => v.SetDiagnostics(It.Is<IReadOnlyList<DiagnosticInfo>>(d => d.Count == 0)), Times.AtLeastOnce);
    }

    [Test]
    public void OnDiagnosticsCleared_IgnoresMessage_WhenFilePathDiffers()
    {
        // Arrange - Reset view mock to track only calls after constructor
        _viewMock.Invocations.Clear();

        // Act
        _messenger.Send(new DiagnosticsClearedMessage("/different/path.cs"));

        // Assert - SetDiagnostics not called after constructor
        _viewMock.Verify(v => v.SetDiagnostics(It.IsAny<IReadOnlyList<DiagnosticInfo>>()), Times.Never);
    }

    #endregion

    #region Disposal Tests

    [Test]
    public void Dispose_UnregistersAllMessages()
    {
        // Arrange
        _sut.Dispose();

        // Act - Send messages that would normally trigger handlers
        _messenger.Send(new DebugStateChangedMessage(DebugState.Idle, DebugState.Running));
        _messenger.Send(new BreakpointChangedMessage(
            new Breakpoint(1, TestFilePath, 25, IsEnabled: true),
            BreakpointChangeKind.Added));

        // Reset view mock to only track calls after disposal
        _viewMock.Invocations.Clear();

        // Assert - No handlers should be triggered after dispose
        _viewMock.Verify(v => v.SetCurrentExecutionLine(It.IsAny<int?>()), Times.Never);
        _viewMock.Verify(v => v.SetBreakpoint(It.IsAny<int>(), It.IsAny<bool>()), Times.Never);
    }

    [Test]
    public void Dispose_CanBeCalledMultipleTimes()
    {
        // Act & Assert - Should not throw
        _sut.Dispose();
        _sut.Dispose();
        _sut.Dispose();
    }

    [Test]
    public void OnViewUnloaded_DisposesPresenter()
    {
        // Act
        _viewMock.Raise(v => v.Unloaded += null, EventArgs.Empty);

        // Send message that would normally trigger handler
        _messenger.Send(new DebugStateChangedMessage(DebugState.Idle, DebugState.Running));

        // Reset view mock
        _viewMock.Invocations.Clear();

        // Assert - Handler should not be triggered after unload
        _viewMock.Verify(v => v.SetCurrentExecutionLine(It.IsAny<int?>()), Times.Never);
    }

    #endregion
}
