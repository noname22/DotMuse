using AwesomeAssertions;
using DotPilot.Abstractions.Messaging;
using DotPilot.Models;
using DotPilot.Models.Extensions;
using DotPilot.Tests.Common;
using DotPilot.Abstractions.Views;
using DotPilot.Presenters;
using Moq;

namespace DotPilot.Presenters.Tests.Presenters;

public class BuildOutputPresenterTests
{
    private readonly Mock<IOutputView> _viewMock;
    private readonly TestMessenger _messenger;
    private readonly AppModel _appModel;
    private readonly OutputModel _model;
    private readonly BuildOutputPresenter _sut;

    public BuildOutputPresenterTests()
    {
        _viewMock = new Mock<IOutputView>();
        _messenger = new TestMessenger();
        _appModel = new AppModel();
        _model = new OutputModel();

        _sut = new BuildOutputPresenter(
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
        _model.AddLine("some line");
        _model.Lines.Should().NotBeEmpty();

        // Act
        _viewMock.Raise(v => v.ClearRequested += null, EventArgs.Empty);

        // Assert
        _model.Lines.Should().BeEmpty();
    }

    [Test]
    public void OnBuildStarted_ClearsModelAndAddsHeaderLines()
    {
        // Arrange
        _model.AddLine("pre-existing line");

        // Act
        _messenger.Send(new BuildStartedMessage("/path/to/project.sln", "Build"));

        // Assert
        _model.Lines.Should().HaveCount(2);
        _model.Lines[0].Should().Be("Build started: /path/to/project.sln");
        _model.Lines[1].Should().Be(new string('-', 60));
    }

    [Test]
    public void OnBuildStarted_SetsIsBuilding_WhenWorkspaceExists()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();

        // Act
        _messenger.Send(new BuildStartedMessage("/path/to/project.sln", "Build"));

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
        _messenger.Send(new BuildStartedMessage("/path/to/project.sln", "Build"));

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
        var act = () => _messenger.Send(new BuildStartedMessage("/path/to/project.sln", "Build"));
        act.Should().NotThrow();
    }

    [Test]
    public void OnBuildOutput_AddsLineToModel()
    {
        // Act
        _messenger.Send(new BuildOutputMessage("Compiling Program.cs...", false));

        // Assert
        _model.Lines.Should().Contain("Compiling Program.cs...");
    }

    [Test]
    public void OnBuildOutput_CallsScrollToEnd()
    {
        // Act
        _messenger.Send(new BuildOutputMessage("some output", false));

        // Assert
        _viewMock.Verify(v => v.ScrollToEnd(), Times.Once);
    }

    [Test]
    public void OnBuildCompleted_SetsIsBuildingFalse_WhenWorkspaceExists()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();
        _appModel.Workspace.Build.IsBuilding = true;

        // Act
        var result = new BuildResult(true, [], TimeSpan.FromSeconds(1), "");
        _messenger.Send(new BuildCompletedMessage(result, "Build"));

        // Assert
        _appModel.Workspace.Build.IsBuilding.Should().BeFalse();
    }

    [Test]
    public void OnBuildCompleted_SetsLastResultSuccess_WhenBuildSucceeded()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();

        // Act
        var result = new BuildResult(true, [], TimeSpan.FromSeconds(1), "");
        _messenger.Send(new BuildCompletedMessage(result, "Build"));

        // Assert
        _appModel.Workspace.Build.LastResult.Should().Be(BuildResultStatus.Success);
    }

    [Test]
    public void OnBuildCompleted_SetsLastResultFailed_WhenBuildFailed()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();

        // Act
        var result = new BuildResult(false, [], TimeSpan.FromSeconds(1), "");
        _messenger.Send(new BuildCompletedMessage(result, "Build"));

        // Assert
        _appModel.Workspace.Build.LastResult.Should().Be(BuildResultStatus.Failed);
    }

    [Test]
    public void OnBuildCompleted_DoesNotThrow_WhenWorkspaceIsNull()
    {
        // Arrange
        _appModel.Workspace = null;

        // Act & Assert
        var result = new BuildResult(true, [], TimeSpan.FromSeconds(1), "");
        var act = () => _messenger.Send(new BuildCompletedMessage(result, "Build"));
        act.Should().NotThrow();
    }

    [Test]
    public void FullBuildLifecycle_ProducesExpectedState()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();

        // Act
        _messenger.Send(new BuildStartedMessage("/solution/path.sln", "Build"));
        _messenger.Send(new BuildOutputMessage("Restoring packages...", false));
        _messenger.Send(new BuildOutputMessage("Building project...", false));
        _messenger.Send(new BuildOutputMessage("Build succeeded.", false));
        var result = new BuildResult(true, [], TimeSpan.FromSeconds(1), "");
        _messenger.Send(new BuildCompletedMessage(result, "Build"));

        // Assert
        _appModel.Workspace.Build.IsBuilding.Should().BeFalse();
        _appModel.Workspace.Build.LastResult.Should().Be(BuildResultStatus.Success);

        _model.Lines.Should().HaveCount(5);
        _model.Lines[0].Should().Be("Build started: /solution/path.sln");
        _model.Lines[1].Should().Be(new string('-', 60));
        _model.Lines[2].Should().Be("Restoring packages...");
        _model.Lines[3].Should().Be("Building project...");
        _model.Lines[4].Should().Be("Build succeeded.");
    }
}
