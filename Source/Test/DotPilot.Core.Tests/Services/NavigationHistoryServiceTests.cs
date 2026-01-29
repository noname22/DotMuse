using AwesomeAssertions;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Services;

namespace DotPilot.Core.Tests.Services;

public sealed class NavigationHistoryServiceTests
{
    private readonly NavigationHistoryService _sut = new();

    private static NavigationHistoryEntry Entry(string file, int line = 1, int col = 1)
        => new(file, line, col);

    #region Initial State

    [Test]
    public void CanGoBack_IsFalseInitially()
    {
        // Assert
        _sut.CanGoBack.Should().BeFalse();
    }

    [Test]
    public void CanGoForward_IsFalseInitially()
    {
        // Assert
        _sut.CanGoForward.Should().BeFalse();
    }

    #endregion

    #region RecordNavigation

    [Test]
    public void RecordNavigation_EnablesGoBack()
    {
        // Act
        _sut.RecordNavigation(Entry("file1.cs"));

        // Assert
        _sut.CanGoBack.Should().BeTrue();
    }

    [Test]
    public void RecordNavigation_ClearsForwardStack()
    {
        // Arrange
        _sut.RecordNavigation(Entry("file1.cs"));
        _sut.RecordNavigation(Entry("file2.cs"));
        _sut.GoBack(Entry("file3.cs"));

        // Act
        _sut.RecordNavigation(Entry("file4.cs"));

        // Assert
        _sut.CanGoForward.Should().BeFalse();
    }

    [Test]
    public void RecordNavigation_TrimsBackStackAtMaxSize()
    {
        // Arrange
        for (var i = 0; i < 101; i++)
        {
            _sut.RecordNavigation(Entry($"file{i}.cs", i));
        }

        // Act - go back 100 times (max size) and verify we get the expected entries
        var entries = new List<NavigationHistoryEntry>();
        var current = Entry("current.cs");
        while (_sut.CanGoBack)
        {
            var entry = _sut.GoBack(current);
            if (entry is not null)
            {
                entries.Add(entry);
                current = entry;
            }
        }

        // Assert - should have exactly 100 entries (trimmed from 101)
        entries.Should().HaveCount(100);
        // Most recent entry should be file100.cs (line 100)
        entries[0].Line.Should().Be(100);
        // Oldest entry should be file1.cs (line 1), not file0.cs (line 0) which was trimmed
        entries[99].Line.Should().Be(1);
    }

    #endregion

    #region GoBack

    [Test]
    public void GoBack_ReturnsNull_WhenBackStackEmpty()
    {
        // Act
        var result = _sut.GoBack(Entry("current.cs"));

        // Assert
        result.Should().BeNull();
    }

    [Test]
    public void GoBack_ReturnsPreviousEntry()
    {
        // Arrange
        var previousEntry = Entry("file1.cs", 10, 5);
        _sut.RecordNavigation(previousEntry);

        // Act
        var result = _sut.GoBack(Entry("current.cs"));

        // Assert
        result.Should().Be(previousEntry);
    }

    [Test]
    public void GoBack_EnablesGoForward()
    {
        // Arrange
        _sut.RecordNavigation(Entry("file1.cs"));

        // Act
        _sut.GoBack(Entry("current.cs"));

        // Assert
        _sut.CanGoForward.Should().BeTrue();
    }

    [Test]
    public void GoBack_PushesCurrentToForwardStack()
    {
        // Arrange
        _sut.RecordNavigation(Entry("file1.cs"));
        var currentEntry = Entry("current.cs", 20, 10);

        // Act
        _sut.GoBack(currentEntry);
        var forwardResult = _sut.GoForward(Entry("file1.cs"));

        // Assert
        forwardResult.Should().Be(currentEntry);
    }

    #endregion

    #region GoForward

    [Test]
    public void GoForward_ReturnsNull_WhenForwardStackEmpty()
    {
        // Act
        var result = _sut.GoForward(Entry("current.cs"));

        // Assert
        result.Should().BeNull();
    }

    [Test]
    public void GoForward_ReturnsNextEntry()
    {
        // Arrange
        _sut.RecordNavigation(Entry("file1.cs"));
        var forwardEntry = Entry("file2.cs", 15, 3);
        _sut.GoBack(forwardEntry);

        // Act
        var result = _sut.GoForward(Entry("file1.cs"));

        // Assert
        result.Should().Be(forwardEntry);
    }

    [Test]
    public void GoForward_EnablesGoBack()
    {
        // Arrange
        _sut.RecordNavigation(Entry("file1.cs"));
        _sut.GoBack(Entry("file2.cs"));

        // Act
        _sut.GoForward(Entry("file1.cs"));

        // Assert
        _sut.CanGoBack.Should().BeTrue();
    }

    [Test]
    public void GoForward_PushesCurrentToBackStack()
    {
        // Arrange
        _sut.RecordNavigation(Entry("file1.cs"));
        _sut.GoBack(Entry("file2.cs"));
        var currentEntry = Entry("file1.cs", 5, 1);

        // Act
        _sut.GoForward(currentEntry);
        var backResult = _sut.GoBack(Entry("file2.cs"));

        // Assert
        backResult.Should().Be(currentEntry);
    }

    #endregion

    #region Clear

    [Test]
    public void Clear_ResetsCanGoBack()
    {
        // Arrange
        _sut.RecordNavigation(Entry("file1.cs"));

        // Act
        _sut.Clear();

        // Assert
        _sut.CanGoBack.Should().BeFalse();
    }

    [Test]
    public void Clear_ResetsCanGoForward()
    {
        // Arrange
        _sut.RecordNavigation(Entry("file1.cs"));
        _sut.GoBack(Entry("current.cs"));

        // Act
        _sut.Clear();

        // Assert
        _sut.CanGoForward.Should().BeFalse();
    }

    #endregion

    #region Navigation Flow

    [Test]
    public void NavigationFlow_BackAndForward_PreservesHistory()
    {
        // Arrange
        var entry1 = Entry("file1.cs", 1, 1);
        var entry2 = Entry("file2.cs", 2, 2);
        var entry3 = Entry("file3.cs", 3, 3);

        _sut.RecordNavigation(entry1);
        _sut.RecordNavigation(entry2);
        _sut.RecordNavigation(entry3);

        // Act & Assert - navigate back through history
        var current = Entry("file4.cs", 4, 4);

        var back1 = _sut.GoBack(current);
        back1.Should().Be(entry3);

        var back2 = _sut.GoBack(back1!);
        back2.Should().Be(entry2);

        var back3 = _sut.GoBack(back2!);
        back3.Should().Be(entry1);

        _sut.CanGoBack.Should().BeFalse();
        _sut.CanGoForward.Should().BeTrue();

        // Navigate forward
        var forward1 = _sut.GoForward(back3!);
        forward1.Should().Be(back2);

        var forward2 = _sut.GoForward(forward1!);
        forward2.Should().Be(back1);

        var forward3 = _sut.GoForward(forward2!);
        forward3.Should().Be(current);

        _sut.CanGoBack.Should().BeTrue();
        _sut.CanGoForward.Should().BeFalse();
    }

    #endregion
}
