using System.Text.Json;
using AwesomeAssertions;
using DotPilot.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Messaging;
using DotPilot.Services;
using DotPilot.Tests.Common;
using Microsoft.Extensions.Logging;
using Moq;

namespace DotPilot.Services.Debugging.Tests;

public sealed class DebugServiceTests : IDisposable
{
    private static readonly string[] ExpectedArguments = ["--arg1", "--arg2"];

    private readonly Mock<IBreakpointService> _breakpointService = new();
    private readonly Mock<IToolDownloadService> _toolDownloadService = new();
    private readonly TestMessenger _messenger = new();
    private readonly Mock<IDapClientFactory> _dapClientFactory = new();
    private readonly Mock<IDapClient> _dapClient = new();
    private readonly Mock<ILogger<DebugService>> _logger = new();
    private readonly DebugService _sut;

    private const string TestDebuggerPath = "/path/to/netcoredbg";
    private const string TestProgram = "/path/to/program.dll";
    private const string TestWorkingDirectory = "/path/to";

    public DebugServiceTests()
    {
        _toolDownloadService.Setup(s => s.EnsureToolAvailableAsync("netcoredbg", It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestDebuggerPath);

        _dapClientFactory.Setup(f => f.Create()).Returns(_dapClient.Object);

        _breakpointService.Setup(s => s.Breakpoints).Returns([]);

        _sut = new DebugService(
            _breakpointService.Object,
            _toolDownloadService.Object,
            _messenger,
            _dapClientFactory.Object,
            _logger.Object);
    }

    public void Dispose()
    {
        _sut.Dispose();
    }

    private static DebugConfiguration CreateTestConfiguration(bool stopAtEntry = false)
    {
        return new DebugConfiguration(
            Name: "Test",
            Program: TestProgram,
            WorkingDirectory: TestWorkingDirectory,
            Arguments: [],
            EnvironmentVariables: new Dictionary<string, string>(),
            StopAtEntry: stopAtEntry);
    }

    private void SetupSuccessfulLaunch()
    {
        _dapClient.Setup(c => c.StartAsync(TestDebuggerPath, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _dapClient.Setup(c => c.LaunchAsync(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<IEnumerable<string>>(),
            It.IsAny<IReadOnlyDictionary<string, string>>(),
            It.IsAny<bool>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(default(JsonElement));
        _dapClient.Setup(c => c.ConfigurationDoneAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
    }

    private void RaiseDapEvent(string eventName, JsonElement body)
    {
        // Using Raise intentionally for synchronous test execution.
        // RaiseAsync is not needed since the handler is synchronous.
#pragma warning disable CA1849, S6966
        _dapClient.Raise(c => c.EventReceived += null, _dapClient.Object, new DapEvent(eventName, body));
#pragma warning restore CA1849, S6966
    }

    #region State Machine Tests

    [Test]
    public async Task StartDebuggingAsync_TransitionsFromIdleToStartingToRunning()
    {
        // Arrange
        SetupSuccessfulLaunch();
        var stateChanges = new List<(DebugState Old, DebugState New)>();
        _messenger.Register<DebugStateChangedMessage>(this, m => stateChanges.Add((m.OldState, m.NewState)));

        // Act
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        // Assert
        _sut.State.Should().Be(DebugState.Running);
        stateChanges.Should().HaveCount(2);
        stateChanges[0].Should().Be((DebugState.Idle, DebugState.Starting));
        stateChanges[1].Should().Be((DebugState.Starting, DebugState.Running));
    }

    [Test]
    public async Task StartDebuggingAsync_ThrowsInvalidOperationException_WhenNotIdle()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        // Act
        var act = () => _sut.StartDebuggingAsync(CreateTestConfiguration());

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Debug session already in progress");
    }

    [Test]
    public async Task StopDebuggingAsync_TransitionsToIdle()
    {
        // Arrange
        SetupSuccessfulLaunch();
        _dapClient.Setup(c => c.DisconnectAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _dapClient.Setup(c => c.StopAsync()).Returns(Task.CompletedTask);

        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        var stateChanges = new List<(DebugState Old, DebugState New)>();
        _messenger.Register<DebugStateChangedMessage>(this, m => stateChanges.Add((m.OldState, m.NewState)));

        // Act
        await _sut.StopDebuggingAsync();

        // Assert
        _sut.State.Should().Be(DebugState.Idle);
        stateChanges.Should().Contain((DebugState.Running, DebugState.Stopping));
        stateChanges.Should().Contain((DebugState.Stopping, DebugState.Idle));
    }

    [Test]
    public async Task StopDebuggingAsync_DoesNothing_WhenAlreadyIdle()
    {
        // Arrange
        var stateChanges = new List<DebugStateChangedMessage>();
        _messenger.Register<DebugStateChangedMessage>(this, m => stateChanges.Add(m));

        // Act
        await _sut.StopDebuggingAsync();

        // Assert
        _sut.State.Should().Be(DebugState.Idle);
        stateChanges.Should().BeEmpty();
        _dapClient.Verify(c => c.DisconnectAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region Messaging Tests

    [Test]
    public async Task StartDebuggingAsync_SendsDebugStateChangedMessages()
    {
        // Arrange
        SetupSuccessfulLaunch();
        var receivedMessages = new List<DebugStateChangedMessage>();
        _messenger.Register<DebugStateChangedMessage>(this, m => receivedMessages.Add(m));

        // Act
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        // Assert
        receivedMessages.Should().HaveCount(2);
        receivedMessages[0].OldState.Should().Be(DebugState.Idle);
        receivedMessages[0].NewState.Should().Be(DebugState.Starting);
        receivedMessages[1].OldState.Should().Be(DebugState.Starting);
        receivedMessages[1].NewState.Should().Be(DebugState.Running);
    }

    [Test]
    public async Task OnStoppedEvent_SendsDebugStoppedMessage()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        DebugStoppedMessage? receivedMessage = null;
        _messenger.Register<DebugStoppedMessage>(this, m => receivedMessage = m);

        var body = JsonDocument.Parse("""{"reason": "breakpoint", "threadId": 1, "description": "Hit breakpoint"}""").RootElement;
        var stoppedEvent = new DapEvent("stopped", body);

        // Act
        RaiseDapEvent(stoppedEvent.Event, stoppedEvent.Body);

        // Assert
        receivedMessage.Should().NotBeNull();
        receivedMessage!.Reason.Should().Be(StopReason.Breakpoint);
        receivedMessage.ThreadId.Should().Be(1);
        receivedMessage.Description.Should().Be("Hit breakpoint");
    }

    [Test]
    public async Task OnOutputEvent_SendsDebugOutputMessage()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        DebugOutputMessage? receivedMessage = null;
        _messenger.Register<DebugOutputMessage>(this, m => receivedMessage = m);

        var body = JsonDocument.Parse("""{"output": "Hello, World!\n", "category": "stdout"}""").RootElement;
        var outputEvent = new DapEvent("output", body);

        // Act
        RaiseDapEvent(outputEvent.Event, outputEvent.Body);

        // Assert
        receivedMessage.Should().NotBeNull();
        receivedMessage!.Output.Should().Be("Hello, World!\n");
        receivedMessage.Category.Should().Be(OutputCategory.Stdout);
    }

    #endregion

    #region DapClient Orchestration Tests

    [Test]
    public async Task StartDebuggingAsync_EnsuresDebuggerToolAvailable()
    {
        // Arrange
        SetupSuccessfulLaunch();

        // Act
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        // Assert
        _toolDownloadService.Verify(s => s.EnsureToolAvailableAsync("netcoredbg", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task StartDebuggingAsync_LaunchesWithCorrectConfiguration()
    {
        // Arrange
        SetupSuccessfulLaunch();
        var config = new DebugConfiguration(
            Name: "Test",
            Program: "/app/myapp.dll",
            WorkingDirectory: "/app",
            Arguments: ["--arg1", "--arg2"],
            EnvironmentVariables: new Dictionary<string, string> { ["ENV_VAR"] = "value" },
            StopAtEntry: true);

        // Act
        await _sut.StartDebuggingAsync(config);

        // Assert
        _dapClient.Verify(c => c.LaunchAsync(
            "/app/myapp.dll",
            "/app",
            It.Is<IEnumerable<string>>(args => args.SequenceEqual(ExpectedArguments)),
            It.Is<IReadOnlyDictionary<string, string>>(env => env.ContainsKey("ENV_VAR") && env["ENV_VAR"] == "value"),
            true,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task StartDebuggingAsync_SetsBreakpointsGroupedByFile()
    {
        // Arrange
        SetupSuccessfulLaunch();
        _dapClient.Setup(c => c.SetBreakpointsAsync(It.IsAny<string>(), It.IsAny<IEnumerable<DapBreakpoint>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(default(JsonElement));

        var breakpoints = new List<Breakpoint>
        {
            new(1, "/path/file1.cs", 10, IsEnabled: true),
            new(2, "/path/file1.cs", 20, IsEnabled: true),
            new(3, "/path/file2.cs", 30, IsEnabled: true),
            new(4, "/path/file2.cs", 40, IsEnabled: false)
        };
        _breakpointService.Setup(s => s.Breakpoints).Returns(breakpoints);

        // Act
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        // Assert
        _dapClient.Verify(c => c.SetBreakpointsAsync(
            "/path/file1.cs",
            It.Is<IEnumerable<DapBreakpoint>>(bps => bps.Count() == 2),
            It.IsAny<CancellationToken>()), Times.Once);
        _dapClient.Verify(c => c.SetBreakpointsAsync(
            "/path/file2.cs",
            It.Is<IEnumerable<DapBreakpoint>>(bps => bps.Count() == 1),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task StartDebuggingAsync_CallsConfigurationDoneAfterBreakpoints()
    {
        // Arrange
        SetupSuccessfulLaunch();
        _dapClient.Setup(c => c.SetBreakpointsAsync(It.IsAny<string>(), It.IsAny<IEnumerable<DapBreakpoint>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(default(JsonElement));

        var callOrder = new List<string>();
        _dapClient.Setup(c => c.SetBreakpointsAsync(It.IsAny<string>(), It.IsAny<IEnumerable<DapBreakpoint>>(), It.IsAny<CancellationToken>()))
            .Callback(() => callOrder.Add("setBreakpoints"))
            .ReturnsAsync(default(JsonElement));
        _dapClient.Setup(c => c.ConfigurationDoneAsync(It.IsAny<CancellationToken>()))
            .Callback(() => callOrder.Add("configurationDone"))
            .Returns(Task.CompletedTask);

        var breakpoints = new List<Breakpoint> { new(1, "/path/file.cs", 10, IsEnabled: true) };
        _breakpointService.Setup(s => s.Breakpoints).Returns(breakpoints);

        // Act
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        // Assert
        callOrder.Should().ContainInOrder("setBreakpoints", "configurationDone");
    }

    #endregion

    #region Execution Control Tests

    [Test]
    public async Task ContinueAsync_CallsDapClient_WhenPaused()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        var body = JsonDocument.Parse("""{"reason": "breakpoint", "threadId": 5}""").RootElement;
        RaiseDapEvent("stopped", body);

        _dapClient.Setup(c => c.ContinueAsync(5, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        // Act
        await _sut.ContinueAsync();

        // Assert
        _dapClient.Verify(c => c.ContinueAsync(5, It.IsAny<CancellationToken>()), Times.Once);
        _sut.State.Should().Be(DebugState.Running);
    }

    [Test]
    public async Task ContinueAsync_DoesNothing_WhenNotPaused()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        // Act
        await _sut.ContinueAsync();

        // Assert
        _dapClient.Verify(c => c.ContinueAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task StepOverAsync_CallsDapClientNext_WhenPaused()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        var body = JsonDocument.Parse("""{"reason": "step", "threadId": 3}""").RootElement;
        RaiseDapEvent("stopped", body);

        _dapClient.Setup(c => c.NextAsync(3, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        // Act
        await _sut.StepOverAsync();

        // Assert
        _dapClient.Verify(c => c.NextAsync(3, It.IsAny<CancellationToken>()), Times.Once);
        _sut.State.Should().Be(DebugState.Running);
    }

    [Test]
    public async Task StepIntoAsync_CallsDapClientStepIn_WhenPaused()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        var body = JsonDocument.Parse("""{"reason": "step", "threadId": 7}""").RootElement;
        RaiseDapEvent("stopped", body);

        _dapClient.Setup(c => c.StepInAsync(7, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        // Act
        await _sut.StepIntoAsync();

        // Assert
        _dapClient.Verify(c => c.StepInAsync(7, It.IsAny<CancellationToken>()), Times.Once);
        _sut.State.Should().Be(DebugState.Running);
    }

    [Test]
    public async Task StepOutAsync_CallsDapClientStepOut_WhenPaused()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        var body = JsonDocument.Parse("""{"reason": "step", "threadId": 9}""").RootElement;
        RaiseDapEvent("stopped", body);

        _dapClient.Setup(c => c.StepOutAsync(9, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        // Act
        await _sut.StepOutAsync();

        // Assert
        _dapClient.Verify(c => c.StepOutAsync(9, It.IsAny<CancellationToken>()), Times.Once);
        _sut.State.Should().Be(DebugState.Running);
    }

    [Test]
    public async Task PauseAsync_CallsDapClientPause_WhenRunning()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        var threadsJson = JsonDocument.Parse("""{"threads": [{"id": 1, "name": "Main Thread"}]}""").RootElement;
        _dapClient.Setup(c => c.GetThreadsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(threadsJson);
        _dapClient.Setup(c => c.PauseAsync(1, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        // Act
        await _sut.PauseAsync();

        // Assert
        _dapClient.Verify(c => c.PauseAsync(1, It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Data Retrieval Tests

    [Test]
    public async Task GetThreadsAsync_ReturnsEmptyList_WhenNotDebugging()
    {
        // Act
        var result = await _sut.GetThreadsAsync();

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task GetThreadsAsync_ParsesDapResponse()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        var threadsJson = JsonDocument.Parse("""
            {
                "threads": [
                    {"id": 1, "name": "Main Thread"},
                    {"id": 2, "name": "Worker Thread"}
                ]
            }
            """).RootElement;
        _dapClient.Setup(c => c.GetThreadsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(threadsJson);

        // Act
        var result = await _sut.GetThreadsAsync();

        // Assert
        result.Should().HaveCount(2);
        result[0].Id.Should().Be(1);
        result[0].Name.Should().Be("Main Thread");
        result[1].Id.Should().Be(2);
        result[1].Name.Should().Be("Worker Thread");
    }

    [Test]
    public async Task GetStackFramesAsync_ReturnsEmptyList_WhenNotPaused()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        // Act
        var result = await _sut.GetStackFramesAsync(1);

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task GetStackFramesAsync_ParsesDapResponse()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        var body = JsonDocument.Parse("""{"reason": "breakpoint", "threadId": 1}""").RootElement;
        RaiseDapEvent("stopped", body);

        var stackTraceJson = JsonDocument.Parse("""
            {
                "stackFrames": [
                    {"id": 100, "name": "MyMethod", "source": {"path": "/path/file.cs"}, "line": 42, "column": 5},
                    {"id": 101, "name": "CallerMethod", "source": {"path": "/path/other.cs"}, "line": 10}
                ]
            }
            """).RootElement;
        _dapClient.Setup(c => c.GetStackTraceAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(stackTraceJson);

        // Act
        var result = await _sut.GetStackFramesAsync(1);

        // Assert
        result.Should().HaveCount(2);
        result[0].Id.Should().Be(100);
        result[0].Name.Should().Be("MyMethod");
        result[0].FilePath.Should().Be("/path/file.cs");
        result[0].Line.Should().Be(42);
        result[0].Column.Should().Be(5);
        result[1].Id.Should().Be(101);
        result[1].Name.Should().Be("CallerMethod");
    }

    [Test]
    public async Task GetVariablesAsync_ParsesDapResponse()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        var body = JsonDocument.Parse("""{"reason": "breakpoint", "threadId": 1}""").RootElement;
        RaiseDapEvent("stopped", body);

        var variablesJson = JsonDocument.Parse("""
            {
                "variables": [
                    {"name": "x", "value": "42", "type": "int", "variablesReference": 0},
                    {"name": "obj", "value": "{...}", "type": "MyClass", "variablesReference": 10}
                ]
            }
            """).RootElement;
        _dapClient.Setup(c => c.GetVariablesAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(variablesJson);

        // Act
        var result = await _sut.GetVariablesAsync(5);

        // Assert
        result.Should().HaveCount(2);
        result[0].Name.Should().Be("x");
        result[0].Value.Should().Be("42");
        result[0].Type.Should().Be("int");
        result[0].HasChildren.Should().BeFalse();
        result[1].Name.Should().Be("obj");
        result[1].HasChildren.Should().BeTrue();
    }

    [Test]
    public async Task EvaluateExpressionAsync_ReturnsResult()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        var evalJson = JsonDocument.Parse("""{"result": "42", "type": "int"}""").RootElement;
        _dapClient.Setup(c => c.EvaluateAsync("1+1", 100, "watch", It.IsAny<CancellationToken>())).ReturnsAsync(evalJson);

        // Act
        var result = await _sut.EvaluateExpressionAsync("1+1", 100);

        // Assert
        result.Should().Be("42");
    }

    #endregion

    #region Event Handling Tests (Parameterized)

    [Test]
    [Arguments("step", StopReason.Step)]
    [Arguments("breakpoint", StopReason.Breakpoint)]
    [Arguments("exception", StopReason.Exception)]
    [Arguments("pause", StopReason.Pause)]
    [Arguments("entry", StopReason.Entry)]
    [Arguments("unknown", StopReason.Step)]
    public async Task OnStoppedEvent_MapsReasonCorrectly(string dapReason, StopReason expectedReason)
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        DebugStoppedMessage? receivedMessage = null;
        _messenger.Register<DebugStoppedMessage>(this, m => receivedMessage = m);

        var body = JsonDocument.Parse($$"""{"reason": "{{dapReason}}", "threadId": 1}""").RootElement;

        // Act
        RaiseDapEvent("stopped", body);

        // Assert
        receivedMessage.Should().NotBeNull();
        receivedMessage!.Reason.Should().Be(expectedReason);
    }

    [Test]
    [Arguments("stdout", OutputCategory.Stdout)]
    [Arguments("stderr", OutputCategory.Stderr)]
    [Arguments("console", OutputCategory.Console)]
    [Arguments("telemetry", OutputCategory.Telemetry)]
    [Arguments("unknown", OutputCategory.Console)]
    public async Task OnOutputEvent_MapsCategoryCorrectly(string dapCategory, OutputCategory expectedCategory)
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        DebugOutputMessage? receivedMessage = null;
        _messenger.Register<DebugOutputMessage>(this, m => receivedMessage = m);

        var body = JsonDocument.Parse($$"""{"output": "test output", "category": "{{dapCategory}}"}""").RootElement;

        // Act
        RaiseDapEvent("output", body);

        // Assert
        receivedMessage.Should().NotBeNull();
        receivedMessage!.Category.Should().Be(expectedCategory);
    }

    [Test]
    [Arguments("terminated")]
    [Arguments("exited")]
    public async Task OnTerminatedOrExitedEvent_StopsDebugging(string eventName)
    {
        // Arrange
        SetupSuccessfulLaunch();
        _dapClient.Setup(c => c.DisconnectAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _dapClient.Setup(c => c.StopAsync()).Returns(Task.CompletedTask);

        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        var stateChanges = new List<DebugState>();
        _messenger.Register<DebugStateChangedMessage>(this, m => stateChanges.Add(m.NewState));

        // Act
        RaiseDapEvent(eventName, default);
        await Task.Delay(50); // Allow async stop to complete

        // Assert
        stateChanges.Should().Contain(DebugState.Idle);
    }

    [Test]
    public async Task OnContinuedEvent_SetsStateToRunning()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        var body = JsonDocument.Parse("""{"reason": "breakpoint", "threadId": 1}""").RootElement;
        RaiseDapEvent("stopped", body);

        _sut.State.Should().Be(DebugState.Paused);

        // Act
        RaiseDapEvent("continued", default);

        // Assert
        _sut.State.Should().Be(DebugState.Running);
    }

    #endregion

    #region Error Handling Tests

    [Test]
    public async Task StartDebuggingAsync_CleansUpOnLaunchFailure()
    {
        // Arrange
        _dapClient.Setup(c => c.StartAsync(TestDebuggerPath, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _dapClient.Setup(c => c.LaunchAsync(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<IEnumerable<string>>(),
            It.IsAny<IReadOnlyDictionary<string, string>>(),
            It.IsAny<bool>(),
            It.IsAny<CancellationToken>())).ThrowsAsync(new DapException("Launch failed"));
        _dapClient.Setup(c => c.DisconnectAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _dapClient.Setup(c => c.StopAsync()).Returns(Task.CompletedTask);

        // Act
        var act = () => _sut.StartDebuggingAsync(CreateTestConfiguration());

        // Assert
        await act.Should().ThrowAsync<DapException>().WithMessage("Failed to start debugging");
        _sut.State.Should().Be(DebugState.Idle);
    }

    [Test]
    public async Task StopDebuggingAsync_HandlesDisconnectFailure()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        _dapClient.Setup(c => c.DisconnectAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("Connection lost"));
        _dapClient.Setup(c => c.StopAsync()).Returns(Task.CompletedTask);

        // Act
        await _sut.StopDebuggingAsync();

        // Assert
        _sut.State.Should().Be(DebugState.Idle);
    }

    #endregion

    #region CurrentThreadId Tests

    [Test]
    public async Task CurrentThreadId_IsSet_WhenStoppedEventReceived()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        _sut.CurrentThreadId.Should().BeNull();

        var body = JsonDocument.Parse("""{"reason": "breakpoint", "threadId": 42}""").RootElement;

        // Act
        RaiseDapEvent("stopped", body);

        // Assert
        _sut.CurrentThreadId.Should().Be(42);
    }

    [Test]
    public async Task CurrentThreadId_IsCleared_WhenStopped()
    {
        // Arrange
        SetupSuccessfulLaunch();
        _dapClient.Setup(c => c.DisconnectAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _dapClient.Setup(c => c.StopAsync()).Returns(Task.CompletedTask);

        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        var body = JsonDocument.Parse("""{"reason": "breakpoint", "threadId": 42}""").RootElement;
        RaiseDapEvent("stopped", body);

        _sut.CurrentThreadId.Should().Be(42);

        // Act
        await _sut.StopDebuggingAsync();

        // Assert
        _sut.CurrentThreadId.Should().BeNull();
    }

    #endregion

    #region GetScopesAsync Tests

    [Test]
    public async Task GetScopesAsync_ReturnsEmptyList_WhenNotPaused()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        // Act
        var result = await _sut.GetScopesAsync(100);

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public async Task GetScopesAsync_ParsesDapResponse()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        var body = JsonDocument.Parse("""{"reason": "breakpoint", "threadId": 1}""").RootElement;
        RaiseDapEvent("stopped", body);

        var scopesJson = JsonDocument.Parse("""
            {
                "scopes": [
                    {"name": "Locals", "variablesReference": 100},
                    {"name": "Arguments", "variablesReference": 101}
                ]
            }
            """).RootElement;
        _dapClient.Setup(c => c.GetScopesAsync(50, It.IsAny<CancellationToken>())).ReturnsAsync(scopesJson);

        // Act
        var result = await _sut.GetScopesAsync(50);

        // Assert
        result.Should().HaveCount(2);
        result[0].Name.Should().Be("Locals");
        result[0].VariablesReference.Should().Be(100);
        result[1].Name.Should().Be("Arguments");
        result[1].VariablesReference.Should().Be(101);
    }

    #endregion

    #region EvaluateExpressionAsync Error Handling

    [Test]
    public async Task EvaluateExpressionAsync_ReturnsError_WhenDapClientThrows()
    {
        // Arrange
        SetupSuccessfulLaunch();
        await _sut.StartDebuggingAsync(CreateTestConfiguration());

        _dapClient.Setup(c => c.EvaluateAsync("invalid", 100, "watch", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DapException("Invalid expression"));

        // Act
        var result = await _sut.EvaluateExpressionAsync("invalid", 100);

        // Assert
        result.Should().Be("Error: Invalid expression");
    }

    [Test]
    public async Task EvaluateExpressionAsync_ReturnsNull_WhenNotDebugging()
    {
        // Act
        var result = await _sut.EvaluateExpressionAsync("x", 100);

        // Assert
        result.Should().BeNull();
    }

    #endregion
}
