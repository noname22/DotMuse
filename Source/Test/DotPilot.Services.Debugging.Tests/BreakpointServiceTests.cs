using AwesomeAssertions;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Messaging;
using DotPilot.Services;
using DotPilot.Tests.Common;

namespace DotPilot.Services.Debugging.Tests;

public sealed class BreakpointServiceTests
{
    private readonly TestMessenger _messenger = new();
    private readonly BreakpointService _sut;

    public BreakpointServiceTests()
    {
        _sut = new BreakpointService(_messenger);
    }

    #region AddBreakpoint

    [Test]
    public void AddBreakpoint_ReturnsBreakpointWithIncrementingId()
    {
        // Act
        var breakpoint1 = _sut.AddBreakpoint("/path/file1.cs", 10);
        var breakpoint2 = _sut.AddBreakpoint("/path/file2.cs", 20);
        var breakpoint3 = _sut.AddBreakpoint("/path/file3.cs", 30);

        // Assert
        breakpoint1.Id.Should().Be(1);
        breakpoint2.Id.Should().Be(2);
        breakpoint3.Id.Should().Be(3);
    }

    [Test]
    public void AddBreakpoint_ReturnsBreakpointWithCorrectProperties()
    {
        // Arrange
        const string filePath = "/path/to/file.cs";
        const int line = 42;
        const string condition = "x > 5";

        // Act
        var breakpoint = _sut.AddBreakpoint(filePath, line, condition);

        // Assert
        breakpoint.FilePath.Should().Be(filePath);
        breakpoint.Line.Should().Be(line);
        breakpoint.Condition.Should().Be(condition);
        breakpoint.Column.Should().BeNull();
        breakpoint.IsEnabled.Should().BeTrue();
        breakpoint.IsVerified.Should().BeFalse();
    }

    [Test]
    public void AddBreakpoint_PublishesAddedMessage()
    {
        // Arrange
        BreakpointChangedMessage? receivedMessage = null;
        _messenger.Register<BreakpointChangedMessage>(this, m => receivedMessage = m);

        // Act
        var breakpoint = _sut.AddBreakpoint("/path/file.cs", 10);

        // Assert
        receivedMessage.Should().NotBeNull();
        receivedMessage!.Breakpoint.Should().Be(breakpoint);
        receivedMessage.ChangeKind.Should().Be(BreakpointChangeKind.Added);
    }

    [Test]
    public void AddBreakpoint_ReturnsExistingBreakpoint_WhenDuplicate()
    {
        // Arrange
        const string filePath = "/path/file.cs";
        const int line = 10;
        var original = _sut.AddBreakpoint(filePath, line);

        var messageCount = 0;
        _messenger.Register<BreakpointChangedMessage>(this, _ => messageCount++);

        // Act
        var duplicate = _sut.AddBreakpoint(filePath, line);

        // Assert
        duplicate.Should().Be(original);
        messageCount.Should().Be(0);
        _sut.Breakpoints.Should().HaveCount(1);
    }

    #endregion

    #region RemoveBreakpoint

    [Test]
    public void RemoveBreakpoint_ById_RemovesAndPublishesRemovedMessage()
    {
        // Arrange
        var breakpoint = _sut.AddBreakpoint("/path/file.cs", 10);

        BreakpointChangedMessage? receivedMessage = null;
        _messenger.Register<BreakpointChangedMessage>(this, m => receivedMessage = m);

        // Act
        _sut.RemoveBreakpoint(breakpoint.Id);

        // Assert
        _sut.Breakpoints.Should().BeEmpty();
        receivedMessage.Should().NotBeNull();
        receivedMessage!.Breakpoint.Should().Be(breakpoint);
        receivedMessage.ChangeKind.Should().Be(BreakpointChangeKind.Removed);
    }

    [Test]
    public void RemoveBreakpoint_ById_DoesNothing_WhenIdNotFound()
    {
        // Arrange
        _sut.AddBreakpoint("/path/file.cs", 10);

        var messageCount = 0;
        _messenger.Register<BreakpointChangedMessage>(this, _ => messageCount++);

        // Act
        _sut.RemoveBreakpoint(999);

        // Assert
        _sut.Breakpoints.Should().HaveCount(1);
        messageCount.Should().Be(0);
    }

    [Test]
    public void RemoveBreakpoint_ByLocation_RemovesAndPublishesRemovedMessage()
    {
        // Arrange
        const string filePath = "/path/file.cs";
        const int line = 10;
        var breakpoint = _sut.AddBreakpoint(filePath, line);

        BreakpointChangedMessage? receivedMessage = null;
        _messenger.Register<BreakpointChangedMessage>(this, m => receivedMessage = m);

        // Act
        _sut.RemoveBreakpoint(filePath, line);

        // Assert
        _sut.Breakpoints.Should().BeEmpty();
        receivedMessage.Should().NotBeNull();
        receivedMessage!.Breakpoint.Should().Be(breakpoint);
        receivedMessage.ChangeKind.Should().Be(BreakpointChangeKind.Removed);
    }

    [Test]
    public void RemoveBreakpoint_ByLocation_DoesNothing_WhenLocationNotFound()
    {
        // Arrange
        _sut.AddBreakpoint("/path/file.cs", 10);

        var messageCount = 0;
        _messenger.Register<BreakpointChangedMessage>(this, _ => messageCount++);

        // Act
        _sut.RemoveBreakpoint("/path/other.cs", 10);

        // Assert
        _sut.Breakpoints.Should().HaveCount(1);
        messageCount.Should().Be(0);
    }

    #endregion

    #region ToggleBreakpoint

    [Test]
    public void ToggleBreakpoint_AddsBreakpoint_WhenNotExists()
    {
        // Arrange
        const string filePath = "/path/file.cs";
        const int line = 10;

        BreakpointChangedMessage? receivedMessage = null;
        _messenger.Register<BreakpointChangedMessage>(this, m => receivedMessage = m);

        // Act
        _sut.ToggleBreakpoint(filePath, line);

        // Assert
        _sut.Breakpoints.Should().HaveCount(1);
        _sut.Breakpoints[0].FilePath.Should().Be(filePath);
        _sut.Breakpoints[0].Line.Should().Be(line);
        receivedMessage.Should().NotBeNull();
        receivedMessage!.ChangeKind.Should().Be(BreakpointChangeKind.Added);
    }

    [Test]
    public void ToggleBreakpoint_RemovesBreakpoint_WhenExists()
    {
        // Arrange
        const string filePath = "/path/file.cs";
        const int line = 10;
        _sut.AddBreakpoint(filePath, line);

        BreakpointChangedMessage? receivedMessage = null;
        _messenger.Register<BreakpointChangedMessage>(this, m => receivedMessage = m);

        // Act
        _sut.ToggleBreakpoint(filePath, line);

        // Assert
        _sut.Breakpoints.Should().BeEmpty();
        receivedMessage.Should().NotBeNull();
        receivedMessage!.ChangeKind.Should().Be(BreakpointChangeKind.Removed);
    }

    #endregion

    #region EnableBreakpoint

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public void EnableBreakpoint_UpdatesIsEnabled_AndPublishesModifiedMessage(bool enabled)
    {
        // Arrange
        var breakpoint = _sut.AddBreakpoint("/path/file.cs", 10);

        BreakpointChangedMessage? receivedMessage = null;
        _messenger.Register<BreakpointChangedMessage>(this, m => receivedMessage = m);

        // Act
        _sut.EnableBreakpoint(breakpoint.Id, enabled);

        // Assert
        _sut.Breakpoints[0].IsEnabled.Should().Be(enabled);
        receivedMessage.Should().NotBeNull();
        receivedMessage!.Breakpoint.IsEnabled.Should().Be(enabled);
        receivedMessage.ChangeKind.Should().Be(BreakpointChangeKind.Modified);
    }

    [Test]
    public void EnableBreakpoint_DoesNothing_WhenIdNotFound()
    {
        // Arrange
        _sut.AddBreakpoint("/path/file.cs", 10);

        var messageCount = 0;
        _messenger.Register<BreakpointChangedMessage>(this, _ => messageCount++);

        // Act
        _sut.EnableBreakpoint(999, false);

        // Assert
        _sut.Breakpoints[0].IsEnabled.Should().BeTrue();
        messageCount.Should().Be(0);
    }

    #endregion

    #region ClearAllBreakpoints

    [Test]
    public void ClearAllBreakpoints_RemovesAllAndPublishesRemovedForEach()
    {
        // Arrange
        _sut.AddBreakpoint("/path/file1.cs", 10);
        _sut.AddBreakpoint("/path/file2.cs", 20);
        _sut.AddBreakpoint("/path/file3.cs", 30);

        var receivedMessages = new List<BreakpointChangedMessage>();
        _messenger.Register<BreakpointChangedMessage>(this, m => receivedMessages.Add(m));

        // Act
        _sut.ClearAllBreakpoints();

        // Assert
        _sut.Breakpoints.Should().BeEmpty();
        receivedMessages.Should().HaveCount(3);
        receivedMessages.Should().AllSatisfy(m => m.ChangeKind.Should().Be(BreakpointChangeKind.Removed));
    }

    [Test]
    public void ClearAllBreakpoints_DoesNothing_WhenEmpty()
    {
        // Arrange
        var messageCount = 0;
        _messenger.Register<BreakpointChangedMessage>(this, _ => messageCount++);

        // Act
        _sut.ClearAllBreakpoints();

        // Assert
        _sut.Breakpoints.Should().BeEmpty();
        messageCount.Should().Be(0);
    }

    #endregion

    #region GetBreakpointsForFile

    [Test]
    public void GetBreakpointsForFile_ReturnsMatchingBreakpoints_CaseInsensitive()
    {
        // Arrange
        _sut.AddBreakpoint("/Path/File.cs", 10);
        _sut.AddBreakpoint("/Path/File.cs", 20);
        _sut.AddBreakpoint("/Path/Other.cs", 30);

        // Act
        var result = _sut.GetBreakpointsForFile("/path/file.cs");

        // Assert
        result.Should().HaveCount(2);
        result.Should().AllSatisfy(b => b.FilePath.Should().Be("/Path/File.cs"));
    }

    [Test]
    public void GetBreakpointsForFile_ReturnsEmptyList_WhenNoMatch()
    {
        // Arrange
        _sut.AddBreakpoint("/Path/File.cs", 10);

        // Act
        var result = _sut.GetBreakpointsForFile("/Path/NonExistent.cs");

        // Assert
        result.Should().BeEmpty();
    }

    #endregion

    #region MarkBreakpointVerified

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public void MarkBreakpointVerified_UpdatesIsVerified_AndPublishesVerifiedMessage(bool verified)
    {
        // Arrange
        var breakpoint = _sut.AddBreakpoint("/path/file.cs", 10);

        BreakpointChangedMessage? receivedMessage = null;
        _messenger.Register<BreakpointChangedMessage>(this, m => receivedMessage = m);

        // Act
        _sut.MarkBreakpointVerified(breakpoint.Id, verified);

        // Assert
        _sut.Breakpoints[0].IsVerified.Should().Be(verified);
        receivedMessage.Should().NotBeNull();
        receivedMessage!.Breakpoint.IsVerified.Should().Be(verified);
        receivedMessage.ChangeKind.Should().Be(BreakpointChangeKind.Verified);
    }

    [Test]
    public void MarkBreakpointVerified_DoesNothing_WhenIdNotFound()
    {
        // Arrange
        _sut.AddBreakpoint("/path/file.cs", 10);

        var messageCount = 0;
        _messenger.Register<BreakpointChangedMessage>(this, _ => messageCount++);

        // Act
        _sut.MarkBreakpointVerified(999, true);

        // Assert
        _sut.Breakpoints[0].IsVerified.Should().BeFalse();
        messageCount.Should().Be(0);
    }

    #endregion

    #region Breakpoints Property

    [Test]
    public void Breakpoints_ReturnsDefensiveCopy()
    {
        // Arrange
        _sut.AddBreakpoint("/path/file.cs", 10);
        var snapshot = _sut.Breakpoints;

        // Act
        _sut.AddBreakpoint("/path/file2.cs", 20);

        // Assert
        snapshot.Should().HaveCount(1);
        _sut.Breakpoints.Should().HaveCount(2);
    }

    #endregion
}
