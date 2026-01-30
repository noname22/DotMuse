using System.IO.Abstractions;
using AwesomeAssertions;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Tests.Common;
using DotPilot.Ui.Abstractions;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Models;
using DotPilot.Ui.Presenters;
using Moq;

namespace DotPilot.Ui.Presenters.Tests.Presenters;

public class SolutionExplorerPresenterTests
{
    private readonly Mock<ISolutionExplorerView> _viewMock;
    private readonly Mock<IViewFactory> _viewFactoryMock;
    private readonly Mock<ISolutionService> _solutionServiceMock;
    private readonly Mock<IFileDialogService> _fileDialogServiceMock;
    private readonly Mock<IFileSystem> _fileSystemMock;
    private readonly Mock<IFile> _fileMock;
    private readonly Mock<IDirectory> _directoryMock;
    private readonly Mock<IProcessRunner> _processRunnerMock;
    private readonly TestMessenger _messenger;
    private readonly SolutionExplorerPresenter _sut;

    public SolutionExplorerPresenterTests()
    {
        _viewMock = new Mock<ISolutionExplorerView>();
        _viewFactoryMock = new Mock<IViewFactory>();
        _viewFactoryMock.Setup(f => f.Create<ISolutionExplorerView>()).Returns(_viewMock.Object);

        _solutionServiceMock = new Mock<ISolutionService>();
        _fileDialogServiceMock = new Mock<IFileDialogService>();

        _fileMock = new Mock<IFile>();
        _directoryMock = new Mock<IDirectory>();
        _fileSystemMock = new Mock<IFileSystem>();
        _fileSystemMock.Setup(fs => fs.File).Returns(_fileMock.Object);
        _fileSystemMock.Setup(fs => fs.Directory).Returns(_directoryMock.Object);

        _processRunnerMock = new Mock<IProcessRunner>();
        _messenger = new TestMessenger();

        _sut = new SolutionExplorerPresenter(
            _viewFactoryMock.Object,
            _solutionServiceMock.Object,
            _fileDialogServiceMock.Object,
            _fileSystemMock.Object,
            _messenger,
            _processRunnerMock.Object);
    }

    #region Constructor Tests

    [Test]
    public void Constructor_CreatesViewViaFactory()
    {
        // Assert
        _viewFactoryMock.Verify(f => f.Create<ISolutionExplorerView>(), Times.Once);
    }

    [Test]
    public void Constructor_SetsViewDataContextToModel()
    {
        // Assert
        _viewMock.VerifySet(v => v.DataContext = _sut.Model, Times.Once);
    }

    [Test]
    public void Constructor_SetsViewTitleAndId()
    {
        // Assert
        _viewMock.VerifySet(v => v.Title = "Solution Explorer", Times.Once);
        _viewMock.VerifySet(v => v.Id = "SolutionExplorer", Times.Once);
    }

    [Test]
    public void Constructor_SubscribesToViewEvents()
    {
        // Arrange
        var viewMock = new Mock<ISolutionExplorerView>();
        var viewFactoryMock = new Mock<IViewFactory>();
        viewFactoryMock.Setup(f => f.Create<ISolutionExplorerView>()).Returns(viewMock.Object);

        // Act
        _ = new SolutionExplorerPresenter(
            viewFactoryMock.Object,
            _solutionServiceMock.Object,
            _fileDialogServiceMock.Object,
            _fileSystemMock.Object,
            new TestMessenger(),
            _processRunnerMock.Object);

        // Assert
        viewMock.VerifyAdd(v => v.SelectionChanged += It.IsAny<EventHandler<IReadOnlyList<SolutionTreeNodeModel>>>(), Times.Once);
        viewMock.VerifyAdd(v => v.NodeDoubleClicked += It.IsAny<EventHandler<SolutionTreeNodeModel>>(), Times.Once);
        viewMock.VerifyAdd(v => v.InlineEditCompleted += It.IsAny<EventHandler<InlineEditCompletedEventArgs>>(), Times.Once);
        viewMock.VerifyAdd(v => v.InlineEditCancelled += It.IsAny<EventHandler<SolutionTreeNodeModel>>(), Times.Once);
        viewMock.VerifyAdd(v => v.CopyRequested += It.IsAny<EventHandler>(), Times.Once);
        viewMock.VerifyAdd(v => v.CutRequested += It.IsAny<EventHandler>(), Times.Once);
        viewMock.VerifyAdd(v => v.PasteRequested += It.IsAny<EventHandler<SolutionTreeNodeModel?>>(), Times.Once);
        viewMock.VerifyAdd(v => v.DeleteRequested += It.IsAny<EventHandler>(), Times.Once);
        viewMock.VerifyAdd(v => v.RenameRequested += It.IsAny<EventHandler>(), Times.Once);
        viewMock.VerifyAdd(v => v.RevealInFileManagerRequested += It.IsAny<EventHandler<SolutionTreeNodeModel>>(), Times.Once);
        viewMock.VerifyAdd(v => v.NewFileRequested += It.IsAny<EventHandler<SolutionTreeNodeModel>>(), Times.Once);
        viewMock.VerifyAdd(v => v.NewDirectoryRequested += It.IsAny<EventHandler<SolutionTreeNodeModel>>(), Times.Once);
        viewMock.VerifyAdd(v => v.EditProjectFileRequested += It.IsAny<EventHandler<SolutionTreeNodeModel>>(), Times.Once);
        viewMock.VerifyAdd(v => v.RemoveFromSolutionRequested += It.IsAny<EventHandler<SolutionTreeNodeModel>>(), Times.Once);
        viewMock.VerifyAdd(v => v.DeleteProjectRequested += It.IsAny<EventHandler<SolutionTreeNodeModel>>(), Times.Once);
        viewMock.VerifyAdd(v => v.DeleteProjectsRequested += It.IsAny<EventHandler<IReadOnlyList<SolutionTreeNodeModel>>>(), Times.Once);
        viewMock.VerifyAdd(v => v.EditSolutionFileRequested += It.IsAny<EventHandler<SolutionTreeNodeModel>>(), Times.Once);
        viewMock.VerifyAdd(v => v.AddExistingProjectRequested += It.IsAny<EventHandler>(), Times.Once);
    }

    [Test]
    public void Constructor_BuildsTree_WhenCurrentSolutionExists()
    {
        // Arrange
        var solution = CreateTestSolution("ExistingSolution");
        var solutionServiceMock = new Mock<ISolutionService>();
        solutionServiceMock.Setup(s => s.CurrentSolution).Returns(solution);

        var viewMock = new Mock<ISolutionExplorerView>();
        var viewFactoryMock = new Mock<IViewFactory>();
        viewFactoryMock.Setup(f => f.Create<ISolutionExplorerView>()).Returns(viewMock.Object);

        // Act
        var presenter = new SolutionExplorerPresenter(
            viewFactoryMock.Object,
            solutionServiceMock.Object,
            _fileDialogServiceMock.Object,
            _fileSystemMock.Object,
            new TestMessenger(),
            _processRunnerMock.Object);

        // Assert
        presenter.Model.RootNodes.Should().HaveCount(1);
        presenter.Model.RootNodes[0].Name.Should().Be("ExistingSolution");
    }

    #endregion

    #region Message Handler Tests

    [Test]
    public void OnSolutionLoading_SetsIsLoadingTrue()
    {
        // Arrange
        _sut.Model.IsLoading = false;

        // Act
        _messenger.Send(new SolutionLoadingMessage());

        // Assert
        _sut.Model.IsLoading.Should().BeTrue();
    }

    [Test]
    public void OnSolutionLoaded_SetsIsLoadingFalseAndBuildsTree()
    {
        // Arrange
        _sut.Model.IsLoading = true;
        var solution = CreateTestSolution("TestSolution");

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        _sut.Model.IsLoading.Should().BeFalse();
        _sut.Model.RootNodes.Should().HaveCount(1);
        _sut.Model.RootNodes[0].Name.Should().Be("TestSolution");
    }

    [Test]
    public void OnSolutionClosed_ClearsRootNodesAndFilterText()
    {
        // Arrange
        var solution = CreateTestSolution("TestSolution");
        _messenger.Send(new SolutionLoadedMessage(solution));
        _sut.Model.FilterText = "filter";

        // Act
        _messenger.Send(new SolutionClosedMessage());

        // Assert
        _sut.Model.RootNodes.Should().BeEmpty();
        _sut.Model.FilterText.Should().BeEmpty();
    }

    [Test]
    public void OnSolutionClosed_SetsIsLoadingFalse()
    {
        // Arrange
        _sut.Model.IsLoading = true;

        // Act
        _messenger.Send(new SolutionClosedMessage());

        // Assert
        _sut.Model.IsLoading.Should().BeFalse();
    }

    #endregion

    #region Tree Building Tests

    [Test]
    public void BuildTree_CreatesSolutionNodeAsRoot()
    {
        // Arrange
        var solution = CreateTestSolution("MySolution");

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        _sut.Model.RootNodes.Should().HaveCount(1);
        var root = _sut.Model.RootNodes[0];
        root.Kind.Should().Be(SolutionNodeKind.Solution);
        root.Name.Should().Be("MySolution");
        root.FilePath.Should().Be("/path/to/MySolution.sln");
    }

    [Test]
    public void BuildTree_AddsFoldersInAlphabeticalOrder()
    {
        // Arrange
        var solution = new SolutionInfo(
            FilePath: "/path/to/Solution.sln",
            Name: "Solution",
            Projects: [],
            Folders: [
                new SolutionFolder("Zebra", [], []),
                new SolutionFolder("Alpha", [], []),
                new SolutionFolder("Middle", [], [])
            ],
            BuildTypes: [],
            Platforms: []);

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        var root = _sut.Model.RootNodes[0];
        root.Children.Should().HaveCount(3);
        root.Children[0].Name.Should().Be("Alpha");
        root.Children[1].Name.Should().Be("Middle");
        root.Children[2].Name.Should().Be("Zebra");
    }

    [Test]
    public void BuildTree_AddsProjectsInAlphabeticalOrder()
    {
        // Arrange
        var solution = new SolutionInfo(
            FilePath: "/path/to/Solution.sln",
            Name: "Solution",
            Projects: [
                CreateTestProject("Zoo"),
                CreateTestProject("Apple"),
                CreateTestProject("Banana")
            ],
            Folders: [],
            BuildTypes: [],
            Platforms: []);

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        var root = _sut.Model.RootNodes[0];
        root.Children.Should().HaveCount(3);
        root.Children[0].Name.Should().Be("Apple");
        root.Children[1].Name.Should().Be("Banana");
        root.Children[2].Name.Should().Be("Zoo");
    }

    [Test]
    public void BuildTree_CreatesNestedFolderStructure()
    {
        // Arrange
        var innerFolder = new SolutionFolder("Inner", [], []);
        var outerFolder = new SolutionFolder("Outer", [], [innerFolder]);
        var solution = new SolutionInfo(
            FilePath: "/path/to/Solution.sln",
            Name: "Solution",
            Projects: [],
            Folders: [outerFolder],
            BuildTypes: [],
            Platforms: []);

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        var root = _sut.Model.RootNodes[0];
        root.Children.Should().HaveCount(1);
        root.Children[0].Name.Should().Be("Outer");
        root.Children[0].Children.Should().HaveCount(1);
        root.Children[0].Children[0].Name.Should().Be("Inner");
    }

    [Test]
    public void BuildTree_AddsDocumentsToProject()
    {
        // Arrange
        var documents = new[]
        {
            new DocumentInfo("/project/File1.cs", "File1.cs", DocumentKind.CSharp, []),
            new DocumentInfo("/project/File2.cs", "File2.cs", DocumentKind.CSharp, [])
        };
        var project = CreateTestProject("TestProject", documents);
        var solution = new SolutionInfo(
            FilePath: "/path/to/Solution.sln",
            Name: "Solution",
            Projects: [project],
            Folders: [],
            BuildTypes: [],
            Platforms: []);

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        var root = _sut.Model.RootNodes[0];
        var projectNode = root.Children[0];
        projectNode.Children.Should().HaveCount(2);
        projectNode.Children[0].Name.Should().Be("File1.cs");
        projectNode.Children[1].Name.Should().Be("File2.cs");
    }

    [Test]
    public void BuildTree_GroupsDocumentsByFolder()
    {
        // Arrange
        var documents = new[]
        {
            new DocumentInfo("/project/Controllers/HomeController.cs", "HomeController.cs", DocumentKind.CSharp, ["Controllers"]),
            new DocumentInfo("/project/Controllers/ApiController.cs", "ApiController.cs", DocumentKind.CSharp, ["Controllers"]),
            new DocumentInfo("/project/Program.cs", "Program.cs", DocumentKind.CSharp, [])
        };
        var project = CreateTestProject("TestProject", documents);
        var solution = new SolutionInfo(
            FilePath: "/path/to/Solution.sln",
            Name: "Solution",
            Projects: [project],
            Folders: [],
            BuildTypes: [],
            Platforms: []);

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        var projectNode = _sut.Model.RootNodes[0].Children[0];
        projectNode.Children.Should().HaveCount(2);

        // Root document first (empty folder key comes before "Controllers")
        projectNode.Children[0].Name.Should().Be("Program.cs");

        // Then folder
        projectNode.Children[1].Name.Should().Be("Controllers");
        projectNode.Children[1].Children.Should().HaveCount(2);
    }

    [Test]
    public void BuildTree_ExcludesObjBinAndGitFolders()
    {
        // Arrange
        var documents = new[]
        {
            new DocumentInfo("/project/obj/Debug/file.cs", "file.cs", DocumentKind.CSharp, ["obj", "Debug"]),
            new DocumentInfo("/project/bin/Release/app.dll", "app.dll", DocumentKind.Unknown, ["bin", "Release"]),
            new DocumentInfo("/project/.git/config", "config", DocumentKind.Unknown, [".git"]),
            new DocumentInfo("/project/Valid.cs", "Valid.cs", DocumentKind.CSharp, [])
        };
        var project = CreateTestProject("TestProject", documents);
        var solution = new SolutionInfo(
            FilePath: "/path/to/Solution.sln",
            Name: "Solution",
            Projects: [project],
            Folders: [],
            BuildTypes: [],
            Platforms: []);

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        var projectNode = _sut.Model.RootNodes[0].Children[0];
        projectNode.Children.Should().HaveCount(1);
        projectNode.Children[0].Name.Should().Be("Valid.cs");
    }

    [Test]
    public void BuildTree_ExpandsSolutionNode()
    {
        // Arrange
        var solution = CreateTestSolution("TestSolution");

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        _sut.Model.RootNodes[0].IsExpanded.Should().BeTrue();
    }

    #endregion

    #region Static Helper Tests

    [Test]
    public void GetNodeKindFromExtension_ReturnsCSharpFile_ForCsExtension()
    {
        // Act
        var result = SolutionExplorerPresenter.GetNodeKindFromExtension("/path/to/file.cs");

        // Assert
        result.Should().Be(SolutionNodeKind.CSharpFile);
    }

    [Test]
    public void GetNodeKindFromExtension_ReturnsRazorFile_ForRazorExtension()
    {
        // Act
        var resultRazor = SolutionExplorerPresenter.GetNodeKindFromExtension("/path/to/file.razor");
        var resultCshtml = SolutionExplorerPresenter.GetNodeKindFromExtension("/path/to/file.cshtml");

        // Assert
        resultRazor.Should().Be(SolutionNodeKind.RazorFile);
        resultCshtml.Should().Be(SolutionNodeKind.RazorFile);
    }

    [Test]
    public void GetNodeKindFromExtension_ReturnsXamlFile_ForXamlExtension()
    {
        // Act
        var resultXaml = SolutionExplorerPresenter.GetNodeKindFromExtension("/path/to/file.xaml");
        var resultAxaml = SolutionExplorerPresenter.GetNodeKindFromExtension("/path/to/file.axaml");

        // Assert
        resultXaml.Should().Be(SolutionNodeKind.XamlFile);
        resultAxaml.Should().Be(SolutionNodeKind.XamlFile);
    }

    [Test]
    public void GetNodeKindFromExtension_ReturnsJsonFile_ForJsonExtension()
    {
        // Act
        var result = SolutionExplorerPresenter.GetNodeKindFromExtension("/path/to/file.json");

        // Assert
        result.Should().Be(SolutionNodeKind.JsonFile);
    }

    [Test]
    public void GetNodeKindFromExtension_ReturnsXmlFile_ForXmlExtension()
    {
        // Act
        var result = SolutionExplorerPresenter.GetNodeKindFromExtension("/path/to/file.xml");

        // Assert
        result.Should().Be(SolutionNodeKind.XmlFile);
    }

    [Test]
    public void GetNodeKindFromExtension_ReturnsXmlFile_ForCsprojExtension()
    {
        // Act
        var resultCsproj = SolutionExplorerPresenter.GetNodeKindFromExtension("/path/to/file.csproj");
        var resultProps = SolutionExplorerPresenter.GetNodeKindFromExtension("/path/to/file.props");
        var resultTargets = SolutionExplorerPresenter.GetNodeKindFromExtension("/path/to/file.targets");

        // Assert
        resultCsproj.Should().Be(SolutionNodeKind.XmlFile);
        resultProps.Should().Be(SolutionNodeKind.XmlFile);
        resultTargets.Should().Be(SolutionNodeKind.XmlFile);
    }

    [Test]
    public void GetNodeKindFromExtension_ReturnsFile_ForUnknownExtension()
    {
        // Act
        var result = SolutionExplorerPresenter.GetNodeKindFromExtension("/path/to/file.unknown");

        // Assert
        result.Should().Be(SolutionNodeKind.File);
    }

    [Test]
    public void GetNodeKindFromDocKind_MapsAllDocumentKindsCorrectly()
    {
        // Arrange
        var solution = new SolutionInfo(
            FilePath: "/path/to/Solution.sln",
            Name: "Solution",
            Projects: [CreateTestProject("TestProject", [
                new DocumentInfo("/project/file.cs", "file.cs", DocumentKind.CSharp, []),
                new DocumentInfo("/project/file.razor", "file.razor", DocumentKind.Razor, []),
                new DocumentInfo("/project/file.xaml", "file.xaml", DocumentKind.Xaml, []),
                new DocumentInfo("/project/file.json", "file.json", DocumentKind.Json, []),
                new DocumentInfo("/project/file.xml", "file.xml", DocumentKind.Xml, []),
                new DocumentInfo("/project/file.txt", "file.txt", DocumentKind.Unknown, [])
            ])],
            Folders: [],
            BuildTypes: [],
            Platforms: []);

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        var projectNode = _sut.Model.RootNodes[0].Children[0];
        projectNode.Children[0].Kind.Should().Be(SolutionNodeKind.CSharpFile);
        projectNode.Children[1].Kind.Should().Be(SolutionNodeKind.JsonFile);
        projectNode.Children[2].Kind.Should().Be(SolutionNodeKind.RazorFile);
        projectNode.Children[3].Kind.Should().Be(SolutionNodeKind.File);
        projectNode.Children[4].Kind.Should().Be(SolutionNodeKind.XamlFile);
        projectNode.Children[5].Kind.Should().Be(SolutionNodeKind.XmlFile);
    }

    #endregion

    #region View Event Handler Tests

    [Test]
    public void OnSelectionChanged_UpdatesModelSelectedNodes()
    {
        // Arrange
        var nodes = new List<SolutionTreeNodeModel>
        {
            CreateTestNode("File1.cs", SolutionNodeKind.CSharpFile),
            CreateTestNode("File2.cs", SolutionNodeKind.CSharpFile)
        };

        // Act
        _viewMock.Raise(v => v.SelectionChanged += null, this, (IReadOnlyList<SolutionTreeNodeModel>)nodes);

        // Assert
        _sut.Model.SelectedNodes.Should().HaveCount(2);
    }

    [Test]
    public void OnSelectionChanged_SetsSelectedNodeToFirstItem()
    {
        // Arrange
        var node1 = CreateTestNode("First.cs", SolutionNodeKind.CSharpFile);
        var node2 = CreateTestNode("Second.cs", SolutionNodeKind.CSharpFile);
        var nodes = new List<SolutionTreeNodeModel> { node1, node2 };

        // Act
        _viewMock.Raise(v => v.SelectionChanged += null, this, (IReadOnlyList<SolutionTreeNodeModel>)nodes);

        // Assert
        _sut.Model.SelectedNode.Should().Be(node1);
    }

    [Test]
    public void OnSelectionChanged_SetsSelectedNodeToNull_WhenEmpty()
    {
        // Arrange
        var nodes = new List<SolutionTreeNodeModel>();

        // Act
        _viewMock.Raise(v => v.SelectionChanged += null, this, (IReadOnlyList<SolutionTreeNodeModel>)nodes);

        // Assert
        _sut.Model.SelectedNode.Should().BeNull();
    }

    [Test]
    public void OnNodeDoubleClicked_SendsDocumentOpenedMessage_ForFile()
    {
        // Arrange
        DocumentOpenedMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<DocumentOpenedMessage>(recipient, msg => capturedMessage = msg);

        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");

        // Act
        _viewMock.Raise(v => v.NodeDoubleClicked += null, this, node);

        // Assert
        capturedMessage.Should().NotBeNull();
        capturedMessage!.FilePath.Should().Be("/path/to/File.cs");
    }

    [Test]
    public void OnNodeDoubleClicked_DoesNothing_ForDirectory()
    {
        // Arrange
        DocumentOpenedMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<DocumentOpenedMessage>(recipient, msg => capturedMessage = msg);

        var node = CreateTestNode("Folder", SolutionNodeKind.Folder, "/path/to/Folder");

        // Act
        _viewMock.Raise(v => v.NodeDoubleClicked += null, this, node);

        // Assert
        capturedMessage.Should().BeNull();
    }

    [Test]
    public void OnInlineEditCompleted_CreatesNewFile_ForNewFileMode()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("placeholder.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/placeholder.cs", parent);
        node.IsNew = true;
        parent.Children.Add(node);

        var args = new InlineEditCompletedEventArgs(node, "NewFile.cs", InlineEditMode.NewFile);

        // Act
        _viewMock.Raise(v => v.InlineEditCompleted += null, this, args);

        // Assert
        _fileMock.Verify(f => f.WriteAllText("/path/to/Parent/NewFile.cs", string.Empty), Times.Once);
    }

    [Test]
    public void OnInlineEditCompleted_CreatesNewDirectory_ForNewDirectoryMode()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("placeholder", SolutionNodeKind.Folder, "/path/to/Parent/placeholder", parent);
        node.IsNew = true;
        parent.Children.Add(node);

        var args = new InlineEditCompletedEventArgs(node, "NewFolder", InlineEditMode.NewDirectory);

        // Act
        _viewMock.Raise(v => v.InlineEditCompleted += null, this, args);

        // Assert
        _directoryMock.Verify(d => d.CreateDirectory("/path/to/Parent/NewFolder"), Times.Once);
    }

    [Test]
    public void OnInlineEditCompleted_RenamesFile_ForRenameFileMode()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("OldName.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/OldName.cs", parent);
        parent.Children.Add(node);

        var args = new InlineEditCompletedEventArgs(node, "NewName.cs", InlineEditMode.RenameFile);

        // Act
        _viewMock.Raise(v => v.InlineEditCompleted += null, this, args);

        // Assert
        _fileMock.Verify(f => f.Move("/path/to/Parent/OldName.cs", "/path/to/Parent/NewName.cs"), Times.Once);
    }

    [Test]
    public async Task OnInlineEditCompleted_RenamesProject_ForRenameProjectMode()
    {
        // Arrange
        var projectId = Guid.NewGuid();
        var node = new SolutionTreeNodeModel("OldProject", "/path/to/OldProject.csproj", SolutionNodeKind.Project, null, projectId);
        var args = new InlineEditCompletedEventArgs(node, "NewProject", InlineEditMode.RenameProject);

        // Act
        _viewMock.Raise(v => v.InlineEditCompleted += null, this, args);
        await Task.Delay(50);

        // Assert
        _solutionServiceMock.Verify(s => s.RenameProjectAsync(projectId, "NewProject", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public void OnInlineEditCancelled_RemovesPlaceholderNode()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var placeholder = CreateTestNode("NewFile.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/NewFile.cs", parent);
        placeholder.IsNew = true;
        parent.Children.Add(placeholder);

        // Act
        _viewMock.Raise(v => v.InlineEditCancelled += null, this, placeholder);

        // Assert
        parent.Children.Should().BeEmpty();
    }

    [Test]
    public void OnCopyRequested_CallsPerformCopy()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");
        _viewMock.Raise(v => v.SelectionChanged += null, this, (IReadOnlyList<SolutionTreeNodeModel>)[node]);

        // Act
        _viewMock.Raise(v => v.CopyRequested += null, this, EventArgs.Empty);

        // Assert
        _sut.Model.ClipboardOperation.Should().Be(ClipboardOperation.Copy);
        _sut.Model.ClipboardNodes.Should().HaveCount(1);
    }

    [Test]
    public void OnCutRequested_CallsPerformCut()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");
        _viewMock.Raise(v => v.SelectionChanged += null, this, (IReadOnlyList<SolutionTreeNodeModel>)[node]);

        // Act
        _viewMock.Raise(v => v.CutRequested += null, this, EventArgs.Empty);

        // Assert
        _sut.Model.ClipboardOperation.Should().Be(ClipboardOperation.Cut);
        _sut.Model.ClipboardNodes.Should().HaveCount(1);
        node.IsCut.Should().BeTrue();
    }

    [Test]
    public void OnNewFileRequested_StartsInlineEditWithNewFileMode()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");

        // Act
        _viewMock.Raise(v => v.NewFileRequested += null, this, parent);

        // Assert
        parent.Children.Should().HaveCount(1);
        _viewMock.Verify(v => v.StartInlineEdit(It.IsAny<SolutionTreeNodeModel>(), InlineEditMode.NewFile), Times.Once);
    }

    [Test]
    public void OnNewDirectoryRequested_StartsInlineEditWithNewDirectoryMode()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");

        // Act
        _viewMock.Raise(v => v.NewDirectoryRequested += null, this, parent);

        // Assert
        parent.Children.Should().HaveCount(1);
        _viewMock.Verify(v => v.StartInlineEdit(It.IsAny<SolutionTreeNodeModel>(), InlineEditMode.NewDirectory), Times.Once);
    }

    [Test]
    public void OnEditProjectFileRequested_SendsDocumentOpenedMessage()
    {
        // Arrange
        DocumentOpenedMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<DocumentOpenedMessage>(recipient, msg => capturedMessage = msg);

        var node = new SolutionTreeNodeModel("Project", "/path/to/Project.csproj", SolutionNodeKind.Project, null);

        // Act
        _viewMock.Raise(v => v.EditProjectFileRequested += null, this, node);

        // Assert
        capturedMessage.Should().NotBeNull();
        capturedMessage!.FilePath.Should().Be("/path/to/Project.csproj");
    }

    [Test]
    public void OnEditSolutionFileRequested_SendsDocumentOpenedMessage()
    {
        // Arrange
        DocumentOpenedMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<DocumentOpenedMessage>(recipient, msg => capturedMessage = msg);

        var node = new SolutionTreeNodeModel("Solution", "/path/to/Solution.sln", SolutionNodeKind.Solution, null);

        // Act
        _viewMock.Raise(v => v.EditSolutionFileRequested += null, this, node);

        // Assert
        capturedMessage.Should().NotBeNull();
        capturedMessage!.FilePath.Should().Be("/path/to/Solution.sln");
    }

    [Test]
    public async Task OnRemoveFromSolutionRequested_ConfirmsAndRemovesProject()
    {
        // Arrange
        var projectId = Guid.NewGuid();
        var parent = CreateTestNode("Solution", SolutionNodeKind.Solution, "/path/to/Solution.sln");
        var node = new SolutionTreeNodeModel("Project", "/path/to/Project.csproj", SolutionNodeKind.Project, parent, projectId);
        parent.Children.Add(node);

        _viewMock.Setup(v => v.ConfirmDeleteAsync("Project", false)).ReturnsAsync(true);

        // Act
        _viewMock.Raise(v => v.RemoveFromSolutionRequested += null, this, node);
        await Task.Delay(50);

        // Assert
        _viewMock.Verify(v => v.ConfirmDeleteAsync("Project", false), Times.Once);
        _solutionServiceMock.Verify(s => s.RemoveProjectFromSolutionAsync(projectId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task OnDeleteProjectRequested_ConfirmsAndDeletesProject()
    {
        // Arrange
        var projectId = Guid.NewGuid();
        var parent = CreateTestNode("Solution", SolutionNodeKind.Solution, "/path/to/Solution.sln");
        var node = new SolutionTreeNodeModel("Project", "/path/to/Project/Project.csproj", SolutionNodeKind.Project, parent, projectId);
        parent.Children.Add(node);

        _viewMock.Setup(v => v.ConfirmDeleteAsync("Project", true)).ReturnsAsync(true);
        _directoryMock.Setup(d => d.Exists("/path/to/Project")).Returns(true);

        // Act
        _viewMock.Raise(v => v.DeleteProjectRequested += null, this, node);
        await Task.Delay(50);

        // Assert
        _viewMock.Verify(v => v.ConfirmDeleteAsync("Project", true), Times.Once);
        _solutionServiceMock.Verify(s => s.RemoveProjectFromSolutionAsync(projectId, It.IsAny<CancellationToken>()), Times.Once);
        _directoryMock.Verify(d => d.Delete("/path/to/Project", true), Times.Once);
    }

    [Test]
    public async Task OnDeleteProjectsRequested_ConfirmsAndDeletesMultipleProjects()
    {
        // Arrange
        var projectId1 = Guid.NewGuid();
        var projectId2 = Guid.NewGuid();
        var parent = CreateTestNode("Solution", SolutionNodeKind.Solution, "/path/to/Solution.sln");
        var node1 = new SolutionTreeNodeModel("Project1", "/path/to/Project1/Project1.csproj", SolutionNodeKind.Project, parent, projectId1);
        var node2 = new SolutionTreeNodeModel("Project2", "/path/to/Project2/Project2.csproj", SolutionNodeKind.Project, parent, projectId2);
        parent.Children.Add(node1);
        parent.Children.Add(node2);

        _viewMock.Setup(v => v.ConfirmDeleteMultipleAsync(2, true)).ReturnsAsync(true);
        _directoryMock.Setup(d => d.Exists(It.IsAny<string>())).Returns(true);

        // Act
        _viewMock.Raise(v => v.DeleteProjectsRequested += null, this, (IReadOnlyList<SolutionTreeNodeModel>)[node1, node2]);
        await Task.Delay(50);

        // Assert
        _viewMock.Verify(v => v.ConfirmDeleteMultipleAsync(2, true), Times.Once);
        _solutionServiceMock.Verify(s => s.RemoveProjectFromSolutionAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Test]
    public async Task OnAddExistingProjectRequested_OpensFileDialogAndAddsProject()
    {
        // Arrange
        _fileDialogServiceMock.Setup(s => s.OpenProjectFileAsync()).ReturnsAsync("/path/to/NewProject.csproj");

        // Act
        _viewMock.Raise(v => v.AddExistingProjectRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _fileDialogServiceMock.Verify(s => s.OpenProjectFileAsync(), Times.Once);
        _solutionServiceMock.Verify(s => s.AddProjectToSolutionAsync("/path/to/NewProject.csproj", It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Filtering Tests

    [Test]
    public void ApplyFilter_SetsAllNodesVisible_WhenFilterEmpty()
    {
        // Arrange
        var solution = CreateTestSolution("TestSolution", [CreateTestProject("Project", [
            new DocumentInfo("/project/File1.cs", "File1.cs", DocumentKind.CSharp, []),
            new DocumentInfo("/project/File2.cs", "File2.cs", DocumentKind.CSharp, [])
        ])]);
        _messenger.Send(new SolutionLoadedMessage(solution));

        // First set a non-empty filter to hide some nodes, then clear it
        _sut.Model.FilterText = "NonMatchingFilter123";

        // Act
        _sut.Model.FilterText = string.Empty;

        // Assert
        _sut.Model.RootNodes[0].Children[0].Children.Should().AllSatisfy(n => n.IsVisible.Should().BeTrue());
    }

    [Test]
    public void ApplyFilter_HidesNonMatchingNodes()
    {
        // Arrange
        var solution = CreateTestSolution("TestSolution", [CreateTestProject("Project", [
            new DocumentInfo("/project/Apple.cs", "Apple.cs", DocumentKind.CSharp, []),
            new DocumentInfo("/project/Banana.cs", "Banana.cs", DocumentKind.CSharp, [])
        ])]);
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Act
        _sut.Model.FilterText = "Apple";

        // Assert
        var projectNode = _sut.Model.RootNodes[0].Children[0];
        var appleNode = projectNode.Children.First(n => n.Name == "Apple.cs");
        var bananaNode = projectNode.Children.First(n => n.Name == "Banana.cs");
        appleNode.IsVisible.Should().BeTrue();
        bananaNode.IsVisible.Should().BeFalse();
    }

    [Test]
    public void ApplyFilter_ShowsMatchingNodes()
    {
        // Arrange
        var solution = CreateTestSolution("TestSolution", [CreateTestProject("Project", [
            new DocumentInfo("/project/TestFile.cs", "TestFile.cs", DocumentKind.CSharp, [])
        ])]);
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Act
        _sut.Model.FilterText = "Test";

        // Assert
        var projectNode = _sut.Model.RootNodes[0].Children[0];
        projectNode.Children[0].IsVisible.Should().BeTrue();
    }

    [Test]
    public void ApplyFilter_ShowsParentNodes_WhenChildMatches()
    {
        // Arrange
        var solution = CreateTestSolution("TestSolution", [CreateTestProject("Project", [
            new DocumentInfo("/project/Controllers/HomeController.cs", "HomeController.cs", DocumentKind.CSharp, ["Controllers"])
        ])]);
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Act
        _sut.Model.FilterText = "Home";

        // Assert
        var projectNode = _sut.Model.RootNodes[0].Children[0];
        projectNode.IsVisible.Should().BeTrue();
        projectNode.Children[0].IsVisible.Should().BeTrue(); // Controllers folder
    }

    [Test]
    public void ApplyFilter_ExpandsParentNodes_WhenChildMatches()
    {
        // Arrange
        var solution = CreateTestSolution("TestSolution", [CreateTestProject("Project", [
            new DocumentInfo("/project/Controllers/HomeController.cs", "HomeController.cs", DocumentKind.CSharp, ["Controllers"])
        ])]);
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Collapse parent
        var projectNode = _sut.Model.RootNodes[0].Children[0];
        projectNode.Children[0].IsExpanded = false;

        // Act
        _sut.Model.FilterText = "Home";

        // Assert
        projectNode.Children[0].IsExpanded.Should().BeTrue();
    }

    #endregion

    #region Clipboard Operation Tests

    [Test]
    public void PerformCopy_SetsClipboardNodesFromSelection()
    {
        // Arrange
        var node1 = CreateTestNode("File1.cs", SolutionNodeKind.CSharpFile, "/path/to/File1.cs");
        var node2 = CreateTestNode("File2.cs", SolutionNodeKind.CSharpFile, "/path/to/File2.cs");
        _sut.Model.SelectedNodes = [node1, node2];

        // Act
        _sut.PerformCopy();

        // Assert
        _sut.Model.ClipboardNodes.Should().HaveCount(2);
    }

    [Test]
    public void PerformCopy_SetsClipboardOperationToCopy()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");
        _sut.Model.SelectedNodes = [node];

        // Act
        _sut.PerformCopy();

        // Assert
        _sut.Model.ClipboardOperation.Should().Be(ClipboardOperation.Copy);
    }

    [Test]
    public void PerformCopy_DoesNothing_WhenNoSelection()
    {
        // Arrange
        _sut.Model.SelectedNodes = [];

        // Act
        _sut.PerformCopy();

        // Assert
        _sut.Model.ClipboardNodes.Should().BeEmpty();
        _sut.Model.ClipboardOperation.Should().Be(ClipboardOperation.None);
    }

    [Test]
    public void PerformCut_SetsClipboardNodesFromSelection()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");
        _sut.Model.SelectedNodes = [node];

        // Act
        _sut.PerformCut();

        // Assert
        _sut.Model.ClipboardNodes.Should().HaveCount(1);
    }

    [Test]
    public void PerformCut_SetsClipboardOperationToCut()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");
        _sut.Model.SelectedNodes = [node];

        // Act
        _sut.PerformCut();

        // Assert
        _sut.Model.ClipboardOperation.Should().Be(ClipboardOperation.Cut);
    }

    [Test]
    public void PerformCut_MarksNodesAsCut()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");
        _sut.Model.SelectedNodes = [node];

        // Act
        _sut.PerformCut();

        // Assert
        node.IsCut.Should().BeTrue();
    }

    [Test]
    public void ClearClipboard_ClearsNodesAndOperation()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");
        _sut.Model.SelectedNodes = [node];
        _sut.PerformCopy();

        // Act
        _sut.ClearClipboard();

        // Assert
        _sut.Model.ClipboardNodes.Should().BeEmpty();
        _sut.Model.ClipboardOperation.Should().Be(ClipboardOperation.None);
    }

    [Test]
    public void ClearClipboard_ClearsCutStateOnNodes()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");
        _sut.Model.SelectedNodes = [node];
        _sut.PerformCut();

        // Act
        _sut.ClearClipboard();

        // Assert
        node.IsCut.Should().BeFalse();
    }

    [Test]
    public void GetValidPasteSources_ExcludesNonExistentFiles()
    {
        // Arrange
        var targetNode = CreateTestNode("Target", SolutionNodeKind.Folder, "/path/to/Target");
        var existingNode = CreateTestNode("Exists.cs", SolutionNodeKind.CSharpFile, "/path/to/Exists.cs");
        var missingNode = CreateTestNode("Missing.cs", SolutionNodeKind.CSharpFile, "/path/to/Missing.cs");

        _fileMock.Setup(f => f.Exists("/path/to/Exists.cs")).Returns(true);
        _fileMock.Setup(f => f.Exists("/path/to/Missing.cs")).Returns(false);

        // Act
        var result = _sut.GetValidPasteSources(targetNode, [existingNode, missingNode]);

        // Assert
        result.Should().HaveCount(1);
        result[0].Should().Be(existingNode);
    }

    [Test]
    public void GetValidPasteSources_ExcludesDirectoryPastedIntoSelf()
    {
        // Arrange
        var targetNode = CreateTestNode("Target", SolutionNodeKind.Folder, "/path/to/Source/SubDir");
        var sourceNode = CreateTestNode("Source", SolutionNodeKind.Folder, "/path/to/Source");

        _directoryMock.Setup(d => d.Exists("/path/to/Source")).Returns(true);

        // Act
        var result = _sut.GetValidPasteSources(targetNode, [sourceNode]);

        // Assert
        result.Should().BeEmpty();
    }

    [Test]
    public void GetPasteConflicts_ReturnsNodesWithConflictingNames()
    {
        // Arrange
        var targetNode = CreateTestNode("Target", SolutionNodeKind.Folder, "/path/to/Target");
        var sourceNode = CreateTestNode("Conflict.cs", SolutionNodeKind.CSharpFile, "/path/from/Conflict.cs");

        _fileMock.Setup(f => f.Exists("/path/from/Conflict.cs")).Returns(true);
        _fileMock.Setup(f => f.Exists("/path/to/Target/Conflict.cs")).Returns(true);

        // Act
        var result = _sut.GetPasteConflicts(targetNode, [sourceNode]);

        // Assert
        result.Should().HaveCount(1);
        result[0].Name.Should().Be("Conflict.cs");
    }

    [Test]
    public void PasteItems_CopiesFileToDestination()
    {
        // Arrange
        var targetNode = CreateTestNode("Target", SolutionNodeKind.Folder, "/path/to/Target");
        var sourceNode = CreateTestNode("Source.cs", SolutionNodeKind.CSharpFile, "/path/from/Source.cs");

        // Act
        _sut.PasteItems(targetNode, [sourceNode], ClipboardOperation.Copy);

        // Assert
        _fileMock.Verify(f => f.Copy("/path/from/Source.cs", "/path/to/Target/Source.cs", false), Times.Once);
    }

    #endregion

    #region File Operation Tests

    [Test]
    public void CreateNewFile_CreatesFileInFileSystem()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("placeholder.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/placeholder.cs", parent);
        parent.Children.Add(node);

        // Act
        var result = _sut.CreateNewFile(node, "NewFile.cs");

        // Assert
        result.Should().BeTrue();
        _fileMock.Verify(f => f.WriteAllText("/path/to/Parent/NewFile.cs", string.Empty), Times.Once);
    }

    [Test]
    public void CreateNewFile_ReturnsFalse_WhenFileExists()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("placeholder.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/placeholder.cs", parent);
        parent.Children.Add(node);

        _fileMock.Setup(f => f.Exists("/path/to/Parent/Existing.cs")).Returns(true);

        // Act
        var result = _sut.CreateNewFile(node, "Existing.cs");

        // Assert
        result.Should().BeFalse();
        _fileMock.Verify(f => f.WriteAllText(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Test]
    public void CreateNewFile_RepositionsNodeAlphabetically()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var existingNode = CreateTestNode("BBB.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/BBB.cs", parent);
        var newNode = CreateTestNode("placeholder.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/placeholder.cs", parent);
        parent.Children.Add(existingNode);
        parent.Children.Add(newNode);

        // Act
        _sut.CreateNewFile(newNode, "AAA.cs");

        // Assert
        parent.Children[0].Name.Should().Be("AAA.cs");
        parent.Children[1].Name.Should().Be("BBB.cs");
    }

    [Test]
    public void CreateNewDirectory_CreatesDirectoryInFileSystem()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("placeholder", SolutionNodeKind.Folder, "/path/to/Parent/placeholder", parent);
        parent.Children.Add(node);

        // Act
        var result = _sut.CreateNewDirectory(node, "NewFolder");

        // Assert
        result.Should().BeTrue();
        _directoryMock.Verify(d => d.CreateDirectory("/path/to/Parent/NewFolder"), Times.Once);
    }

    [Test]
    public void CreateNewDirectory_ReturnsFalse_WhenDirectoryExists()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("placeholder", SolutionNodeKind.Folder, "/path/to/Parent/placeholder", parent);
        parent.Children.Add(node);

        _directoryMock.Setup(d => d.Exists("/path/to/Parent/ExistingFolder")).Returns(true);

        // Act
        var result = _sut.CreateNewDirectory(node, "ExistingFolder");

        // Assert
        result.Should().BeFalse();
        _directoryMock.Verify(d => d.CreateDirectory(It.IsAny<string>()), Times.Never);
    }

    [Test]
    public void RenameFile_MovesFileToNewPath()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("OldName.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/OldName.cs", parent);
        parent.Children.Add(node);

        // Act
        var result = _sut.RenameFile(node, "NewName.cs");

        // Assert
        result.Should().BeTrue();
        _fileMock.Verify(f => f.Move("/path/to/Parent/OldName.cs", "/path/to/Parent/NewName.cs"), Times.Once);
    }

    [Test]
    public void RenameFile_ReturnsTrue_WhenSameName()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("SameName.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/SameName.cs", parent);
        parent.Children.Add(node);

        // Act
        var result = _sut.RenameFile(node, "SameName.cs");

        // Assert
        result.Should().BeTrue();
        _fileMock.Verify(f => f.Move(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Test]
    public void RenameFile_ReturnsFalse_WhenDestinationExists()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("OldName.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/OldName.cs", parent);
        parent.Children.Add(node);

        _fileMock.Setup(f => f.Exists("/path/to/Parent/Existing.cs")).Returns(true);

        // Act
        var result = _sut.RenameFile(node, "Existing.cs");

        // Assert
        result.Should().BeFalse();
        _fileMock.Verify(f => f.Move(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Test]
    public void DeleteItem_DeletesFile()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/File.cs", parent);
        parent.Children.Add(node);

        _fileMock.Setup(f => f.Exists("/path/to/Parent/File.cs")).Returns(true);

        // Act
        _sut.DeleteItem(node);

        // Assert
        _fileMock.Verify(f => f.Delete("/path/to/Parent/File.cs"), Times.Once);
        parent.Children.Should().BeEmpty();
    }

    [Test]
    public void DeleteItem_DeletesDirectory()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("Folder", SolutionNodeKind.Folder, "/path/to/Parent/Folder", parent);
        parent.Children.Add(node);

        _directoryMock.Setup(d => d.Exists("/path/to/Parent/Folder")).Returns(true);

        // Act
        _sut.DeleteItem(node);

        // Assert
        _directoryMock.Verify(d => d.Delete("/path/to/Parent/Folder", true), Times.Once);
        parent.Children.Should().BeEmpty();
    }

    #endregion

    #region Project Operation Tests

    [Test]
    public async Task RemoveProjectFromSolutionAsync_CallsSolutionService()
    {
        // Arrange
        var projectId = Guid.NewGuid();
        var parent = CreateTestNode("Solution", SolutionNodeKind.Solution, "/path/to/Solution.sln");
        var node = new SolutionTreeNodeModel("Project", "/path/to/Project.csproj", SolutionNodeKind.Project, parent, projectId);
        parent.Children.Add(node);

        // Act
        await _sut.RemoveProjectFromSolutionAsync(node);

        // Assert
        _solutionServiceMock.Verify(s => s.RemoveProjectFromSolutionAsync(projectId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task RemoveProjectFromSolutionAsync_RemovesNodeFromTree()
    {
        // Arrange
        var projectId = Guid.NewGuid();
        var parent = CreateTestNode("Solution", SolutionNodeKind.Solution, "/path/to/Solution.sln");
        var node = new SolutionTreeNodeModel("Project", "/path/to/Project.csproj", SolutionNodeKind.Project, parent, projectId);
        parent.Children.Add(node);

        // Act
        await _sut.RemoveProjectFromSolutionAsync(node);

        // Assert
        parent.Children.Should().BeEmpty();
    }

    [Test]
    public async Task DeleteProjectAsync_RemovesProjectAndDeletesDirectory()
    {
        // Arrange
        var projectId = Guid.NewGuid();
        var parent = CreateTestNode("Solution", SolutionNodeKind.Solution, "/path/to/Solution.sln");
        var node = new SolutionTreeNodeModel("Project", "/path/to/Project/Project.csproj", SolutionNodeKind.Project, parent, projectId);
        parent.Children.Add(node);

        _directoryMock.Setup(d => d.Exists("/path/to/Project")).Returns(true);

        // Act
        await _sut.DeleteProjectAsync(node);

        // Assert
        _solutionServiceMock.Verify(s => s.RemoveProjectFromSolutionAsync(projectId, It.IsAny<CancellationToken>()), Times.Once);
        _directoryMock.Verify(d => d.Delete("/path/to/Project", true), Times.Once);
        parent.Children.Should().BeEmpty();
    }

    [Test]
    public async Task AddProjectToSolutionAsync_OpensFileDialog()
    {
        // Act
        await _sut.AddProjectToSolutionAsync();

        // Assert
        _fileDialogServiceMock.Verify(s => s.OpenProjectFileAsync(), Times.Once);
    }

    [Test]
    public async Task AddProjectToSolutionAsync_CallsSolutionService()
    {
        // Arrange
        _fileDialogServiceMock.Setup(s => s.OpenProjectFileAsync()).ReturnsAsync("/path/to/NewProject.csproj");

        // Act
        await _sut.AddProjectToSolutionAsync();

        // Assert
        _solutionServiceMock.Verify(s => s.AddProjectToSolutionAsync("/path/to/NewProject.csproj", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task RenameProjectAsync_CallsSolutionService()
    {
        // Arrange
        var projectId = Guid.NewGuid();
        var node = new SolutionTreeNodeModel("OldProject", "/path/to/OldProject.csproj", SolutionNodeKind.Project, null, projectId);

        // Act
        var result = await _sut.RenameProjectAsync(node, "NewProject");

        // Assert
        result.Should().BeTrue();
        _solutionServiceMock.Verify(s => s.RenameProjectAsync(projectId, "NewProject", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task RenameProjectAsync_ReturnsTrue_WhenSameName()
    {
        // Arrange
        var projectId = Guid.NewGuid();
        var node = new SolutionTreeNodeModel("SameProject", "/path/to/SameProject.csproj", SolutionNodeKind.Project, null, projectId);

        // Act
        var result = await _sut.RenameProjectAsync(node, "SameProject");

        // Assert
        result.Should().BeTrue();
        _solutionServiceMock.Verify(s => s.RenameProjectAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task StartDeleteProjectAsync_ConfirmsBeforeDeleting()
    {
        // Arrange
        var projectId = Guid.NewGuid();
        var parent = CreateTestNode("Solution", SolutionNodeKind.Solution, "/path/to/Solution.sln");
        var node = new SolutionTreeNodeModel("Project", "/path/to/Project/Project.csproj", SolutionNodeKind.Project, parent, projectId);
        parent.Children.Add(node);

        _viewMock.Setup(v => v.ConfirmDeleteAsync("Project", true)).ReturnsAsync(true);
        _directoryMock.Setup(d => d.Exists("/path/to/Project")).Returns(true);

        // Act
        await _sut.StartDeleteProjectAsync(node);

        // Assert
        _viewMock.Verify(v => v.ConfirmDeleteAsync("Project", true), Times.Once);
        _solutionServiceMock.Verify(s => s.RemoveProjectFromSolutionAsync(projectId, It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Node Manipulation Tests

    [Test]
    public void CreatePlaceholderNode_AddsNewNodeToParent()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");

        // Act
        var result = _sut.CreatePlaceholderNode(parent, "NewFile.cs", SolutionNodeKind.CSharpFile);

        // Assert
        parent.Children.Should().HaveCount(1);
        parent.Children[0].Should().Be(result);
    }

    [Test]
    public void CreatePlaceholderNode_SetsIsNewTrue()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");

        // Act
        var result = _sut.CreatePlaceholderNode(parent, "NewFile.cs", SolutionNodeKind.CSharpFile);

        // Assert
        result.IsNew.Should().BeTrue();
    }

    [Test]
    public void RemoveNode_RemovesNodeFromParent()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var child = CreateTestNode("Child.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/Child.cs", parent);
        parent.Children.Add(child);

        // Act
        _sut.RemoveNode(child);

        // Assert
        parent.Children.Should().BeEmpty();
    }

    [Test]
    public void AddChildNode_AddsNodeAndExpandsParent()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        parent.IsExpanded = false;

        // Act
        _sut.AddChildNode(parent, "NewFile.cs", "/path/to/Parent/NewFile.cs", SolutionNodeKind.CSharpFile);

        // Assert
        parent.Children.Should().HaveCount(1);
        parent.Children[0].Name.Should().Be("NewFile.cs");
        parent.IsExpanded.Should().BeTrue();
    }

    [Test]
    public void RepositionNodeAlphabetically_MovesNodeToCorrectPosition()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var nodeA = CreateTestNode("AAA.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/AAA.cs", parent);
        var nodeC = CreateTestNode("CCC.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/CCC.cs", parent);
        var nodeB = CreateTestNode("BBB.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/BBB.cs", parent);
        parent.Children.Add(nodeA);
        parent.Children.Add(nodeC);
        parent.Children.Add(nodeB);

        // Act
        _sut.RepositionNodeAlphabetically(nodeB);

        // Assert
        parent.Children[0].Name.Should().Be("AAA.cs");
        parent.Children[1].Name.Should().Be("BBB.cs");
        parent.Children[2].Name.Should().Be("CCC.cs");
    }

    [Test]
    public void RenameNode_UpdatesNameFilePathAndKind()
    {
        // Arrange
        var node = CreateTestNode("OldName.cs", SolutionNodeKind.CSharpFile, "/path/to/OldName.cs");

        // Act
        _sut.RenameNode(node, "NewName.json", "/path/to/NewName.json");

        // Assert
        node.Name.Should().Be("NewName.json");
        node.FilePath.Should().Be("/path/to/NewName.json");
        node.Kind.Should().Be(SolutionNodeKind.JsonFile);
    }

    #endregion

    #region Public Method Tests

    [Test]
    public void RevealInFileManager_CallsProcessRunner_ForFile()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");

        // Act
        _sut.RevealInFileManager(node);

        // Assert
        _processRunnerMock.Verify(p => p.RevealInFileManager("/path/to/File.cs"), Times.Once);
    }

    [Test]
    public void RevealInFileManager_CallsProcessRunner_ForDirectory()
    {
        // Arrange
        var node = CreateTestNode("Folder", SolutionNodeKind.Folder, "/path/to/Folder");

        // Act
        _sut.RevealInFileManager(node);

        // Assert
        _processRunnerMock.Verify(p => p.RevealInFileManager("/path/to/Folder"), Times.Once);
    }

    [Test]
    public void RevealInFileManager_UsesParentDirectory_ForProject()
    {
        // Arrange
        var node = new SolutionTreeNodeModel("Project", "/path/to/Project/Project.csproj", SolutionNodeKind.Project, null);

        // Act
        _sut.RevealInFileManager(node);

        // Assert
        _processRunnerMock.Verify(p => p.RevealInFileManager("/path/to/Project"), Times.Once);
    }

    [Test]
    public void EditProjectFile_SendsDocumentOpenedMessage()
    {
        // Arrange
        DocumentOpenedMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<DocumentOpenedMessage>(recipient, msg => capturedMessage = msg);

        var node = new SolutionTreeNodeModel("Project", "/path/to/Project.csproj", SolutionNodeKind.Project, null);

        // Act
        _sut.EditProjectFile(node);

        // Assert
        capturedMessage.Should().NotBeNull();
        capturedMessage!.FilePath.Should().Be("/path/to/Project.csproj");
    }

    [Test]
    public void EditSolutionFile_SendsDocumentOpenedMessage()
    {
        // Arrange
        DocumentOpenedMessage? capturedMessage = null;
        var recipient = new object();
        _messenger.Register<DocumentOpenedMessage>(recipient, msg => capturedMessage = msg);

        var node = new SolutionTreeNodeModel("Solution", "/path/to/Solution.sln", SolutionNodeKind.Solution, null);

        // Act
        _sut.EditSolutionFile(node);

        // Assert
        capturedMessage.Should().NotBeNull();
        capturedMessage!.FilePath.Should().Be("/path/to/Solution.sln");
    }

    [Test]
    public void StartAddFile_CreatesPlaceholderAndStartsEdit()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");

        // Act
        _sut.StartAddFile(parent);

        // Assert
        parent.Children.Should().HaveCount(1);
        _viewMock.Verify(v => v.StartInlineEdit(It.IsAny<SolutionTreeNodeModel>(), InlineEditMode.NewFile), Times.Once);
    }

    [Test]
    public void StartCreateDirectory_CreatesPlaceholderAndStartsEdit()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");

        // Act
        _sut.StartCreateDirectory(parent);

        // Assert
        parent.Children.Should().HaveCount(1);
        _viewMock.Verify(v => v.StartInlineEdit(It.IsAny<SolutionTreeNodeModel>(), InlineEditMode.NewDirectory), Times.Once);
    }

    [Test]
    public void ItemExists_ReturnsTrueForExistingFile()
    {
        // Arrange
        _fileMock.Setup(f => f.Exists("/path/to/File.cs")).Returns(true);

        // Act
        var result = _sut.ItemExists("/path/to/File.cs");

        // Assert
        result.Should().BeTrue();
    }

    [Test]
    public void ItemExists_ReturnsTrueForExistingDirectory()
    {
        // Arrange
        _fileMock.Setup(f => f.Exists("/path/to/Folder")).Returns(false);
        _directoryMock.Setup(d => d.Exists("/path/to/Folder")).Returns(true);

        // Act
        var result = _sut.ItemExists("/path/to/Folder");

        // Assert
        result.Should().BeTrue();
    }

    [Test]
    public void ItemExists_ReturnsFalseForNonExistent()
    {
        // Arrange
        _fileMock.Setup(f => f.Exists("/path/to/Missing")).Returns(false);
        _directoryMock.Setup(d => d.Exists("/path/to/Missing")).Returns(false);

        // Act
        var result = _sut.ItemExists("/path/to/Missing");

        // Assert
        result.Should().BeFalse();
    }

    #endregion

    #region Helper Methods

    private static SolutionInfo CreateTestSolution(string name, IReadOnlyList<ProjectInfo>? projects = null)
    {
        return new SolutionInfo(
            FilePath: $"/path/to/{name}.sln",
            Name: name,
            Projects: projects ?? [],
            Folders: [],
            BuildTypes: [],
            Platforms: []);
    }

    private static ProjectInfo CreateTestProject(string name, IReadOnlyList<DocumentInfo>? documents = null)
    {
        return new ProjectInfo(
            Id: Guid.NewGuid(),
            Name: name,
            FilePath: $"/path/to/{name}/{name}.csproj",
            Kind: ProjectKind.ClassLibrary,
            Documents: documents ?? [],
            ProjectReferences: [],
            PackageReferences: []);
    }

    private static SolutionTreeNodeModel CreateTestNode(
        string name,
        SolutionNodeKind kind,
        string? filePath = null,
        SolutionTreeNodeModel? parent = null)
    {
        return new SolutionTreeNodeModel(
            name,
            filePath ?? $"/path/to/{name}",
            kind,
            parent);
    }

    #endregion
}
