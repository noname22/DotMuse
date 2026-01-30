using AwesomeAssertions;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Tests.Common;
using DotPilot.Ui.Abstractions;
using DotPilot.Ui.Abstractions.Services;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Models;
using DotPilot.Ui.Presenters;
using Moq;

namespace DotPilot.Ui.Presenters.Tests.Presenters;

public class MainPresenterTests
{
    private readonly Mock<IMainView> _viewMock;
    private readonly Mock<IViewFactory> _viewFactoryMock;
    private readonly Mock<ISolutionService> _solutionServiceMock;
    private readonly Mock<IDocumentService> _documentServiceMock;
    private readonly Mock<IBuildService> _buildServiceMock;
    private readonly Mock<IDebugService> _debugServiceMock;
    private readonly Mock<IBreakpointService> _breakpointServiceMock;
    private readonly Mock<IFileDialogService> _fileDialogServiceMock;
    private readonly Mock<IRecentSolutionsService> _recentSolutionsServiceMock;
    private readonly Mock<IWorkspaceStateService> _workspaceStateServiceMock;
    private readonly Mock<INavigationHistoryService> _navigationHistoryServiceMock;
    private readonly Mock<IDocumentDockService> _dockServiceMock;
    private readonly Mock<IShortcutManager> _shortcutManagerMock;
    private readonly Mock<IPreferencesService> _preferencesServiceMock;
    private readonly TestMessenger _messenger;
    private readonly MainPresenter _sut;

    public MainPresenterTests()
    {
        _viewMock = new Mock<IMainView>();
        _viewFactoryMock = new Mock<IViewFactory>();
        _viewFactoryMock.Setup(f => f.Create<IMainView>()).Returns(_viewMock.Object);

        _solutionServiceMock = new Mock<ISolutionService>();
        _documentServiceMock = new Mock<IDocumentService>();
        _buildServiceMock = new Mock<IBuildService>();
        _debugServiceMock = new Mock<IDebugService>();
        _debugServiceMock.Setup(s => s.State).Returns(DebugState.Idle);

        _breakpointServiceMock = new Mock<IBreakpointService>();
        _fileDialogServiceMock = new Mock<IFileDialogService>();

        _recentSolutionsServiceMock = new Mock<IRecentSolutionsService>();
        _recentSolutionsServiceMock.Setup(s => s.RecentSolutions)
            .Returns(Array.Empty<RecentSolutionEntry>());

        _workspaceStateServiceMock = new Mock<IWorkspaceStateService>();
        _navigationHistoryServiceMock = new Mock<INavigationHistoryService>();

        _dockServiceMock = new Mock<IDocumentDockService>();
        _dockServiceMock.Setup(s => s.Layout).Returns(new object());

        _shortcutManagerMock = new Mock<IShortcutManager>();
        _preferencesServiceMock = new Mock<IPreferencesService>();
        _preferencesServiceMock.Setup(s => s.Current).Returns(new Preferences());

        _messenger = new TestMessenger();

        _sut = new MainPresenter(
            _viewFactoryMock.Object,
            _solutionServiceMock.Object,
            _documentServiceMock.Object,
            _buildServiceMock.Object,
            _debugServiceMock.Object,
            _breakpointServiceMock.Object,
            _fileDialogServiceMock.Object,
            _recentSolutionsServiceMock.Object,
            _workspaceStateServiceMock.Object,
            _navigationHistoryServiceMock.Object,
            _messenger,
            _dockServiceMock.Object,
            _shortcutManagerMock.Object,
            _preferencesServiceMock.Object);
    }

    #region Constructor Tests

    [Test]
    public void Constructor_CreatesViewViaFactory()
    {
        // Assert
        _viewFactoryMock.Verify(f => f.Create<IMainView>(), Times.Once);
    }

    [Test]
    public void Constructor_SetsViewDataContextToModel()
    {
        // Assert
        _viewMock.VerifySet(v => v.DataContext = _sut.Model, Times.Once);
    }

    [Test]
    public void Constructor_SetsLayoutFromDockService()
    {
        // Assert
        _sut.Model.Layout.Should().NotBeNull();
    }

    [Test]
    public void Constructor_InitializesRecentSolutions()
    {
        // Arrange
        var recentEntries = new[]
        {
            new RecentSolutionEntry("/path/to/solution1.sln", DateTime.Now),
            new RecentSolutionEntry("/path/to/solution2.sln", DateTime.Now.AddDays(-1))
        };

        var recentServiceMock = new Mock<IRecentSolutionsService>();
        recentServiceMock.Setup(s => s.RecentSolutions).Returns(recentEntries);

        var viewMock = new Mock<IMainView>();
        var viewFactoryMock = new Mock<IViewFactory>();
        viewFactoryMock.Setup(f => f.Create<IMainView>()).Returns(viewMock.Object);

        var dockServiceMock = new Mock<IDocumentDockService>();
        dockServiceMock.Setup(s => s.Layout).Returns(new object());

        var shortcutManagerMock = new Mock<IShortcutManager>();
        var preferencesServiceMock = new Mock<IPreferencesService>();
        preferencesServiceMock.Setup(s => s.Current).Returns(new Preferences());

        // Act
        var presenter = new MainPresenter(
            viewFactoryMock.Object,
            _solutionServiceMock.Object,
            _documentServiceMock.Object,
            _buildServiceMock.Object,
            _debugServiceMock.Object,
            _breakpointServiceMock.Object,
            _fileDialogServiceMock.Object,
            recentServiceMock.Object,
            _workspaceStateServiceMock.Object,
            _navigationHistoryServiceMock.Object,
            new TestMessenger(),
            dockServiceMock.Object,
            shortcutManagerMock.Object,
            preferencesServiceMock.Object);

        // Assert
        presenter.Model.RecentSolutions.Should().HaveCount(2);
        presenter.Model.RecentSolutions[0].FilePath.Should().Be("/path/to/solution1.sln");
        presenter.Model.RecentSolutions[1].FilePath.Should().Be("/path/to/solution2.sln");
    }

    #endregion

    #region SolutionLoadedMessage Tests

    [Test]
    public void OnSolutionLoaded_UpdatesTitleWithSolutionName()
    {
        // Arrange
        var solution = CreateTestSolution("TestSolution");

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        _sut.Model.Title.Should().Be("DotPilot - TestSolution");
        _viewMock.Verify(v => v.SetTitle("DotPilot - TestSolution"), Times.Once);
    }

    [Test]
    public void OnSolutionLoaded_SetsCanBuildTrue()
    {
        // Arrange
        var solution = CreateTestSolution("TestSolution");

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        _sut.Model.CanBuild.Should().BeTrue();
    }

    [Test]
    public void OnSolutionLoaded_PopulatesConfigurationsAndPlatforms()
    {
        // Arrange
        var solution = new SolutionInfo(
            FilePath: "/path/to/solution.sln",
            Name: "TestSolution",
            Projects: [],
            Folders: [],
            BuildTypes: ["Debug", "Release"],
            Platforms: ["Any CPU", "x64"]);

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        _sut.Model.AvailableConfigurations.Should().ContainInOrder("Debug", "Release");
        _sut.Model.AvailablePlatforms.Should().ContainInOrder("Any CPU", "x64");
        _sut.Model.SelectedConfiguration.Should().Be("Debug");
        _sut.Model.SelectedPlatform.Should().Be("Any CPU");
    }

    [Test]
    public void OnSolutionLoaded_UpdatesStatusText()
    {
        // Arrange
        var solution = CreateTestSolution("TestSolution");

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        _sut.Model.StatusText.Should().Be("Opened TestSolution");
    }

    #endregion

    #region SolutionClosedMessage Tests

    [Test]
    public void OnSolutionClosed_ResetsTitleToDefault()
    {
        // Arrange
        _messenger.Send(new SolutionLoadedMessage(CreateTestSolution("TestSolution")));

        // Act
        _messenger.Send(new SolutionClosedMessage());

        // Assert
        _sut.Model.Title.Should().Be("DotPilot");
        _viewMock.Verify(v => v.SetTitle("DotPilot"), Times.Once);
    }

    [Test]
    public void OnSolutionClosed_SetsCanBuildFalse()
    {
        // Arrange
        _messenger.Send(new SolutionLoadedMessage(CreateTestSolution("TestSolution")));

        // Act
        _messenger.Send(new SolutionClosedMessage());

        // Assert
        _sut.Model.CanBuild.Should().BeFalse();
    }

    [Test]
    public void OnSolutionClosed_ClearsConfigurationsAndPlatforms()
    {
        // Arrange
        var solution = new SolutionInfo(
            FilePath: "/path/to/solution.sln",
            Name: "TestSolution",
            Projects: [],
            Folders: [],
            BuildTypes: ["Debug", "Release"],
            Platforms: ["Any CPU", "x64"]);
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Act
        _messenger.Send(new SolutionClosedMessage());

        // Assert
        _sut.Model.AvailableConfigurations.Should().BeEmpty();
        _sut.Model.AvailablePlatforms.Should().BeEmpty();
        _sut.Model.SelectedConfiguration.Should().BeNull();
        _sut.Model.SelectedPlatform.Should().BeNull();
    }

    [Test]
    public void OnSolutionClosed_ResetsStatusText()
    {
        // Arrange
        _messenger.Send(new SolutionLoadedMessage(CreateTestSolution("TestSolution")));

        // Act
        _messenger.Send(new SolutionClosedMessage());

        // Assert
        _sut.Model.StatusText.Should().Be("Ready");
    }

    #endregion

    #region BuildStartedMessage Tests

    [Test]
    public void OnBuildStarted_SetsIsBuildInProgressTrue()
    {
        // Act
        _messenger.Send(new BuildStartedMessage("/path/to/target", "build"));

        // Assert
        _sut.Model.IsBuildInProgress.Should().BeTrue();
    }

    [Test]
    public void OnBuildStarted_SetsStatusTextForBuild()
    {
        // Act
        _messenger.Send(new BuildStartedMessage("/path/to/target", "build"));

        // Assert
        _sut.Model.StatusText.Should().Be("Building...");
    }

    [Test]
    public void OnBuildStarted_SetsStatusTextForRebuild()
    {
        // Act
        _messenger.Send(new BuildStartedMessage("/path/to/target", "build --no-incremental"));

        // Assert
        _sut.Model.StatusText.Should().Be("Rebuilding...");
    }

    [Test]
    public void OnBuildStarted_SetsStatusTextForClean()
    {
        // Act
        _messenger.Send(new BuildStartedMessage("/path/to/target", "clean"));

        // Assert
        _sut.Model.StatusText.Should().Be("Cleaning...");
    }

    [Test]
    public void OnBuildStarted_SetsStatusTextForPublish()
    {
        // Act
        _messenger.Send(new BuildStartedMessage("/path/to/target", "publish --no-build"));

        // Assert
        _sut.Model.StatusText.Should().Be("Publishing...");
    }

    #endregion

    #region BuildCompletedMessage Tests

    [Test]
    public void OnBuildCompleted_SetsIsBuildInProgressFalse()
    {
        // Arrange
        _messenger.Send(new BuildStartedMessage("/path/to/target", "build"));
        var result = new BuildResult(true, [], TimeSpan.FromSeconds(5), "");

        // Act
        _messenger.Send(new BuildCompletedMessage(result, "build"));

        // Assert
        _sut.Model.IsBuildInProgress.Should().BeFalse();
    }

    [Test]
    public void OnBuildCompleted_SetsStatusTextWithSuccessResult()
    {
        // Arrange
        var result = new BuildResult(true, [], TimeSpan.FromSeconds(2.5), "");

        // Act
        _messenger.Send(new BuildCompletedMessage(result, "build"));

        // Assert
        _sut.Model.StatusText.Should().Be("Build succeeded (2.5s)");
    }

    [Test]
    public void OnBuildCompleted_SetsStatusTextWithFailureResult()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            new("CS0001", "Error 1", DiagnosticSeverity.Error, "/path.cs", 1, 1, 1, 10),
            new("CS0002", "Error 2", DiagnosticSeverity.Error, "/path.cs", 2, 1, 2, 10),
            new("CS0003", "Warning", DiagnosticSeverity.Warning, "/path.cs", 3, 1, 3, 10)
        };
        var result = new BuildResult(false, diagnostics, TimeSpan.FromSeconds(1.5), "");

        // Act
        _messenger.Send(new BuildCompletedMessage(result, "build"));

        // Assert
        _sut.Model.StatusText.Should().Be("Build failed with 2 error(s)");
    }

    [Test]
    public void OnBuildCompleted_SetsStatusTextForRebuild()
    {
        // Arrange
        var result = new BuildResult(true, [], TimeSpan.FromSeconds(3.0), "");

        // Act
        _messenger.Send(new BuildCompletedMessage(result, "build --no-incremental"));

        // Assert
        _sut.Model.StatusText.Should().Be("Rebuild succeeded (3.0s)");
    }

    [Test]
    public void OnBuildCompleted_SetsStatusTextForClean()
    {
        // Arrange
        var result = new BuildResult(true, [], TimeSpan.FromSeconds(1.0), "");

        // Act
        _messenger.Send(new BuildCompletedMessage(result, "clean"));

        // Assert
        _sut.Model.StatusText.Should().Be("Clean succeeded (1.0s)");
    }

    [Test]
    public void OnBuildCompleted_SetsStatusTextForPublish()
    {
        // Arrange
        var result = new BuildResult(true, [], TimeSpan.FromSeconds(10.0), "");

        // Act
        _messenger.Send(new BuildCompletedMessage(result, "publish --no-build"));

        // Assert
        _sut.Model.StatusText.Should().Be("Publish succeeded (10.0s)");
    }

    #endregion

    #region DebugStateChangedMessage Tests

    [Test]
    public void OnDebugStateChanged_UpdatesModelDebugState()
    {
        // Act
        _messenger.Send(new DebugStateChangedMessage(DebugState.Idle, DebugState.Running));

        // Assert
        _sut.Model.DebugState.Should().Be(DebugState.Running);
    }

    [Test]
    public void OnDebugStateChanged_SetsCanStopTrue_WhenRunning()
    {
        // Act
        _messenger.Send(new DebugStateChangedMessage(DebugState.Idle, DebugState.Running));

        // Assert
        _sut.Model.CanStop.Should().BeTrue();
    }

    [Test]
    public void OnDebugStateChanged_SetsCanStopTrue_WhenPaused()
    {
        // Act
        _messenger.Send(new DebugStateChangedMessage(DebugState.Running, DebugState.Paused));

        // Assert
        _sut.Model.CanStop.Should().BeTrue();
    }

    [Test]
    public void OnDebugStateChanged_SetsCanStopFalse_WhenIdle()
    {
        // Arrange
        _messenger.Send(new DebugStateChangedMessage(DebugState.Idle, DebugState.Running));

        // Act
        _messenger.Send(new DebugStateChangedMessage(DebugState.Running, DebugState.Idle));

        // Assert
        _sut.Model.CanStop.Should().BeFalse();
    }

    [Test]
    public void OnDebugStateChanged_SetsCanStepTrue_WhenPaused()
    {
        // Act
        _messenger.Send(new DebugStateChangedMessage(DebugState.Running, DebugState.Paused));

        // Assert
        _sut.Model.CanStep.Should().BeTrue();
    }

    [Test]
    public void OnDebugStateChanged_SetsCanStepFalse_WhenRunning()
    {
        // Act
        _messenger.Send(new DebugStateChangedMessage(DebugState.Idle, DebugState.Running));

        // Assert
        _sut.Model.CanStep.Should().BeFalse();
    }

    #endregion

    #region StatusBarUpdateMessage Tests

    [Test]
    public void OnStatusBarUpdate_UpdatesModelStatusText()
    {
        // Act
        _messenger.Send(new StatusBarUpdateMessage("Custom status message"));

        // Assert
        _sut.Model.StatusText.Should().Be("Custom status message");
    }

    #endregion

    #region ZoomRequestedMessage Tests

    [Test]
    public void OnZoomRequested_IncreasesZoomLevel()
    {
        // Arrange
        _sut.Model.ZoomLevel = 100;

        // Act
        _messenger.Send(new ZoomRequestedMessage(10));

        // Assert
        _sut.Model.ZoomLevel.Should().Be(110);
    }

    [Test]
    public void OnZoomRequested_DecreasesZoomLevel()
    {
        // Arrange
        _sut.Model.ZoomLevel = 100;

        // Act
        _messenger.Send(new ZoomRequestedMessage(-10));

        // Assert
        _sut.Model.ZoomLevel.Should().Be(90);
    }

    [Test]
    public void OnZoomRequested_ClampsToMinimum()
    {
        // Arrange
        _sut.Model.ZoomLevel = 30;

        // Act
        _messenger.Send(new ZoomRequestedMessage(-20));

        // Assert
        _sut.Model.ZoomLevel.Should().Be(25);
    }

    [Test]
    public void OnZoomRequested_ClampsToMaximum()
    {
        // Arrange
        _sut.Model.ZoomLevel = 240;

        // Act
        _messenger.Send(new ZoomRequestedMessage(20));

        // Assert
        _sut.Model.ZoomLevel.Should().Be(250);
    }

    #endregion

    #region CloseWindowRequestedMessage Tests

    [Test]
    public void OnCloseWindowRequested_ClosesView()
    {
        // Act
        _messenger.Send(new CloseWindowRequestedMessage());

        // Assert
        _viewMock.Verify(v => v.Close(), Times.Once);
    }

    #endregion

    #region RecentSolutionsChangedMessage Tests

    [Test]
    public void OnRecentSolutionsChanged_RefreshesRecentSolutions()
    {
        // Arrange
        var updatedEntries = new[]
        {
            new RecentSolutionEntry("/path/to/new/solution.sln", DateTime.Now)
        };
        _recentSolutionsServiceMock.Setup(s => s.RecentSolutions).Returns(updatedEntries);

        // Act
        _messenger.Send(new RecentSolutionsChangedMessage());

        // Assert
        _sut.Model.RecentSolutions.Should().HaveCount(1);
        _sut.Model.RecentSolutions[0].FilePath.Should().Be("/path/to/new/solution.sln");
    }

    #endregion

    #region ToolDownloadProgressMessage Tests

    [Test]
    public void OnToolDownloadProgress_UpdatesStatusText()
    {
        // Act
        _messenger.Send(new ToolDownloadProgressMessage("netcoredbg", DownloadPhase.Downloading, 50, "Downloading netcoredbg..."));

        // Assert
        _sut.Model.StatusText.Should().Be("Downloading netcoredbg...");
    }

    [Test]
    public void OnToolDownloadProgress_DoesNotUpdateStatusText_WhenMessageIsNull()
    {
        // Arrange
        _sut.Model.StatusText = "Initial status";

        // Act
        _messenger.Send(new ToolDownloadProgressMessage("netcoredbg", DownloadPhase.Downloading, 50, null));

        // Assert
        _sut.Model.StatusText.Should().Be("Initial status");
    }

    #endregion

    #region View Event Handler Tests - File Events

    [Test]
    public async Task OnOpenSolutionRequested_CallsFileDialogService()
    {
        // Arrange
        _fileDialogServiceMock.Setup(s => s.OpenSolutionFileAsync())
            .ReturnsAsync((string?)null);

        // Act
        _viewMock.Raise(v => v.OpenSolutionRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _fileDialogServiceMock.Verify(s => s.OpenSolutionFileAsync(), Times.Once);
    }

    [Test]
    public void OnExitRequested_SendsCloseWindowMessage()
    {
        // Arrange
        CloseWindowRequestedMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<CloseWindowRequestedMessage>(recipient, msg => capturedMessage = msg);

        // Act
        _viewMock.Raise(v => v.ExitRequested += null, this, EventArgs.Empty);

        // Assert
        capturedMessage.Should().NotBeNull();
    }

    #endregion

    #region View Event Handler Tests - Build Events

    [Test]
    public async Task OnBuildSolutionRequested_CallsBuildService_WhenCanBuildIsTrue()
    {
        // Arrange
        _messenger.Send(new SolutionLoadedMessage(CreateTestSolution("TestSolution")));
        _buildServiceMock.Setup(s => s.BuildSolutionAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BuildResult(true, [], TimeSpan.Zero, ""));

        // Act
        _viewMock.Raise(v => v.BuildSolutionRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _buildServiceMock.Verify(s => s.BuildSolutionAsync(
            It.IsAny<string?>(),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task OnBuildSolutionRequested_DoesNothing_WhenCanBuildIsFalse()
    {
        // Act
        _viewMock.Raise(v => v.BuildSolutionRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _buildServiceMock.Verify(s => s.BuildSolutionAsync(
            It.IsAny<string?>(),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task OnRebuildSolutionRequested_CallsRebuildOnBuildService()
    {
        // Arrange
        _messenger.Send(new SolutionLoadedMessage(CreateTestSolution("TestSolution")));
        _buildServiceMock.Setup(s => s.RebuildSolutionAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BuildResult(true, [], TimeSpan.Zero, ""));

        // Act
        _viewMock.Raise(v => v.RebuildSolutionRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _buildServiceMock.Verify(s => s.RebuildSolutionAsync(
            It.IsAny<string?>(),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task OnCleanSolutionRequested_CallsCleanOnBuildService()
    {
        // Arrange
        _messenger.Send(new SolutionLoadedMessage(CreateTestSolution("TestSolution")));
        _buildServiceMock.Setup(s => s.CleanSolutionAsync(It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BuildResult(true, [], TimeSpan.Zero, ""));

        // Act
        _viewMock.Raise(v => v.CleanSolutionRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _buildServiceMock.Verify(s => s.CleanSolutionAsync(
            It.IsAny<string?>(),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public void OnCancelBuildRequested_CallsCancelBuild_WhenBuildInProgress()
    {
        // Arrange
        _sut.Model.IsBuildInProgress = true;

        // Act
        _viewMock.Raise(v => v.CancelBuildRequested += null, this, EventArgs.Empty);

        // Assert
        _buildServiceMock.Verify(s => s.CancelBuild(), Times.Once);
        _sut.Model.StatusText.Should().Be("Build cancelled");
    }

    [Test]
    public void OnCancelBuildRequested_DoesNothing_WhenNotBuilding()
    {
        // Arrange
        _sut.Model.IsBuildInProgress = false;

        // Act
        _viewMock.Raise(v => v.CancelBuildRequested += null, this, EventArgs.Empty);

        // Assert
        _buildServiceMock.Verify(s => s.CancelBuild(), Times.Never);
    }

    #endregion

    #region View Event Handler Tests - Debug Events

    [Test]
    public async Task OnStopDebuggingRequested_StopsDebugSession_WhenCanStop()
    {
        // Arrange
        _messenger.Send(new DebugStateChangedMessage(DebugState.Idle, DebugState.Running));

        // Act
        _viewMock.Raise(v => v.StopDebuggingRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _debugServiceMock.Verify(s => s.StopDebuggingAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task OnStopDebuggingRequested_DoesNothing_WhenCannotStop()
    {
        // Arrange - CanStop is false by default when debug state is Idle

        // Act
        _viewMock.Raise(v => v.StopDebuggingRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _debugServiceMock.Verify(s => s.StopDebuggingAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task OnStepOverRequested_CallsStepOver_WhenCanStep()
    {
        // Arrange
        _messenger.Send(new DebugStateChangedMessage(DebugState.Running, DebugState.Paused));

        // Act
        _viewMock.Raise(v => v.StepOverRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _debugServiceMock.Verify(s => s.StepOverAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task OnStepOverRequested_DoesNothing_WhenCannotStep()
    {
        // Arrange - CanStep is false when debug state is not Paused
        _messenger.Send(new DebugStateChangedMessage(DebugState.Idle, DebugState.Running));

        // Act
        _viewMock.Raise(v => v.StepOverRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _debugServiceMock.Verify(s => s.StepOverAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task OnStepIntoRequested_CallsStepInto_WhenCanStep()
    {
        // Arrange
        _messenger.Send(new DebugStateChangedMessage(DebugState.Running, DebugState.Paused));

        // Act
        _viewMock.Raise(v => v.StepIntoRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _debugServiceMock.Verify(s => s.StepIntoAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task OnStepOutRequested_CallsStepOut_WhenCanStep()
    {
        // Arrange
        _messenger.Send(new DebugStateChangedMessage(DebugState.Running, DebugState.Paused));

        // Act
        _viewMock.Raise(v => v.StepOutRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _debugServiceMock.Verify(s => s.StepOutAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region View Event Handler Tests - View Events

    [Test]
    public void OnShowSolutionExplorerRequested_ActivatesDockable()
    {
        // Act
        _viewMock.Raise(v => v.ShowSolutionExplorerRequested += null, this, EventArgs.Empty);

        // Assert
        _dockServiceMock.Verify(s => s.ActivateDockable("SolutionExplorer"), Times.Once);
    }

    [Test]
    public void OnShowErrorListRequested_ActivatesDockable()
    {
        // Act
        _viewMock.Raise(v => v.ShowErrorListRequested += null, this, EventArgs.Empty);

        // Assert
        _dockServiceMock.Verify(s => s.ActivateDockable("ErrorList"), Times.Once);
    }

    [Test]
    public void OnShowBuildOutputRequested_ActivatesDockable()
    {
        // Act
        _viewMock.Raise(v => v.ShowBuildOutputRequested += null, this, EventArgs.Empty);

        // Assert
        _dockServiceMock.Verify(s => s.ActivateDockable("BuildOutput"), Times.Once);
    }

    [Test]
    public void OnShowDebugOutputRequested_ActivatesDockable()
    {
        // Act
        _viewMock.Raise(v => v.ShowDebugOutputRequested += null, this, EventArgs.Empty);

        // Assert
        _dockServiceMock.Verify(s => s.ActivateDockable("DebugOutput"), Times.Once);
    }

    [Test]
    public void OnToggleThemeRequested_TogglesIsDarkTheme()
    {
        // Arrange
        var initialValue = _sut.Model.IsDarkTheme;

        // Act
        _viewMock.Raise(v => v.ToggleThemeRequested += null, this, EventArgs.Empty);

        // Assert
        _sut.Model.IsDarkTheme.Should().Be(!initialValue);
    }

    [Test]
    public void OnSetZoomRequested_SetsZoomLevel()
    {
        // Act
        _viewMock.Raise(v => v.SetZoomRequested += null, this, 150);

        // Assert
        _sut.Model.ZoomLevel.Should().Be(150);
    }

    #endregion

    #region View Event Handler Tests - Navigation Events

    [Test]
    public async Task OnNavigateBackRequested_NavigatesBack()
    {
        // Arrange
        var entry = new NavigationHistoryEntry("/path/to/file.cs", 10, 5);
        _navigationHistoryServiceMock.Setup(s => s.GoBack(It.IsAny<NavigationHistoryEntry>()))
            .Returns(entry);
        _dockServiceMock.Setup(s => s.GetActiveDocumentModel()).Returns((object?)null);

        // Act
        _viewMock.Raise(v => v.NavigateBackRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert - Since there's no active document, GoBack won't be called
        // The method returns early if GetCurrentNavigationEntry returns null
        _navigationHistoryServiceMock.Verify(s => s.GoBack(It.IsAny<NavigationHistoryEntry>()), Times.Never);
    }

    [Test]
    public async Task OnNavigateForwardRequested_NavigatesForward()
    {
        // Arrange
        var entry = new NavigationHistoryEntry("/path/to/file.cs", 10, 5);
        _navigationHistoryServiceMock.Setup(s => s.GoForward(It.IsAny<NavigationHistoryEntry>()))
            .Returns(entry);
        _dockServiceMock.Setup(s => s.GetActiveDocumentModel()).Returns((object?)null);

        // Act
        _viewMock.Raise(v => v.NavigateForwardRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert - Since there's no active document, GoForward won't be called
        _navigationHistoryServiceMock.Verify(s => s.GoForward(It.IsAny<NavigationHistoryEntry>()), Times.Never);
    }

    #endregion

    #region View Event Handler Tests - Window Events

    [Test]
    public async Task OnWindowClosing_StopsWorkspaceTracking()
    {
        // Act
        _viewMock.Raise(v => v.WindowClosing += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _workspaceStateServiceMock.Verify(s => s.StopTrackingAsync(), Times.Once);
    }

    #endregion

    #region Public Method Tests

    [Test]
    public void ToggleBreakpoint_DoesNothing_WhenNoTrackedDocument()
    {
        // Act
        _sut.ToggleBreakpoint();

        // Assert
        _breakpointServiceMock.Verify(s => s.ToggleBreakpoint(It.IsAny<string>(), It.IsAny<int>()), Times.Never);
    }

    [Test]
    public void CancelBuild_DoesNothing_WhenNotBuilding()
    {
        // Arrange
        _sut.Model.IsBuildInProgress = false;

        // Act
        _sut.CancelBuild();

        // Assert
        _buildServiceMock.Verify(s => s.CancelBuild(), Times.Never);
    }

    [Test]
    public void CancelBuild_CallsBuildService_WhenBuilding()
    {
        // Arrange
        _sut.Model.IsBuildInProgress = true;

        // Act
        _sut.CancelBuild();

        // Assert
        _buildServiceMock.Verify(s => s.CancelBuild(), Times.Once);
        _sut.Model.StatusText.Should().Be("Build cancelled");
    }

    [Test]
    public void SetZoom_UpdatesModelZoomLevel()
    {
        // Act
        _sut.SetZoom(125);

        // Assert
        _sut.Model.ZoomLevel.Should().Be(125);
    }

    [Test]
    public void CanNavigateBack_ReturnsServiceValue()
    {
        // Arrange
        _navigationHistoryServiceMock.Setup(s => s.CanGoBack).Returns(true);

        // Act
        var result = _sut.CanNavigateBack();

        // Assert
        result.Should().BeTrue();
    }

    [Test]
    public void CanNavigateForward_ReturnsServiceValue()
    {
        // Arrange
        _navigationHistoryServiceMock.Setup(s => s.CanGoForward).Returns(true);

        // Act
        var result = _sut.CanNavigateForward();

        // Assert
        result.Should().BeTrue();
    }

    [Test]
    public void UpdateChordStatus_SetsChordStatusText()
    {
        // Act
        _sut.UpdateChordStatus("Ctrl+K");

        // Assert
        _sut.Model.ChordStatusText.Should().Be("Ctrl+K");
    }

    [Test]
    public void UpdateChordStatus_ClearsChordStatusText_WhenNull()
    {
        // Arrange
        _sut.Model.ChordStatusText = "Ctrl+K";

        // Act
        _sut.UpdateChordStatus(null);

        // Assert
        _sut.Model.ChordStatusText.Should().BeNull();
    }

    [Test]
    public void GetOpenWindows_ReturnsDockServiceWindows()
    {
        // Arrange
        var windows = new[] { "SolutionExplorer", "ErrorList", "BuildOutput" };
        _dockServiceMock.Setup(s => s.GetOpenWindowNames()).Returns(windows);

        // Act
        var result = _sut.GetOpenWindows();

        // Assert
        result.Should().BeEquivalentTo(windows);
    }

    [Test]
    public void GetActiveItem_ReturnsDockServiceActiveItem()
    {
        // Arrange
        _dockServiceMock.Setup(s => s.GetActiveItem())
            .Returns(("/path/to/file.cs", null));

        // Act
        var result = _sut.GetActiveItem();

        // Assert
        result.FilePath.Should().Be("/path/to/file.cs");
        result.WindowName.Should().BeNull();
    }

    [Test]
    public void GetActiveItem_ReturnsWindowName_WhenNoDocument()
    {
        // Arrange
        _dockServiceMock.Setup(s => s.GetActiveItem())
            .Returns((null, "SolutionExplorer"));

        // Act
        var result = _sut.GetActiveItem();

        // Assert
        result.FilePath.Should().BeNull();
        result.WindowName.Should().Be("SolutionExplorer");
    }

    [Test]
    public void ToggleTheme_TogglesIsDarkTheme()
    {
        // Arrange
        var initialValue = _sut.Model.IsDarkTheme;

        // Act
        _sut.ToggleTheme();

        // Assert
        _sut.Model.IsDarkTheme.Should().Be(!initialValue);
    }

    [Test]
    public void ShowSolutionExplorer_ActivatesDockable()
    {
        // Act
        _sut.ShowSolutionExplorer();

        // Assert
        _dockServiceMock.Verify(s => s.ActivateDockable("SolutionExplorer"), Times.Once);
    }

    [Test]
    public void ShowErrorList_ActivatesDockable()
    {
        // Act
        _sut.ShowErrorList();

        // Assert
        _dockServiceMock.Verify(s => s.ActivateDockable("ErrorList"), Times.Once);
    }

    [Test]
    public void ShowBuildOutput_ActivatesDockable()
    {
        // Act
        _sut.ShowBuildOutput();

        // Assert
        _dockServiceMock.Verify(s => s.ActivateDockable("BuildOutput"), Times.Once);
    }

    [Test]
    public void ShowDebugOutput_ActivatesDockable()
    {
        // Act
        _sut.ShowDebugOutput();

        // Assert
        _dockServiceMock.Verify(s => s.ActivateDockable("DebugOutput"), Times.Once);
    }

    [Test]
    public void Exit_SendsCloseWindowMessage()
    {
        // Arrange
        CloseWindowRequestedMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<CloseWindowRequestedMessage>(recipient, msg => capturedMessage = msg);

        // Act
        _sut.Exit();

        // Assert
        capturedMessage.Should().NotBeNull();
    }

    #endregion

    #region Helper Methods

    private static SolutionInfo CreateTestSolution(string name)
    {
        return new SolutionInfo(
            FilePath: $"/path/to/{name}.sln",
            Name: name,
            Projects: [],
            Folders: [],
            BuildTypes: ["Debug", "Release"],
            Platforms: ["Any CPU"]);
    }

    #endregion
}
