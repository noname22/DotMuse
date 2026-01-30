using AwesomeAssertions;
using DotPilot.Abstractions.Messaging;
using DotPilot.Models;
using DotPilot.Tests.Common;
using DotPilot.Abstractions.Views;
using DotPilot.Presenters;
using Moq;

namespace DotPilot.Presenters.Tests.Presenters;

public class ErrorListPresenterTests
{
    private readonly Mock<IErrorListView> _viewMock;
    private readonly TestMessenger _messenger;
    private readonly AppModel _appModel;
    private readonly ErrorListModel _model;
    private readonly ErrorListPresenter _sut;

    public ErrorListPresenterTests()
    {
        _viewMock = new Mock<IErrorListView>();
        _messenger = new TestMessenger();
        _appModel = new AppModel();
        _model = new ErrorListModel();

        _sut = new ErrorListPresenter(_viewMock.Object, _messenger, _appModel, _model);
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
    public void Constructor_SetsViewDataContextToModel()
    {
        // Assert
        _viewMock.VerifySet(v => v.DataContext = _model, Times.Once);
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
        _model.Diagnostics.Should().HaveCount(2);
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
        _model.Diagnostics.Should().HaveCount(1);
        _model.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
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
        _model.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        _model.Diagnostics[1].Severity.Should().Be(DiagnosticSeverity.Warning);
        _model.Diagnostics[2].Severity.Should().Be(DiagnosticSeverity.Info);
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
        _model.Diagnostics[0].FilePath.Should().Be("/a.cs");
        _model.Diagnostics[1].FilePath.Should().Be("/z.cs");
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
        _model.Diagnostics[0].StartLine.Should().Be(5);
        _model.Diagnostics[1].StartLine.Should().Be(20);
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
        _model.ErrorCount.Should().Be(2);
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
        _model.WarningCount.Should().Be(3);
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
        _model.MessageCount.Should().Be(2);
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
        _model.ErrorCount.Should().Be(1);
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
        _model.Diagnostics.Should().HaveCount(2);

        var newDiagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Warning, "/c.cs")
        };

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(newDiagnostics, null));

        // Assert
        _model.Diagnostics.Should().HaveCount(1);
        _model.Diagnostics[0].FilePath.Should().Be("/c.cs");
    }

    [Test]
    public void OnDiagnosticsChanged_AppliesCurrentFilters()
    {
        // Arrange
        _model.ShowErrors = false;
        var diagnostics = new List<DiagnosticInfo>
        {
            CreateDiagnostic(DiagnosticSeverity.Error),
            CreateDiagnostic(DiagnosticSeverity.Warning)
        };

        // Act
        _messenger.Send(new DiagnosticsChangedMessage(diagnostics, null));

        // Assert
        _model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Error).IsVisible.Should().BeFalse();
        _model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Warning).IsVisible.Should().BeTrue();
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
        _model.Diagnostics.Should().HaveCount(1);
    }

    [Test]
    public void OnDiagnosticAdded_IgnoresInvisibleDiagnostic()
    {
        // Arrange
        var diagnostic = CreateDiagnostic(DiagnosticSeverity.Error, visible: false);

        // Act
        _messenger.Send(new DiagnosticAddedMessage(diagnostic));

        // Assert
        _model.Diagnostics.Should().BeEmpty();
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
        _model.Diagnostics[0].Severity.Should().Be(DiagnosticSeverity.Error);
        _model.Diagnostics[1].Severity.Should().Be(DiagnosticSeverity.Error);
        _model.Diagnostics[2].Severity.Should().Be(DiagnosticSeverity.Warning);
    }

    [Test]
    public void OnDiagnosticAdded_UpdatesCounts()
    {
        // Arrange
        _model.ErrorCount.Should().Be(0);

        // Act
        _messenger.Send(new DiagnosticAddedMessage(CreateDiagnostic(DiagnosticSeverity.Error)));
        _messenger.Send(new DiagnosticAddedMessage(CreateDiagnostic(DiagnosticSeverity.Warning)));
        _messenger.Send(new DiagnosticAddedMessage(CreateDiagnostic(DiagnosticSeverity.Info)));

        // Assert
        _model.ErrorCount.Should().Be(1);
        _model.WarningCount.Should().Be(1);
        _model.MessageCount.Should().Be(1);
    }

    [Test]
    public void OnDiagnosticAdded_AppliesCurrentFilter()
    {
        // Arrange
        _model.ShowErrors = false;

        // Act
        _messenger.Send(new DiagnosticAddedMessage(CreateDiagnostic(DiagnosticSeverity.Error)));

        // Assert
        _model.Diagnostics[0].IsVisible.Should().BeFalse();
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
        _model.Diagnostics.Should().HaveCount(2);

        // Act
        _messenger.Send(new DiagnosticsClearedMessage(null));

        // Assert
        _model.Diagnostics.Should().BeEmpty();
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
        _model.ErrorCount.Should().Be(1);
        _model.WarningCount.Should().Be(1);
        _model.MessageCount.Should().Be(1);

        // Act
        _messenger.Send(new DiagnosticsClearedMessage(null));

        // Assert
        _model.ErrorCount.Should().Be(0);
        _model.WarningCount.Should().Be(0);
        _model.MessageCount.Should().Be(0);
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
        _model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Error).IsVisible.Should().BeTrue();

        // Act
        _model.ShowErrors = false;

        // Assert
        _model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Error).IsVisible.Should().BeFalse();
        _model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Warning).IsVisible.Should().BeTrue();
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
        _model.ShowWarnings = false;

        // Assert
        _model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Error).IsVisible.Should().BeTrue();
        _model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Warning).IsVisible.Should().BeFalse();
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
        _model.ShowMessages = false;

        // Assert
        _model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Error).IsVisible.Should().BeTrue();
        _model.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Info).IsVisible.Should().BeFalse();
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
        var item = _model.Diagnostics[0];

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
        var item = _model.Diagnostics[0];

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
