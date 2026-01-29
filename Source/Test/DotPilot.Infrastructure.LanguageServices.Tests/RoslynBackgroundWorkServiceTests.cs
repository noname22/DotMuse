using AwesomeAssertions;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Threading;
using DotPilot.Core.Messaging;
using DotPilot.Tests.Common;
using Microsoft.Extensions.Logging;
using Moq;

namespace DotPilot.Infrastructure.LanguageServices.Tests;

public sealed class RoslynBackgroundWorkServiceTests : IAsyncDisposable
{
    private readonly Mock<IDispatcher> _dispatcher = new();
    private readonly Mock<ICompletionService> _completionService = new();
    private readonly Mock<IDiagnosticsService> _diagnosticsService = new();
    private readonly Mock<INavigationService> _navigationService = new();
    private readonly TestMessenger _messenger = new();
    private readonly Mock<ILogger<RoslynBackgroundWorkService>> _logger = new();

    private RoslynBackgroundWorkService? _sut;

    public RoslynBackgroundWorkServiceTests()
    {
        _dispatcher.Setup(d => d.Post(It.IsAny<Action>())).Callback<Action>(a => a());
    }

    public async ValueTask DisposeAsync()
    {
        if (_sut != null)
        {
            await _sut.DisposeAsync();
        }
    }

    private RoslynBackgroundWorkService CreateSut()
    {
        _sut = new RoslynBackgroundWorkService(
            _dispatcher.Object,
            _completionService.Object,
            _diagnosticsService.Object,
            _navigationService.Object,
            _messenger,
            _logger.Object);
        return _sut;
    }

    private static async Task WaitForProcessingAsync()
    {
        await Task.Delay(100);
    }

    #region Request

    [Test]
    public void Request_ReturnsRequestId()
    {
        // Arrange
        var sut = CreateSut();
        var request = new CompletionRequest("/test.cs", 1, 1, "code", CompletionTriggerKind.Invoked, null, "", 0);

        // Act
        var result = sut.Request(request);

        // Assert
        result.Should().Be(request.Id);
    }

    #endregion

    #region InvalidateCompletionSession

    [Test]
    public async Task InvalidateCompletionSession_RemovesSessionFromCache()
    {
        // Arrange
        var sut = CreateSut();
        var completionItems = new List<CompletionItem>
        {
            new("Test", "Test", CompletionItemKind.Method, null, null)
        };

        _completionService.Setup(c => c.GetCompletionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string>(), It.IsAny<CompletionTriggerKind>(),
                It.IsAny<char?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompletionInfo(completionItems, false));

        Guid sessionId = Guid.Empty;
        _messenger.Register<CompletionResult>(this, r => sessionId = r.SessionId);

        var completionRequest = new CompletionRequest("/test.cs", 1, 1, "code", CompletionTriggerKind.Invoked, null, "", 0);
        sut.Request(completionRequest);
        await WaitForProcessingAsync();

        // Act
        sut.InvalidateCompletionSession(sessionId);

        // Try to filter using the invalidated session
        CompletionResult? filterResult = null;
        _messenger.Unregister<CompletionResult>(this);
        _messenger.Register<CompletionResult>(this, r => filterResult = r);

        var filterRequest = new CompletionFilterRequest(sessionId, "T");
        sut.Request(filterRequest);
        await WaitForProcessingAsync();

        // Assert
        filterResult.Should().NotBeNull();
        filterResult!.Success.Should().BeFalse();
        filterResult.Error.Should().Be("Session expired");
    }

    #endregion

    #region Completion Processing

    [Test]
    public async Task ProcessCompletion_ReturnsEmptyResult_WhenNoCompletions()
    {
        // Arrange
        var sut = CreateSut();
        _completionService.Setup(c => c.GetCompletionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string>(), It.IsAny<CompletionTriggerKind>(),
                It.IsAny<char?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompletionInfo([], false));

        CompletionResult? result = null;
        _messenger.Register<CompletionResult>(this, r => result = r);

        var request = new CompletionRequest("/test.cs", 1, 1, "code", CompletionTriggerKind.Invoked, null, "", 0);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Items.Should().BeEmpty();
        result.TotalCount.Should().Be(0);
        result.SessionId.Should().Be(Guid.Empty);
    }

    [Test]
    public async Task ProcessCompletion_CachesSession_AndReturnsFilteredResults()
    {
        // Arrange
        var sut = CreateSut();
        var completionItems = new List<CompletionItem>
        {
            new("Apple", "Apple", CompletionItemKind.Method, null, null),
            new("Zebra", "Zebra", CompletionItemKind.Method, null, null),
            new("Application", "Application", CompletionItemKind.Method, null, null)
        };

        _completionService.Setup(c => c.GetCompletionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string>(), It.IsAny<CompletionTriggerKind>(),
                It.IsAny<char?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompletionInfo(completionItems, false));

        CompletionResult? result = null;
        _messenger.Register<CompletionResult>(this, r => result = r);

        var request = new CompletionRequest("/test.cs", 1, 1, "code", CompletionTriggerKind.Invoked, null, "App", 0);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Items.Should().HaveCount(2);
        result.Items.Should().OnlyContain(i => i.Label.StartsWith("App"));
        result.TotalCount.Should().Be(3);
        result.SessionId.Should().NotBe(Guid.Empty);
    }

    [Test]
    public async Task ProcessCompletion_LimitsResultsTo100Items()
    {
        // Arrange
        var sut = CreateSut();
        var completionItems = Enumerable.Range(1, 150)
            .Select(i => new CompletionItem($"Item{i}", $"Item{i}", CompletionItemKind.Method, null, null))
            .ToList();

        _completionService.Setup(c => c.GetCompletionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string>(), It.IsAny<CompletionTriggerKind>(),
                It.IsAny<char?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompletionInfo(completionItems, false));

        CompletionResult? result = null;
        _messenger.Register<CompletionResult>(this, r => result = r);

        var request = new CompletionRequest("/test.cs", 1, 1, "code", CompletionTriggerKind.Invoked, null, "", 0);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Items.Should().HaveCount(100);
        result.TotalCount.Should().Be(150);
    }

    [Test]
    public async Task ProcessCompletion_ReturnsErrorResult_OnException()
    {
        // Arrange
        var sut = CreateSut();
        _completionService.Setup(c => c.GetCompletionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string>(), It.IsAny<CompletionTriggerKind>(),
                It.IsAny<char?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Test error"));

        CompletionResult? result = null;
        _messenger.Register<CompletionResult>(this, r => result = r);

        var request = new CompletionRequest("/test.cs", 1, 1, "code", CompletionTriggerKind.Invoked, null, "", 0);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
        result.Error.Should().Be("Test error");
    }

    #endregion

    #region Completion Filtering

    [Test]
    public async Task ProcessCompletionFilter_ReturnsFilteredItems_FromCache()
    {
        // Arrange
        var sut = CreateSut();
        var completionItems = new List<CompletionItem>
        {
            new("Apple", "Apple", CompletionItemKind.Method, null, null),
            new("Banana", "Banana", CompletionItemKind.Method, null, null),
            new("Apricot", "Apricot", CompletionItemKind.Method, null, null)
        };

        _completionService.Setup(c => c.GetCompletionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string>(), It.IsAny<CompletionTriggerKind>(),
                It.IsAny<char?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompletionInfo(completionItems, false));

        Guid sessionId = Guid.Empty;
        _messenger.Register<CompletionResult>(this, r => sessionId = r.SessionId);

        var completionRequest = new CompletionRequest("/test.cs", 1, 1, "code", CompletionTriggerKind.Invoked, null, "", 0);
        sut.Request(completionRequest);
        await WaitForProcessingAsync();

        // Act
        CompletionResult? filterResult = null;
        _messenger.Unregister<CompletionResult>(this);
        _messenger.Register<CompletionResult>(this, r => filterResult = r);

        var filterRequest = new CompletionFilterRequest(sessionId, "Ap");
        sut.Request(filterRequest);
        await WaitForProcessingAsync();

        // Assert
        filterResult.Should().NotBeNull();
        filterResult!.Success.Should().BeTrue();
        filterResult.Items.Should().HaveCount(2);
        filterResult.Items.Should().OnlyContain(i => i.Label.StartsWith("Ap"));
        filterResult.TotalCount.Should().Be(3);
    }

    [Test]
    public async Task ProcessCompletionFilter_ReturnsError_WhenSessionExpired()
    {
        // Arrange
        var sut = CreateSut();

        CompletionResult? result = null;
        _messenger.Register<CompletionResult>(this, r => result = r);

        var filterRequest = new CompletionFilterRequest(Guid.NewGuid(), "test");

        // Act
        sut.Request(filterRequest);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
        result.Error.Should().Be("Session expired");
    }

    #endregion

    #region Filter and Match Quality

    [Test]
    public async Task FilterAndLimit_ReturnsAllItems_WhenQueryEmpty()
    {
        // Arrange
        var sut = CreateSut();
        var completionItems = new List<CompletionItem>
        {
            new("Zebra", "Zebra", CompletionItemKind.Method, null, null),
            new("Apple", "Apple", CompletionItemKind.Method, null, null),
            new("Banana", "Banana", CompletionItemKind.Method, null, null)
        };

        _completionService.Setup(c => c.GetCompletionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string>(), It.IsAny<CompletionTriggerKind>(),
                It.IsAny<char?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompletionInfo(completionItems, false));

        CompletionResult? result = null;
        _messenger.Register<CompletionResult>(this, r => result = r);

        var request = new CompletionRequest("/test.cs", 1, 1, "code", CompletionTriggerKind.Invoked, null, "", 0);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Items.Should().HaveCount(3);
    }

    [Test]
    public async Task FilterAndLimit_FiltersAndSortsByMatchQuality()
    {
        // Arrange
        var sut = CreateSut();
        var completionItems = new List<CompletionItem>
        {
            new("Contains_test_word", "Contains_test_word", CompletionItemKind.Method, null, null),
            new("test", "test", CompletionItemKind.Method, null, null),
            new("Test", "Test", CompletionItemKind.Method, null, null),
            new("testMethod", "testMethod", CompletionItemKind.Method, null, null)
        };

        _completionService.Setup(c => c.GetCompletionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string>(), It.IsAny<CompletionTriggerKind>(),
                It.IsAny<char?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompletionInfo(completionItems, false));

        CompletionResult? result = null;
        _messenger.Register<CompletionResult>(this, r => result = r);

        var request = new CompletionRequest("/test.cs", 1, 1, "code", CompletionTriggerKind.Invoked, null, "test", 0);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Items.Should().HaveCount(4);
        result.Items![0].Label.Should().Be("test");
        result.Items[1].Label.Should().Be("Test");
        result.Items[2].Label.Should().Be("testMethod");
    }

    [Test]
    [Arguments("AME", "AbandonedMutexException", true)]
    [Arguments("SB", "StringBuilder", true)]
    [Arguments("abc", "aBigCat", true)]
    [Arguments("XYZ", "XtraYoungZebra", true)]
    [Arguments("xyz", "XtraYoungZebra", true)]
    [Arguments("ABC", "ab_cd", false)]
    [Arguments("AM", "aMember", true)]
    public async Task CamelCaseMatch_MatchesUpperCaseInitials(string query, string itemLabel, bool shouldMatch)
    {
        // Arrange
        var sut = CreateSut();
        var completionItems = new List<CompletionItem>
        {
            new(itemLabel, itemLabel, CompletionItemKind.Method, null, null),
            new("NoMatch", "NoMatch", CompletionItemKind.Method, null, null)
        };

        _completionService.Setup(c => c.GetCompletionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string>(), It.IsAny<CompletionTriggerKind>(),
                It.IsAny<char?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompletionInfo(completionItems, false));

        CompletionResult? result = null;
        _messenger.Register<CompletionResult>(this, r => result = r);

        var request = new CompletionRequest("/test.cs", 1, 1, "code", CompletionTriggerKind.Invoked, null, query, 0);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        if (shouldMatch)
        {
            result!.Items.Should().Contain(i => i.Label == itemLabel);
        }
        else
        {
            result!.Items.Should().NotContain(i => i.Label == itemLabel);
        }
    }

    #endregion

    #region Signature Help

    [Test]
    public async Task ProcessSignatureHelp_ReturnsResult_OnSuccess()
    {
        // Arrange
        var sut = CreateSut();
        var signatureHelp = new SignatureHelpInfo(
            [new SignatureInfo("void Method(int x)", null, [new ParameterInfo("x", "Parameter x")])],
            0,
            0);

        _completionService.Setup(c => c.GetSignatureHelpAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(signatureHelp);

        SignatureHelpResult? result = null;
        _messenger.Register<SignatureHelpResult>(this, r => result = r);

        var request = new SignatureHelpRequest("/test.cs", 1, 1, "code");

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.SignatureHelp.Should().Be(signatureHelp);
    }

    [Test]
    public async Task ProcessSignatureHelp_ReturnsErrorResult_OnException()
    {
        // Arrange
        var sut = CreateSut();
        _completionService.Setup(c => c.GetSignatureHelpAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Signature error"));

        SignatureHelpResult? result = null;
        _messenger.Register<SignatureHelpResult>(this, r => result = r);

        var request = new SignatureHelpRequest("/test.cs", 1, 1, "code");

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
        result.Error.Should().Be("Signature error");
    }

    #endregion

    #region Hover Info

    [Test]
    public async Task ProcessHoverInfo_ReturnsResult_OnSuccess()
    {
        // Arrange
        var sut = CreateSut();
        _completionService.Setup(c => c.GetHoverInfoAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync("Hover information");

        HoverInfoResult? result = null;
        _messenger.Register<HoverInfoResult>(this, r => result = r);

        var request = new HoverInfoRequest("/test.cs", 1, 1);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.HoverInfo.Should().Be("Hover information");
    }

    [Test]
    public async Task ProcessHoverInfo_ReturnsErrorResult_OnException()
    {
        // Arrange
        var sut = CreateSut();
        _completionService.Setup(c => c.GetHoverInfoAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Hover error"));

        HoverInfoResult? result = null;
        _messenger.Register<HoverInfoResult>(this, r => result = r);

        var request = new HoverInfoRequest("/test.cs", 1, 1);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
        result.Error.Should().Be("Hover error");
    }

    #endregion

    #region Diagnostics

    [Test]
    public async Task ProcessDiagnostics_ReturnsResult_OnSuccess()
    {
        // Arrange
        var sut = CreateSut();
        var diagnostics = new List<DiagnosticInfo>
        {
            new("CS0001", "Error message", DiagnosticSeverity.Error, "/test.cs", 1, 1, 1, 10)
        };

        _diagnosticsService.Setup(d => d.GetDiagnosticsAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(diagnostics);

        DiagnosticsResult? result = null;
        _messenger.Register<DiagnosticsResult>(this, r => result = r);

        var request = new DiagnosticsRequest("/test.cs");

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Diagnostics.Should().BeEquivalentTo(diagnostics);
    }

    [Test]
    public async Task ProcessDiagnostics_ReturnsErrorResult_OnException()
    {
        // Arrange
        var sut = CreateSut();
        _diagnosticsService.Setup(d => d.GetDiagnosticsAsync(
                It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Diagnostics error"));

        DiagnosticsResult? result = null;
        _messenger.Register<DiagnosticsResult>(this, r => result = r);

        var request = new DiagnosticsRequest("/test.cs");

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
        result.Error.Should().Be("Diagnostics error");
    }

    #endregion

    #region Go To Definition

    [Test]
    public async Task ProcessGoToDefinition_ReturnsResult_OnSuccess()
    {
        // Arrange
        var sut = CreateSut();
        var locations = new List<Location>
        {
            new("/test.cs", 10, 5, 10, 15, "TestMethod")
        };

        _navigationService.Setup(n => n.GoToDefinitionAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(locations);

        GoToDefinitionResult? result = null;
        _messenger.Register<GoToDefinitionResult>(this, r => result = r);

        var request = new GoToDefinitionRequest("/test.cs", 1, 1);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Locations.Should().BeEquivalentTo(locations);
    }

    [Test]
    public async Task ProcessGoToDefinition_ReturnsErrorResult_OnException()
    {
        // Arrange
        var sut = CreateSut();
        _navigationService.Setup(n => n.GoToDefinitionAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Definition error"));

        GoToDefinitionResult? result = null;
        _messenger.Register<GoToDefinitionResult>(this, r => result = r);

        var request = new GoToDefinitionRequest("/test.cs", 1, 1);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
        result.Error.Should().Be("Definition error");
    }

    #endregion

    #region Find References

    [Test]
    public async Task ProcessFindReferences_ReturnsResult_OnSuccess()
    {
        // Arrange
        var sut = CreateSut();
        var locations = new List<Location>
        {
            new("/test.cs", 10, 5, 10, 15),
            new("/test.cs", 20, 5, 20, 15)
        };

        _navigationService.Setup(n => n.FindReferencesAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(locations);

        FindReferencesResult? result = null;
        _messenger.Register<FindReferencesResult>(this, r => result = r);

        var request = new FindReferencesRequest("/test.cs", 1, 1);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Locations.Should().BeEquivalentTo(locations);
    }

    [Test]
    public async Task ProcessFindReferences_ReturnsErrorResult_OnException()
    {
        // Arrange
        var sut = CreateSut();
        _navigationService.Setup(n => n.FindReferencesAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("References error"));

        FindReferencesResult? result = null;
        _messenger.Register<FindReferencesResult>(this, r => result = r);

        var request = new FindReferencesRequest("/test.cs", 1, 1);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
        result.Error.Should().Be("References error");
    }

    #endregion

    #region Find Implementations

    [Test]
    public async Task ProcessFindImplementations_ReturnsResult_OnSuccess()
    {
        // Arrange
        var sut = CreateSut();
        var locations = new List<Location>
        {
            new("/impl.cs", 5, 1, 5, 20, "Implementation")
        };

        _navigationService.Setup(n => n.FindImplementationsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(locations);

        FindImplementationsResult? result = null;
        _messenger.Register<FindImplementationsResult>(this, r => result = r);

        var request = new FindImplementationsRequest("/test.cs", 1, 1);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Locations.Should().BeEquivalentTo(locations);
    }

    [Test]
    public async Task ProcessFindImplementations_ReturnsErrorResult_OnException()
    {
        // Arrange
        var sut = CreateSut();
        _navigationService.Setup(n => n.FindImplementationsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Implementations error"));

        FindImplementationsResult? result = null;
        _messenger.Register<FindImplementationsResult>(this, r => result = r);

        var request = new FindImplementationsRequest("/test.cs", 1, 1);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
        result.Error.Should().Be("Implementations error");
    }

    #endregion

    #region Document Highlight

    [Test]
    public async Task ProcessDocumentHighlight_ConvertsLocationsToHighlights()
    {
        // Arrange
        var sut = CreateSut();
        var locations = new List<Location>
        {
            new("/test.cs", 10, 5, 10, 15),
            new("/test.cs", 20, 8, 20, 18)
        };

        _navigationService.Setup(n => n.GetDocumentHighlightsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(locations);

        DocumentHighlightResult? result = null;
        _messenger.Register<DocumentHighlightResult>(this, r => result = r);

        var request = new DocumentHighlightRequest("/test.cs", 1, 1);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Highlights.Should().HaveCount(2);
        result.Highlights![0].Should().BeEquivalentTo(new DocumentHighlight(10, 5, 10, 15));
        result.Highlights[1].Should().BeEquivalentTo(new DocumentHighlight(20, 8, 20, 18));
    }

    [Test]
    public async Task ProcessDocumentHighlight_ReturnsErrorResult_OnException()
    {
        // Arrange
        var sut = CreateSut();
        _navigationService.Setup(n => n.GetDocumentHighlightsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Highlight error"));

        DocumentHighlightResult? result = null;
        _messenger.Register<DocumentHighlightResult>(this, r => result = r);

        var request = new DocumentHighlightRequest("/test.cs", 1, 1);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        result.Should().NotBeNull();
        result!.Success.Should().BeFalse();
        result.Error.Should().Be("Highlight error");
    }

    #endregion

    #region Result Dispatching

    [Test]
    public async Task DispatchResult_SendsResultViaMessenger()
    {
        // Arrange
        var sut = CreateSut();
        _completionService.Setup(c => c.GetCompletionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<string>(), It.IsAny<CompletionTriggerKind>(),
                It.IsAny<char?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompletionInfo([], false));

        var messagesReceived = new List<RoslynWorkResult>();
        _messenger.Register<CompletionResult>(this, r => messagesReceived.Add(r));

        var request = new CompletionRequest("/test.cs", 1, 1, "code", CompletionTriggerKind.Invoked, null, "", 0);

        // Act
        sut.Request(request);
        await WaitForProcessingAsync();

        // Assert
        messagesReceived.Should().HaveCount(1);
        messagesReceived[0].RequestId.Should().Be(request.Id);
    }

    #endregion
}
