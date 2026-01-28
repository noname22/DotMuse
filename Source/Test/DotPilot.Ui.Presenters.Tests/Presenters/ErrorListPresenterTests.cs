using AwesomeAssertions;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Views;
using DotPilot.Core.Messaging;
using DotPilot.Ui.Abstractions.Models;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Models;
using DotPilot.Ui.Presenters;
using Moq;

namespace DotPilot.Ui.Presenters.Tests.Presenters;

public class ErrorListPresenterTests
{
    private readonly Mock<IViewFactory> _viewFactoryMock;
    private readonly Mock<IErrorListView> _viewMock;
    private readonly TestMessenger _messenger;
    private readonly AppModel _appModel;
    private readonly ErrorListPresenter _sut;

    public ErrorListPresenterTests()
    {
        _viewMock = new Mock<IErrorListView>();
        _viewFactoryMock = new Mock<IViewFactory>();
        _viewFactoryMock.Setup(f => f.Create<IErrorListView>()).Returns(_viewMock.Object);

        _messenger = new TestMessenger();
        _appModel = new AppModel();

        _sut = new ErrorListPresenter(_viewFactoryMock.Object, _messenger, _appModel);
    }

    private static DiagnosticInfo CreateDiagnostic(
        DiagnosticSeverity severity,
        string filePath = "/test/file.cs",
        int line = 1,
        int column = 1,
        bool visible = true) => new(
            "CS0001",
            "Test message",
            severity,
            filePath,
            line,
            column,
            line,
            column + 5,
            Visible: visible);

    #region Constructor Tests

    [Test]
    public void Constructor_CreatesViewViaFactory()
    {
        // Assert
        _viewFactoryMock.Verify(f => f.Create<IErrorListView>(), Times.Once);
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
        _viewMock.VerifySet(v => v.Title = "Error List", Times.Once);
    }

    [Test]
    public void Constructor_SetsViewId()
    {
        // Assert
        _viewMock.VerifySet(v => v.Id = "ErrorList", Times.Once);
    }

    #endregion

    #region DiagnosticsChanged Message Tests

    [Test]
    public void OnDiagnosticsChanged_PopulatesDiagnostics()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error, "/a.cs", 1),
            CreateDiagnostic(DiagnosticSeverity.Warning, "/b.cs", 2)
        };

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Assert
        _sut.Model.Diagnostics.Should().HaveCount(2);
    }

    [Test]
    public void OnDiagnosticsChanged_SkipsInvisibleDiagnostics()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error, visible: true),
            CreateDiagnostic(DiagnosticSeverity.Warning, visible: false)
        };

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Assert
        _sut.Model.Diagnostics.Should().HaveCount(1);
        _sut.Model.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
    }

    [Test]
    public void OnDiagnosticsChanged_SortsBySeverityDescending()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Warning, "/a.cs", 1),
            CreateDiagnostic(DiagnosticSeverity.Error, "/b.cs", 1),
            CreateDiagnostic(DiagnosticSeverity.Info, "/c.cs", 1)
        };

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Assert
        _sut.Model.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        _sut.Model.Diagnostics[1].Severity.Should().Be(DiagnosticSeverity.Warning);
        _sut.Model.Diagnostics[2].Severity.Should().Be(DiagnosticSeverity.Info);
    }

    [Test]
    public void OnDiagnosticsChanged_SortsByFilePath_WhenSameSeverity()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error, "/z.cs", 1),
            CreateDiagnostic(DiagnosticSeverity.Error, "/a.cs", 1)
        };

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Assert
        _sut.Model.Diagnostics[0].FilePath.Should().Be("/a.cs");
        _sut.Model.Diagnostics[1].FilePath.Should().Be("/z.cs");
    }

    [Test]
    public void OnDiagnosticsChanged_SortsByLine_WhenSameFilePath()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error, "/a.cs", 20),
            CreateDiagnostic(DiagnosticSeverity.Error, "/a.cs", 5)
        };

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Assert
        _sut.Model.Diagnostics[0].StartLine.Should().Be(5);
        _sut.Model.Diagnostics[1].StartLine.Should().Be(20);
    }

    [Test]
    public void OnDiagnosticsChanged_UpdatesErrorCount()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error),
            CreateDiagnostic(DiagnosticSeverity.Error),
            CreateDiagnostic(DiagnosticSeverity.Warning)
        };

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Assert
        _sut.Model.ErrorCount.Should().Be(2);
    }

    [Test]
    public void OnDiagnosticsChanged_UpdatesWarningCount()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Warning),
            CreateDiagnostic(DiagnosticSeverity.Warning),
            CreateDiagnostic(DiagnosticSeverity.Warning),
            CreateDiagnostic(DiagnosticSeverity.Error)
        };

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Assert
        _sut.Model.WarningCount.Should().Be(3);
    }

    [Test]
    public void OnDiagnosticsChanged_UpdatesMessageCount()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Info),
            CreateDiagnostic(DiagnosticSeverity.Hidden),
            CreateDiagnostic(DiagnosticSeverity.Error)
        };

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Assert
        _sut.Model.MessageCount.Should().Be(2);
    }

    [Test]
    public void OnDiagnosticsChanged_SyncsCountsToAppModel_WhenWorkspaceExists()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error),
            CreateDiagnostic(DiagnosticSeverity.Error),
            CreateDiagnostic(DiagnosticSeverity.Warning)
        };

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Assert
        _appModel.Workspace.Build.ErrorCount.Should().Be(2);
        _appModel.Workspace.Build.WarningCount.Should().Be(1);
    }

    [Test]
    public void OnDiagnosticsChanged_DoesNotThrow_WhenWorkspaceIsNull()
    {
        // Arrange
        _appModel.Workspace = null;
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error)
        };

        // Act & Assert - Should not throw
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));
        _sut.Model.ErrorCount.Should().Be(1);
    }

    [Test]
    public void OnDiagnosticsChanged_ClearsExistingDiagnostics()
    {
        // Arrange
        var initialDiagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error, "/a.cs"),
            CreateDiagnostic(DiagnosticSeverity.Error, "/b.cs")
        };
        _messenger.Send(new DiagnosticsChangedMessage(initialDiagnostics, null));
        _sut.Model.Diagnostics.Should().HaveCount(2);

        var newDiagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Warning, "/c.cs")
        };

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(newDiagnostics, null));

        // Assert
        _sut.Model.Diagnostics.Should().HaveCount(1);
        _sut.Model.Diagnostics[0].FilePath.Should().Be("/c.cs");
    }

    [Test]
    public void OnDiagnosticsChanged_AppliesCurrentFilters()
    {
        // Arrange
        _sut.Model.ShowErrors = false;
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error),
            CreateDiagnostic(DiagnosticSeverity.Warning)
        };

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Assert
        _sut.Model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Error).IsVisible.Should().BeFalse();
        _sut.Model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Warning).IsVisible.Should().BeTrue();
    }

    #endregion

    #region DiagnosticAdded Message Tests

    [Test]
    public void OnDiagnosticAdded_AddsDiagnostic()
    {
        // Arrange
        var diagnostic = CreateDiagnostic(DiagnosticSeverity.Error);

        // Act
        _messenger.Send(new DiagnosticAddedMessage(diagnostic));

        // Assert
        _sut.Model.Diagnostics.Should().HaveCount(1);
    }

    [Test]
    public void OnDiagnosticAdded_IgnoresInvisibleDiagnostic()
    {
        // Arrange
        var diagnostic = CreateDiagnostic(DiagnosticSeverity.Error, visible: false);

        // Act
        _messenger.Send(new DiagnosticAddedMessage(diagnostic));

        // Assert
        _sut.Model.Diagnostics.Should().BeEmpty();
    }

    [Test]
    public void OnDiagnosticAdded_InsertsAtCorrectPosition_MaintainsSortOrder()
    {
        // Arrange - Add initial diagnostics in sorted order
        var initialDiagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error, "/a.cs", 10),
            CreateDiagnostic(DiagnosticSeverity.Warning, "/b.cs", 20)
        };
        _messenger.Send(new DiagnosticsChangedMessage(initialDiagnostics, null));

        // Act - Add error that should go between existing items
        var newDiagnostic = CreateDiagnostic(DiagnosticSeverity.Error, "/z.cs", 5);
        _messenger.Send(new DiagnosticAddedMessage(newDiagnostic));

        // Assert - Should maintain severity order: errors first, then warnings
        _sut.Model.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        _sut.Model.Diagnostics[1].Severity.Should().Be(DiagnosticSeverity.Error);
        _sut.Model.Diagnostics[2].Severity.Should().Be(DiagnosticSeverity.Warning);
    }

    [Test]
    public void OnDiagnosticAdded_UpdatesCounts()
    {
        // Arrange
        _sut.Model.ErrorCount.Should().Be(0);

        // Act
        _messenger.Send(new DiagnosticAddedMessage(CreateDiagnostic(DiagnosticSeverity.Error)));
        _messenger.Send(new DiagnosticAddedMessage(CreateDiagnostic(DiagnosticSeverity.Warning)));
        _messenger.Send(new DiagnosticAddedMessage(CreateDiagnostic(DiagnosticSeverity.Info)));

        // Assert
        _sut.Model.ErrorCount.Should().Be(1);
        _sut.Model.WarningCount.Should().Be(1);
        _sut.Model.MessageCount.Should().Be(1);
    }

    [Test]
    public void OnDiagnosticAdded_AppliesCurrentFilter()
    {
        // Arrange
        _sut.Model.ShowErrors = false;

        // Act
        _messenger.Send(new DiagnosticAddedMessage(CreateDiagnostic(DiagnosticSeverity.Error)));

        // Assert
        _sut.Model.Diagnostics[0].IsVisible.Should().BeFalse();
    }

    #endregion

    #region DiagnosticsCleared Message Tests

    [Test]
    public void OnDiagnosticsCleared_ClearsDiagnosticsCollection()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error),
            CreateDiagnostic(DiagnosticSeverity.Warning)
        };
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));
        _sut.Model.Diagnostics.Should().HaveCount(2);

        // Act
        _messenger.Send(new DiagnosticsClearedMessage(null));

        // Assert
        _sut.Model.Diagnostics.Should().BeEmpty();
    }

    [Test]
    public void OnDiagnosticsCleared_ResetsCounts()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error),
            CreateDiagnostic(DiagnosticSeverity.Warning),
            CreateDiagnostic(DiagnosticSeverity.Info)
        };
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));
        _sut.Model.ErrorCount.Should().Be(1);
        _sut.Model.WarningCount.Should().Be(1);
        _sut.Model.MessageCount.Should().Be(1);

        // Act
        _messenger.Send(new DiagnosticsClearedMessage(null));

        // Assert
        _sut.Model.ErrorCount.Should().Be(0);
        _sut.Model.WarningCount.Should().Be(0);
        _sut.Model.MessageCount.Should().Be(0);
    }

    [Test]
    public void OnDiagnosticsCleared_SyncsCountsToAppModel()
    {
        // Arrange
        _appModel.Workspace = new WorkspaceModel();
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error),
            CreateDiagnostic(DiagnosticSeverity.Warning)
        };
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));
        _appModel.Workspace.Build.ErrorCount.Should().Be(1);

        // Act
        _messenger.Send(new DiagnosticsClearedMessage(null));

        // Assert
        _appModel.Workspace.Build.ErrorCount.Should().Be(0);
        _appModel.Workspace.Build.WarningCount.Should().Be(0);
    }

    #endregion

    #region Filter Property Change Tests

    [Test]
    public void OnShowErrorsChanged_AppliesFilter()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error),
            CreateDiagnostic(DiagnosticSeverity.Warning)
        };
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));
        _sut.Model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Error).IsVisible.Should().BeTrue();

        // Act
        _sut.Model.ShowErrors = false;

        // Assert
        _sut.Model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Error).IsVisible.Should().BeFalse();
        _sut.Model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Warning).IsVisible.Should().BeTrue();
    }

    [Test]
    public void OnShowWarningsChanged_AppliesFilter()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error),
            CreateDiagnostic(DiagnosticSeverity.Warning)
        };
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Act
        _sut.Model.ShowWarnings = false;

        // Assert
        _sut.Model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Error).IsVisible.Should().BeTrue();
        _sut.Model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Warning).IsVisible.Should().BeFalse();
    }

    [Test]
    public void OnShowMessagesChanged_AppliesFilter()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error),
            CreateDiagnostic(DiagnosticSeverity.Info)
        };
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Act
        _sut.Model.ShowMessages = false;

        // Assert
        _sut.Model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Error).IsVisible.Should().BeTrue();
        _sut.Model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Info).IsVisible.Should().BeFalse();
    }

    [Test]
    public void FilterChange_HidesErrors_WhenShowErrorsFalse()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error, "/a.cs"),
            CreateDiagnostic(DiagnosticSeverity.Error, "/b.cs")
        };
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Act
        _sut.Model.ShowErrors = false;

        // Assert
        _sut.Model.Diagnostics.Should().OnlyContain(d => !d.IsVisible);
    }

    [Test]
    public void FilterChange_HidesWarnings_WhenShowWarningsFalse()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Warning, "/a.cs"),
            CreateDiagnostic(DiagnosticSeverity.Warning, "/b.cs")
        };
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Act
        _sut.Model.ShowWarnings = false;

        // Assert
        _sut.Model.Diagnostics.Should().OnlyContain(d => !d.IsVisible);
    }

    [Test]
    public void FilterChange_HidesMessages_WhenShowMessagesFalse()
    {
        // Arrange
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Info, "/a.cs"),
            CreateDiagnostic(DiagnosticSeverity.Hidden, "/b.cs")
        };
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Act
        _sut.Model.ShowMessages = false;

        // Assert
        _sut.Model.Diagnostics.Should().OnlyContain(d => !d.IsVisible);
    }

    #endregion

    #region DiagnosticDoubleClicked Event Tests

    [Test]
    public void OnDiagnosticDoubleClicked_SendsNavigateToLocationMessage()
    {
        // Arrange
        NavigateToLocationMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<NavigateToLocationMessage>(recipient, msg => capturedMessage = msg);

        var diagnostic = CreateDiagnostic(DiagnosticSeverity.Error, "/test/file.cs", 10, 5);
        _messenger.Send(new DiagnosticsChangedMessage([diagnostic], null));
        var item = _sut.Model.Diagnostics[0];

        // Act
        _viewMock.Raise(v => v.DiagnosticDoubleClicked += null, this, item);

        // Assert
        capturedMessage.Should().NotBeNull();
    }

    [Test]
    public void OnDiagnosticDoubleClicked_UsesCorrectLocation()
    {
        // Arrange
        NavigateToLocationMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<NavigateToLocationMessage>(recipient, msg => capturedMessage = msg);

        var diagnostic = new DiagnosticInfo(
            "CS0001",
            "Test message",
            DiagnosticSeverity.Error,
            "/path/to/file.cs",
            StartLine: 42,
            StartColumn: 10,
            EndLine: 42,
            EndColumn: 20);
        _messenger.Send(new DiagnosticsChangedMessage([diagnostic], null));
        var item = _sut.Model.Diagnostics[0];

        // Act
        _viewMock.Raise(v => v.DiagnosticDoubleClicked += null, this, item);

        // Assert
        capturedMessage.Should().NotBeNull();
        capturedMessage!.Location.FilePath.Should().Be("/path/to/file.cs");
        capturedMessage.Location.StartLine.Should().Be(42);
        capturedMessage.Location.StartColumn.Should().Be(10);
        capturedMessage.Location.EndLine.Should().Be(42);
        capturedMessage.Location.EndColumn.Should().Be(20);
    }

    #endregion
}
