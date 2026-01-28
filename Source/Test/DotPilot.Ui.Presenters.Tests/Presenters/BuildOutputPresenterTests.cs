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
    private readonly BuildOutputPresenter _presenter;

    public BuildOutputPresenterTests()
    {
        _viewMock = new Mock<IOutputView>();
        _viewFactoryMock = new Mock<IViewFactory>();
        _viewFactoryMock.Setup(f => f.Create<IOutputView>()).Returns(_viewMock.Object);

        _buildServiceMock = new Mock<IBuildService>();

        _dispatcherMock = new Mock<IDispatcher>();
        _dispatcherMock.Setup(d => d.Post(It.IsAny<Action>())).Callback<Action>(action => action());

        _appModel = new AppModel();

        _presenter = new BuildOutputPresenter(
            _viewFactoryMock.Object,
            _buildServiceMock.Object,
            _dispatcherMock.Object,
            _appModel);
    }

    [Test]
    public void Constructor_CreatesViewViaFactory()
    {
        _viewFactoryMock.Verify(f => f.Create<IOutputView>(), Times.Once);
    }

    [Test]
    public void Constructor_SetsModelAsViewDataContext()
    {
        _viewMock.VerifySet(v => v.DataContext = _presenter.Model, Times.Once);
    }

    [Test]
    public void Constructor_SetsViewTitle()
    {
        _viewMock.VerifySet(v => v.Title = "Build Output", Times.Once);
    }

    [Test]
    public void Constructor_SetsViewId()
    {
        _viewMock.VerifySet(v => v.Id = "BuildOutput", Times.Once);
    }

    [Test]
    public void ClearRequested_ClearsModelLines()
    {
        _presenter.Model.AddLine("some line");
        _presenter.Model.Lines.Should().NotBeEmpty();

        _viewMock.Raise(v => v.ClearRequested += null, EventArgs.Empty);

        _presenter.Model.Lines.Should().BeEmpty();
    }

    [Test]
    public void OnBuildStarted_ClearsModelAndAddsHeaderLines()
    {
        _presenter.Model.AddLine("pre-existing line");

        RaiseBuildStarted("/path/to/project.sln");

        _presenter.Model.Lines.Should().HaveCount(2);
        _presenter.Model.Lines[0].Should().Be("Build started: /path/to/project.sln");
        _presenter.Model.Lines[1].Should().Be(new string('-', 60));
    }

    [Test]
    public void OnBuildStarted_SetsIsBuilding_WhenWorkspaceExists()
    {
        _appModel.Workspace = new WorkspaceModel();

        RaiseBuildStarted("/path/to/project.sln");

        _appModel.Workspace.Build.IsBuilding.Should().BeTrue();
    }

    [Test]
    public void OnBuildStarted_ResetsWorkspaceBuildModel_WhenWorkspaceExists()
    {
        _appModel.Workspace = new WorkspaceModel();
        _appModel.Workspace.Build.ErrorCount = 5;
        _appModel.Workspace.Build.WarningCount = 3;

        RaiseBuildStarted("/path/to/project.sln");

        _appModel.Workspace.Build.ErrorCount.Should().Be(0);
        _appModel.Workspace.Build.WarningCount.Should().Be(0);
    }

    [Test]
    public void OnBuildStarted_DoesNotThrow_WhenWorkspaceIsNull()
    {
        _appModel.Workspace = null;

        var act = () => RaiseBuildStarted("/path/to/project.sln");

        act.Should().NotThrow();
    }

    [Test]
    public void OnBuildOutput_AddsLineToModel()
    {
        RaiseBuildOutput("Compiling Program.cs...");

        _presenter.Model.Lines.Should().Contain("Compiling Program.cs...");
    }

    [Test]
    public void OnBuildOutput_CallsScrollToEnd()
    {
        RaiseBuildOutput("some output");

        _viewMock.Verify(v => v.ScrollToEnd(), Times.Once);
    }

    [Test]
    public void OnBuildOutput_AppendsMultipleLines()
    {
        RaiseBuildOutput("Line 1");
        RaiseBuildOutput("Line 2");
        RaiseBuildOutput("Line 3");

        _presenter.Model.Lines.Should().ContainInConsecutiveOrder("Line 1", "Line 2", "Line 3");
    }

    [Test]
    public void OnBuildCompleted_SetsIsBuildingFalse_WhenWorkspaceExists()
    {
        _appModel.Workspace = new WorkspaceModel();
        _appModel.Workspace.Build.IsBuilding = true;

        RaiseBuildCompleted(success: true);

        _appModel.Workspace.Build.IsBuilding.Should().BeFalse();
    }

    [Test]
    public void OnBuildCompleted_SetsLastResultSuccess_WhenBuildSucceeded()
    {
        _appModel.Workspace = new WorkspaceModel();

        RaiseBuildCompleted(success: true);

        _appModel.Workspace.Build.LastResult.Should().Be(BuildResultStatus.Success);
    }

    [Test]
    public void OnBuildCompleted_SetsLastResultFailed_WhenBuildFailed()
    {
        _appModel.Workspace = new WorkspaceModel();

        RaiseBuildCompleted(success: false);

        _appModel.Workspace.Build.LastResult.Should().Be(BuildResultStatus.Failed);
    }

    [Test]
    public void OnBuildCompleted_DoesNotThrow_WhenWorkspaceIsNull()
    {
        _appModel.Workspace = null;

        var act = () => RaiseBuildCompleted(success: true);

        act.Should().NotThrow();
    }

    [Test]
    public void FullBuildLifecycle_ProducesExpectedState()
    {
        _appModel.Workspace = new WorkspaceModel();

        RaiseBuildStarted("/solution/path.sln");
        RaiseBuildOutput("Restoring packages...");
        RaiseBuildOutput("Building project...");
        RaiseBuildOutput("Build succeeded.");
        RaiseBuildCompleted(success: true);

        _appModel.Workspace.Build.IsBuilding.Should().BeFalse();
        _appModel.Workspace.Build.LastResult.Should().Be(BuildResultStatus.Success);

        _presenter.Model.Lines.Should().HaveCount(5);
        _presenter.Model.Lines[0].Should().Be("Build started: /solution/path.sln");
        _presenter.Model.Lines[1].Should().Be(new string('-', 60));
        _presenter.Model.Lines[2].Should().Be("Restoring packages...");
        _presenter.Model.Lines[3].Should().Be("Building project...");
        _presenter.Model.Lines[4].Should().Be("Build succeeded.");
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
