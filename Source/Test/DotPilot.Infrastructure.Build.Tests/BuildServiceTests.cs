using AwesomeAssertions;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Infrastructure.Build;
using DotPilot.Tests.Common;
using Microsoft.Extensions.Logging;
using Moq;

namespace DotPilot.Infrastructure.Build.Tests;

public sealed class BuildServiceTests : IDisposable
{
    private readonly Mock<ISolutionService> _solutionService = new();
    private readonly TestMessenger _messenger = new();
    private readonly Mock<ILogger<BuildService>> _logger = new();
    private readonly Mock<IProcessRunner> _processRunner = new();
    private readonly BuildService _sut;

    private const string TestSolutionPath = "/path/to/solution.sln";

    public BuildServiceTests()
    {
        var solutionInfo = new SolutionInfo(
            TestSolutionPath,
            "TestSolution",
            [],
            [],
            ["Debug", "Release"],
            ["Any CPU", "x64"]);

        _solutionService.Setup(s => s.CurrentSolution).Returns(solutionInfo);

        _sut = new BuildService(
            _solutionService.Object,
            _messenger,
            _logger.Object,
            _processRunner.Object);
    }

    public void Dispose()
    {
        _sut.Dispose();
    }

    private void SetupProcessRunner(
        int exitCode,
        Action<Action<string>?, Action<string>?>? captureCallbacks = null)
    {
        var processHandle = new Mock<IProcessHandle>();
        processHandle.Setup(p => p.HasExited).Returns(true);
        processHandle.Setup(p => p.ExitCode).Returns(exitCode);
        processHandle.Setup(p => p.WaitForExitAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        _processRunner.Setup(r => r.Start(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string?>(),
            It.IsAny<Action<string>?>(),
            It.IsAny<Action<string>?>()))
            .Callback<string, string, string?, Action<string>?, Action<string>?>(
                (_, _, _, onOutput, onError) => captureCallbacks?.Invoke(onOutput, onError))
            .Returns(processHandle.Object);
    }

    #region BuildSolutionAsync

    [Test]
    public async Task BuildSolutionAsync_ReturnsFailure_WhenNoSolutionLoaded()
    {
        // Arrange
        _solutionService.Setup(s => s.CurrentSolution).Returns((SolutionInfo?)null);

        // Act
        var result = await _sut.BuildSolutionAsync();

        // Assert
        result.Success.Should().BeFalse();
        _processRunner.Verify(
            r => r.Start(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<Action<string>?>(), It.IsAny<Action<string>?>()),
            Times.Never);
    }

    [Test]
    public async Task BuildSolutionAsync_ReturnsSuccess_WhenProcessExitsZero()
    {
        // Arrange
        SetupProcessRunner(exitCode: 0);

        // Act
        var result = await _sut.BuildSolutionAsync();

        // Assert
        result.Success.Should().BeTrue();
    }

    [Test]
    public async Task BuildSolutionAsync_ReturnsFailure_WhenProcessExitsNonZero()
    {
        // Arrange
        SetupProcessRunner(exitCode: 1);

        // Act
        var result = await _sut.BuildSolutionAsync();

        // Assert
        result.Success.Should().BeFalse();
    }

    [Test]
    public async Task BuildSolutionAsync_SendsBuildStartedMessage()
    {
        // Arrange
        SetupProcessRunner(exitCode: 0);

        BuildStartedMessage? receivedMessage = null;
        _messenger.Register<BuildStartedMessage>(this, m => receivedMessage = m);

        // Act
        await _sut.BuildSolutionAsync();

        // Assert
        receivedMessage.Should().NotBeNull();
        receivedMessage!.TargetPath.Should().Be(TestSolutionPath);
        receivedMessage.Command.Should().Be("build");
    }

    [Test]
    public async Task BuildSolutionAsync_SendsBuildOutputMessages()
    {
        // Arrange
        Action<string>? capturedOutputCallback = null;
        Action<string>? capturedErrorCallback = null;

        SetupProcessRunner(exitCode: 0, (onOutput, onError) =>
        {
            capturedOutputCallback = onOutput;
            capturedErrorCallback = onError;
        });

        var receivedMessages = new List<BuildOutputMessage>();
        _messenger.Register<BuildOutputMessage>(this, m => receivedMessages.Add(m));

        // Act
        var task = _sut.BuildSolutionAsync();
        capturedOutputCallback?.Invoke("Build started...");
        capturedErrorCallback?.Invoke("Warning CS0001");
        await task;

        // Assert
        receivedMessages.Should().HaveCount(2);
        receivedMessages[0].Message.Should().Be("Build started...");
        receivedMessages[0].IsError.Should().BeFalse();
        receivedMessages[1].Message.Should().Be("Warning CS0001");
        receivedMessages[1].IsError.Should().BeTrue();
    }

    [Test]
    public async Task BuildSolutionAsync_SendsBuildCompletedMessage()
    {
        // Arrange
        SetupProcessRunner(exitCode: 0);

        BuildCompletedMessage? receivedMessage = null;
        _messenger.Register<BuildCompletedMessage>(this, m => receivedMessage = m);

        // Act
        await _sut.BuildSolutionAsync();

        // Assert
        receivedMessage.Should().NotBeNull();
        receivedMessage!.Result.Success.Should().BeTrue();
        receivedMessage.Command.Should().Be("build");
    }

    [Test]
    public async Task BuildSolutionAsync_PassesConfigurationAndPlatformArgs()
    {
        // Arrange
        string? capturedArguments = null;
        var processHandle = new Mock<IProcessHandle>();
        processHandle.Setup(p => p.HasExited).Returns(true);
        processHandle.Setup(p => p.ExitCode).Returns(0);
        processHandle.Setup(p => p.WaitForExitAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        _processRunner.Setup(r => r.Start(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string?>(),
            It.IsAny<Action<string>?>(),
            It.IsAny<Action<string>?>()))
            .Callback<string, string, string?, Action<string>?, Action<string>?>(
                (_, args, _, _, _) => capturedArguments = args)
            .Returns(processHandle.Object);

        // Act
        await _sut.BuildSolutionAsync(configuration: "Debug", platform: "x64");

        // Assert
        capturedArguments.Should().NotBeNull();
        capturedArguments.Should().Contain("-c Debug");
        capturedArguments.Should().Contain("-p:Platform=\"x64\"");
    }

    #endregion

    #region BuildProjectAsync

    [Test]
    public async Task BuildProjectAsync_BuildsSpecificProject()
    {
        // Arrange
        const string projectPath = "/path/to/project.csproj";
        string? capturedArguments = null;
        var processHandle = new Mock<IProcessHandle>();
        processHandle.Setup(p => p.HasExited).Returns(true);
        processHandle.Setup(p => p.ExitCode).Returns(0);
        processHandle.Setup(p => p.WaitForExitAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        _processRunner.Setup(r => r.Start(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string?>(),
            It.IsAny<Action<string>?>(),
            It.IsAny<Action<string>?>()))
            .Callback<string, string, string?, Action<string>?, Action<string>?>(
                (_, args, _, _, _) => capturedArguments = args)
            .Returns(processHandle.Object);

        // Act
        await _sut.BuildProjectAsync(projectPath);

        // Assert
        capturedArguments.Should().NotBeNull();
        capturedArguments.Should().Contain(projectPath);
    }

    #endregion

    #region RebuildSolutionAsync

    [Test]
    public async Task RebuildSolutionAsync_PassesNoIncrementalFlag()
    {
        // Arrange
        string? capturedArguments = null;
        var processHandle = new Mock<IProcessHandle>();
        processHandle.Setup(p => p.HasExited).Returns(true);
        processHandle.Setup(p => p.ExitCode).Returns(0);
        processHandle.Setup(p => p.WaitForExitAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        _processRunner.Setup(r => r.Start(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string?>(),
            It.IsAny<Action<string>?>(),
            It.IsAny<Action<string>?>()))
            .Callback<string, string, string?, Action<string>?, Action<string>?>(
                (_, args, _, _, _) => capturedArguments = args)
            .Returns(processHandle.Object);

        // Act
        await _sut.RebuildSolutionAsync();

        // Assert
        capturedArguments.Should().NotBeNull();
        capturedArguments.Should().Contain("--no-incremental");
    }

    #endregion

    #region CleanSolutionAsync

    [Test]
    public async Task CleanSolutionAsync_UsesCleanCommand()
    {
        // Arrange
        string? capturedArguments = null;
        var processHandle = new Mock<IProcessHandle>();
        processHandle.Setup(p => p.HasExited).Returns(true);
        processHandle.Setup(p => p.ExitCode).Returns(0);
        processHandle.Setup(p => p.WaitForExitAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        _processRunner.Setup(r => r.Start(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string?>(),
            It.IsAny<Action<string>?>(),
            It.IsAny<Action<string>?>()))
            .Callback<string, string, string?, Action<string>?, Action<string>?>(
                (_, args, _, _, _) => capturedArguments = args)
            .Returns(processHandle.Object);

        // Act
        await _sut.CleanSolutionAsync();

        // Assert
        capturedArguments.Should().NotBeNull();
        capturedArguments.Should().StartWith("clean ");
    }

    #endregion

    #region PublishSolutionAsync

    [Test]
    public async Task PublishSolutionAsync_ReturnsFailure_WhenBuildFails()
    {
        // Arrange
        SetupProcessRunner(exitCode: 1);

        // Act
        var result = await _sut.PublishSolutionAsync();

        // Assert
        result.Success.Should().BeFalse();
        _processRunner.Verify(
            r => r.Start(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<Action<string>?>(), It.IsAny<Action<string>?>()),
            Times.Once);
    }

    [Test]
    public async Task PublishSolutionAsync_PublishesAfterSuccessfulBuild()
    {
        // Arrange
        var callCount = 0;
        var capturedCommands = new List<string>();
        var processHandle = new Mock<IProcessHandle>();
        processHandle.Setup(p => p.HasExited).Returns(true);
        processHandle.Setup(p => p.ExitCode).Returns(0);
        processHandle.Setup(p => p.WaitForExitAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        _processRunner.Setup(r => r.Start(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string?>(),
            It.IsAny<Action<string>?>(),
            It.IsAny<Action<string>?>()))
            .Callback<string, string, string?, Action<string>?, Action<string>?>(
                (_, args, _, _, _) =>
                {
                    callCount++;
                    capturedCommands.Add(args);
                })
            .Returns(processHandle.Object);

        // Act
        var result = await _sut.PublishSolutionAsync();

        // Assert
        result.Success.Should().BeTrue();
        callCount.Should().Be(2);
        capturedCommands[0].Should().StartWith("build ");
        capturedCommands[1].Should().StartWith("publish --no-build ");
    }

    #endregion

    #region CancelBuild

    [Test]
    public async Task CancelBuild_KillsCurrentProcess()
    {
        // Arrange
        var killCalled = false;
        var tcs = new TaskCompletionSource();
        var processHandle = new Mock<IProcessHandle>();
        processHandle.Setup(p => p.HasExited).Returns(false);
        processHandle.Setup(p => p.ExitCode).Returns(-1);
        processHandle.Setup(p => p.WaitForExitAsync(It.IsAny<CancellationToken>()))
            .Returns(async (CancellationToken ct) =>
            {
                tcs.SetResult();
                await Task.Delay(Timeout.Infinite, ct);
            });
        processHandle.Setup(p => p.Kill()).Callback(() => killCalled = true);

        _processRunner.Setup(r => r.Start(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string?>(),
            It.IsAny<Action<string>?>(),
            It.IsAny<Action<string>?>()))
            .Returns(processHandle.Object);

        // Act
        var buildTask = _sut.BuildSolutionAsync();
        await tcs.Task;
        _sut.CancelBuild();

        try { await buildTask; } catch (OperationCanceledException) { }

        // Assert
        killCalled.Should().BeTrue();
    }

    #endregion

    #region IsBuilding

    [Test]
    public async Task IsBuilding_ReturnsTrueDuringBuild()
    {
        // Arrange
        var tcs = new TaskCompletionSource();
        var processHandle = new Mock<IProcessHandle>();
        processHandle.Setup(p => p.HasExited).Returns(false);
        processHandle.Setup(p => p.WaitForExitAsync(It.IsAny<CancellationToken>()))
            .Returns(async (CancellationToken ct) =>
            {
                tcs.SetResult();
                await Task.Delay(Timeout.Infinite, ct);
            });

        _processRunner.Setup(r => r.Start(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string?>(),
            It.IsAny<Action<string>?>(),
            It.IsAny<Action<string>?>()))
            .Returns(processHandle.Object);

        // Act
        var buildTask = _sut.BuildSolutionAsync();
        await tcs.Task;
        var isBuildingDuringBuild = _sut.IsBuilding;

        _sut.CancelBuild();
        try { await buildTask; } catch (OperationCanceledException) { }

        // Assert
        isBuildingDuringBuild.Should().BeTrue();
    }

    [Test]
    public async Task IsBuilding_ReturnsFalseAfterBuild()
    {
        // Arrange
        SetupProcessRunner(exitCode: 0);

        // Act
        await _sut.BuildSolutionAsync();

        // Assert
        _sut.IsBuilding.Should().BeFalse();
    }

    #endregion
}
