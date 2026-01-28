using AwesomeAssertions;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Threading;
using DotPilot.Abstractions.Views;
using DotPilot.Ui.Models;
using DotPilot.Ui.Presenters.Presenters;
using Moq;

namespace DotPilot.Ui.Presenters.Tests.Presenters;

public class BuildOutputPresenterTests
{
    private readonly Mock<IOutputView> _viewMock;
    private readonly Mock<IViewFactory> _viewFactoryMock;
    private readonly Mock<IBuildService> _buildServiceMock;
    private readonly Mock<IDispatcher> _dispatcherMock;
    private readonly AppModel _appModel;
    private readonly BuildOutputPresenter _sut;

    public BuildOutputPresenterTests()
    {
        _viewMock = new Mock<IOutputView>();
        _viewFactoryMock = new Mock<IViewFactory>();
        _viewFactoryMock.Setup(f => f.Create<IOutputView>()).Returns(_viewMock.Object);

        _buildServiceMock = new Mock<IBuildService>();

        _dispatcherMock = new Mock<IDispatcher>();
        _dispatcherMock.Setup(d => d.Post(It.IsAny<Action>())).Callback<Action>(action => action());

        _appModel = new AppModel();

        _sut = new BuildOutputPresenter(
            _viewFactoryMock.Object,
            _buildServiceMock.Object,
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
        _viewMock.VerifySet(v => v.Title = "Build Output", Times.Once);
    }

    [Test]
    public void Constructor_SetsViewId()
    {
        // Assert
        _viewMock.VerifySet(v => v.Id = "BuildOutput", Times.Once);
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
    public void OnBuildStarted_ClearsModelAndAddsHeaderLines()
    {
        // Arrange
        _sut.Model.AddLine("pre-existing line");

        // Act
        RaiseBuildStarted("/path/to/project.sln");

        // Assert
        _sut.Model.Lines.Should().HaveCount(2);
        _sut.Model.Lines[0].Should().Be("Build started: /path/to/project.sln");
        _sut.Model.Lines[1].Should().Be(new string('-', 60));
    }

    [Test]
    public void OnBuildStarted_SetsIsBuilding_WhenWorkspaceExists()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();

        // Act
        RaiseBuildStarted("/path/to/project.sln");

        // Assert
        _appModel.Workspace.Build.IsBuilding.Should().BeTrue();
    }

    [Test]
    public void OnBuildStarted_ResetsWorkspaceBuildModel_WhenWorkspaceExists()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();
        _appModel.Workspace.Build.ErrorCount = 5;
        _appModel.Workspace.Build.WarningCount = 3;

        // Act
        RaiseBuildStarted("/path/to/project.sln");

        // Assert
        _appModel.Workspace.Build.ErrorCount.Should().Be(0);
        _appModel.Workspace.Build.WarningCount.Should().Be(0);
    }

    [Test]
    public void OnBuildStarted_DoesNotThrow_WhenWorkspaceIsNull()
    {
        // Arrange
        _appModel.Workspace = null;

        // Act & Assert
        var act = () => RaiseBuildStarted("/path/to/project.sln");
        act.Should().NotThrow();
    }

    [Test]
    public void OnBuildOutput_AddsLineToModel()
    {
        // Act
        RaiseBuildOutput("Compiling Program.cs...");

        // Assert
        _sut.Model.Lines.Should().Contain("Compiling Program.cs...");
    }

    [Test]
    public void OnBuildOutput_CallsScrollToEnd()
    {
        // Act
        RaiseBuildOutput("some output");

        // Assert
        _viewMock.Verify(v => v.ScrollToEnd(), Times.Once);
    }

    [Test]
    public void OnBuildOutput_AppendsMultipleLines()
    {
        // Act
        RaiseBuildOutput("Line 1");
        RaiseBuildOutput("Line 2");
        RaiseBuildOutput("Line 3");

        // Assert
        _sut.Model.Lines.Should().ContainInConsecutiveOrder("Line 1", "Line 2", "Line 3");
    }

    [Test]
    public void OnBuildCompleted_SetsIsBuildingFalse_WhenWorkspaceExists()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();
        _appModel.Workspace.Build.IsBuilding = true;

        // Act
        RaiseBuildCompleted(success: true);

        // Assert
        _appModel.Workspace.Build.IsBuilding.Should().BeFalse();
    }

    [Test]
    public void OnBuildCompleted_SetsLastResultSuccess_WhenBuildSucceeded()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();

        // Act
        RaiseBuildCompleted(success: true);

        // Assert
        _appModel.Workspace.Build.LastResult.Should().Be(BuildResultStatus.Success);
    }

    [Test]
    public void OnBuildCompleted_SetsLastResultFailed_WhenBuildFailed()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();

        // Act
        RaiseBuildCompleted(success: false);

        // Assert
        _appModel.Workspace.Build.LastResult.Should().Be(BuildResultStatus.Failed);
    }

    [Test]
    public void OnBuildCompleted_DoesNotThrow_WhenWorkspaceIsNull()
    {
        // Arrange
        _appModel.Workspace = null;

        // Act & Assert
        var act = () => RaiseBuildCompleted(success: true);
        act.Should().NotThrow();
    }

    [Test]
    public void FullBuildLifecycle_ProducesExpectedState()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();

        // Act
        RaiseBuildStarted("/solution/path.sln");
        RaiseBuildOutput("Restoring packages...");
        RaiseBuildOutput("Building project...");
        RaiseBuildOutput("Build succeeded.");
        RaiseBuildCompleted(success: true);

        // Assert
        _appModel.Workspace.Build.IsBuilding.Should().BeFalse();
        _appModel.Workspace.Build.LastResult.Should().Be(BuildResultStatus.Success);

        _sut.Model.Lines.Should().HaveCount(5);
        _sut.Model.Lines[0].Should().Be("Build started: /solution/path.sln");
        _sut.Model.Lines[1].Should().Be(new string('-', 60));
        _sut.Model.Lines[2].Should().Be("Restoring packages...");
        _sut.Model.Lines[3].Should().Be("Building project...");
        _sut.Model.Lines[4].Should().Be("Build succeeded.");
    }

    private void RaiseBuildStarted(string targetPath)
    {
        _buildServiceMock.Raise(s => s.BuildStarted += null,
            new BuildStartedEventArgs(targetPath, "Build"));
    }

    private void RaiseBuildOutput(string message)
    {
        _buildServiceMock.Raise(s => s.BuildOutput += null,
            new BuildOutputEventArgs(message));
    }

    private void RaiseBuildCompleted(bool success)
    {
        var result = new BuildResult(success, [], TimeSpan.FromSeconds(1), "");
        _buildServiceMock.Raise(s => s.BuildCompleted += null,
            new BuildCompletedEventArgs(result, "Build"));
    }
}
