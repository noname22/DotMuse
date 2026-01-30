using System.IO.Abstractions;
using AwesomeAssertions;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Messaging;
using DotPilot.Models;
using DotPilot.Tests.Common;
using DotPilot.Abstractions.Views;
using DotPilot.Presenters;
using Moq;

namespace DotPilot.Presenters.Tests.Presenters;

public class SolutionExplorerPresenterTests
{
    private readonly Mock<ISolutionExplorerView> _viewMock;
    private readonly Mock<ISolutionService> _solutionServiceMock;
    private readonly Mock<IFileDialogService> _fileDialogServiceMock;
    private readonly Mock<IFileSystem> _fileSystemMock;
    private readonly Mock<IFile> _fileMock;
    private readonly Mock<IDirectory> _directoryMock;
    private readonly Mock<IProcessRunner> _processRunnerMock;
    private readonly TestMessenger _messenger;
    private readonly SolutionExplorerModel _model;
    private readonly SolutionExplorerPresenter _sut;

    public SolutionExplorerPresenterTests()
    {
        _viewMock = new Mock<ISolutionExplorerView>();
        _solutionServiceMock = new Mock<ISolutionService>();
        _fileDialogServiceMock = new Mock<IFileDialogService>();

        _fileMock = new Mock<IFile>();
        _directoryMock = new Mock<IDirectory>();
        _fileSystemMock = new Mock<IFileSystem>();
        _fileSystemMock.Setup(fs => fs.File).Returns(_fileMock.Object);
        _fileSystemMock.Setup(fs => fs.Directory).Returns(_directoryMock.Object);

        _processRunnerMock = new Mock<IProcessRunner>();
        _messenger = new TestMessenger();
        _model = new SolutionExplorerModel();

        _sut = new SolutionExplorerPresenter(
            _viewMock.Object,
            _solutionServiceMock.Object,
            _fileDialogServiceMock.Object,
            _fileSystemMock.Object,
            _messenger,
            _processRunnerMock.Object,
            _model);
    }

    #region Constructor Tests

    [Test]
    public void Constructor_SetsViewDataContextToModel()
    {
        // Assert
        _viewMock.VerifySet(v => v.DataContext = _model, Times.Once);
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

        // Act
        _ = new SolutionExplorerPresenter(
            viewMock.Object,
            _solutionServiceMock.Object,
            _fileDialogServiceMock.Object,
            _fileSystemMock.Object,
            new TestMessenger(),
            _processRunnerMock.Object,
            new SolutionExplorerModel());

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
        var model = new SolutionExplorerModel();

        // Act
        _ = new SolutionExplorerPresenter(
            viewMock.Object,
            solutionServiceMock.Object,
            _fileDialogServiceMock.Object,
            _fileSystemMock.Object,
            new TestMessenger(),
            _processRunnerMock.Object,
            model);

        // Assert
        model.RootNodes.Should().HaveCount(1);
        model.RootNodes[0].Name.Should().Be("ExistingSolution");
    }

    #endregion

    #region Message Handler Tests

    [Test]
    public void OnSolutionLoading_SetsIsLoadingTrue()
    {
        // Arrange
        _model.IsLoading = false;

        // Act
        _messenger.Send(new SolutionLoadingMessage());

        // Assert
        _model.IsLoading.Should().BeTrue();
    }

    [Test]
    public void OnSolutionLoaded_SetsIsLoadingFalseAndBuildsTree()
    {
        // Arrange
        _model.IsLoading = true;
        var solution = CreateTestSolution("TestSolution");

        // Act
        _messenger.Send(new SolutionLoadedMessage(solution));

        // Assert
        _model.IsLoading.Should().BeFalse();
        _model.RootNodes.Should().HaveCount(1);
        _model.RootNodes[0].Name.Should().Be("TestSolution");
    }

    [Test]
    public void OnSolutionClosed_ClearsRootNodesAndFilterText()
    {
        // Arrange
        var solution = CreateTestSolution("TestSolution");
        _messenger.Send(new SolutionLoadedMessage(solution));
        _model.FilterText = "filter";

        // Act
        _messenger.Send(new SolutionClosedMessage());

        // Assert
        _model.RootNodes.Should().BeEmpty();
        _model.FilterText.Should().BeEmpty();
    }

    [Test]
    public void OnSolutionClosed_SetsIsLoadingFalse()
    {
        // Arrange
        _model.IsLoading = true;

        // Act
        _messenger.Send(new SolutionClosedMessage());

        // Assert
        _model.IsLoading.Should().BeFalse();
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
        _model.RootNodes.Should().HaveCount(1);
        var root = _model.RootNodes[0];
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
        var root = _model.RootNodes[0];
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
        var root = _model.RootNodes[0];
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
        var root = _model.RootNodes[0];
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
        var root = _model.RootNodes[0];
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
        var projectNode = _model.RootNodes[0].Children[0];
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
        var projectNode = _model.RootNodes[0].Children[0];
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
        _model.RootNodes[0].IsExpanded.Should().BeTrue();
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
        var projectNode = _model.RootNodes[0].Children[0];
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
        _model.SelectedNodes.Should().HaveCount(2);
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
        _model.SelectedNode.Should().Be(node1);
    }

    [Test]
    public void OnSelectionChanged_SetsSelectedNodeToNull_WhenEmpty()
    {
        // Arrange
        var nodes = new List<SolutionTreeNodeModel>();

        // Act
        _viewMock.Raise(v => v.SelectionChanged += null, this, (IReadOnlyList<SolutionTreeNodeModel>)nodes);

        // Assert
        _model.SelectedNode.Should().BeNull();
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
    public async Task OnInlineEditCompleted_CreatesNewFile_ForNewFileMode()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("placeholder.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/placeholder.cs", parent);
        node.IsNew = true;
        parent.Children.Add(node);

        var args = new InlineEditCompletedEventArgs(node, "NewFile.cs", InlineEditMode.NewFile);

        // Act
        _viewMock.Raise(v => v.InlineEditCompleted += null, this, args);
        await Task.Delay(50);

        // Assert
        _fileMock.Verify(f => f.WriteAllTextAsync("/path/to/Parent/NewFile.cs", string.Empty, It.IsAny<CancellationToken>()), Times.Once);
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
        _model.FilterText = "NonMatchingFilter123";

        // Act
        _model.FilterText = string.Empty;

        // Assert
        _model.RootNodes[0].Children[0].Children.Should().AllSatisfy(n => n.IsVisible.Should().BeTrue());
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
        _model.FilterText = "Apple";

        // Assert
        var projectNode = _model.RootNodes[0].Children[0];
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
        _model.FilterText = "Test";

        // Assert
        var projectNode = _model.RootNodes[0].Children[0];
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
        _model.FilterText = "Home";

        // Assert
        var projectNode = _model.RootNodes[0].Children[0];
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
        var projectNode = _model.RootNodes[0].Children[0];
        projectNode.Children[0].IsExpanded = false;

        // Act
        _model.FilterText = "Home";

        // Assert
        projectNode.Children[0].IsExpanded.Should().BeTrue();
    }

    #endregion

    #region Clipboard Operation Tests

    [Test]
    public void OnCopyRequested_SetsClipboardNodesFromSelection()
    {
        // Arrange
        var node1 = CreateTestNode("File1.cs", SolutionNodeKind.CSharpFile, "/path/to/File1.cs");
        var node2 = CreateTestNode("File2.cs", SolutionNodeKind.CSharpFile, "/path/to/File2.cs");
        _viewMock.Raise(v => v.SelectionChanged += null, this, (IReadOnlyList<SolutionTreeNodeModel>)[node1, node2]);

        // Act
        _viewMock.Raise(v => v.CopyRequested += null, this, EventArgs.Empty);

        // Assert
        _model.ClipboardNodes.Should().HaveCount(2);
    }

    [Test]
    public void OnCopyRequested_SetsClipboardOperationToCopy()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");
        _viewMock.Raise(v => v.SelectionChanged += null, this, (IReadOnlyList<SolutionTreeNodeModel>)[node]);

        // Act
        _viewMock.Raise(v => v.CopyRequested += null, this, EventArgs.Empty);

        // Assert
        _model.ClipboardOperation.Should().Be(ClipboardOperation.Copy);
    }

    [Test]
    public void OnCopyRequested_DoesNothing_WhenNoSelection()
    {
        // Arrange
        _viewMock.Raise(v => v.SelectionChanged += null, this, (IReadOnlyList<SolutionTreeNodeModel>)[]);

        // Act
        _viewMock.Raise(v => v.CopyRequested += null, this, EventArgs.Empty);

        // Assert
        _model.ClipboardNodes.Should().BeEmpty();
        _model.ClipboardOperation.Should().Be(ClipboardOperation.None);
    }

    [Test]
    public void OnCutRequested_SetsClipboardNodesFromSelection()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");
        _viewMock.Raise(v => v.SelectionChanged += null, this, (IReadOnlyList<SolutionTreeNodeModel>)[node]);

        // Act
        _viewMock.Raise(v => v.CutRequested += null, this, EventArgs.Empty);

        // Assert
        _model.ClipboardNodes.Should().HaveCount(1);
    }

    [Test]
    public void OnCutRequested_SetsClipboardOperationToCut()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");
        _viewMock.Raise(v => v.SelectionChanged += null, this, (IReadOnlyList<SolutionTreeNodeModel>)[node]);

        // Act
        _viewMock.Raise(v => v.CutRequested += null, this, EventArgs.Empty);

        // Assert
        _model.ClipboardOperation.Should().Be(ClipboardOperation.Cut);
    }

    [Test]
    public void OnCutRequested_MarksNodesAsCut()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");
        _viewMock.Raise(v => v.SelectionChanged += null, this, (IReadOnlyList<SolutionTreeNodeModel>)[node]);

        // Act
        _viewMock.Raise(v => v.CutRequested += null, this, EventArgs.Empty);

        // Assert
        node.IsCut.Should().BeTrue();
    }

    [Test]
    public void OnPasteRequested_CopiesFileToDestination()
    {
        // Arrange
        var targetNode = CreateTestNode("Target", SolutionNodeKind.Folder, "/path/to/Target");
        var sourceNode = CreateTestNode("Source.cs", SolutionNodeKind.CSharpFile, "/path/from/Source.cs");

        _fileMock.Setup(f => f.Exists("/path/from/Source.cs")).Returns(true);

        _model.ClipboardNodes = [sourceNode];
        _model.ClipboardOperation = ClipboardOperation.Copy;

        // Act
        _viewMock.Raise(v => v.PasteRequested += null, this, targetNode);

        // Assert
        _fileMock.Verify(f => f.Copy("/path/from/Source.cs", "/path/to/Target/Source.cs", false), Times.Once);
    }

    [Test]
    public void OnPasteRequested_ClearsClipboardAfterCut()
    {
        // Arrange
        var targetNode = CreateTestNode("Target", SolutionNodeKind.Folder, "/path/to/Target");
        var sourceParent = CreateTestNode("SourceParent", SolutionNodeKind.Folder, "/path/from");
        var sourceNode = CreateTestNode("Source.cs", SolutionNodeKind.CSharpFile, "/path/from/Source.cs", sourceParent);
        sourceParent.Children.Add(sourceNode);
        sourceNode.IsCut = true;

        _fileMock.Setup(f => f.Exists("/path/from/Source.cs")).Returns(true);

        _model.ClipboardNodes = [sourceNode];
        _model.ClipboardOperation = ClipboardOperation.Cut;

        // Act
        _viewMock.Raise(v => v.PasteRequested += null, this, targetNode);

        // Assert
        _model.ClipboardNodes.Should().BeEmpty();
        _model.ClipboardOperation.Should().Be(ClipboardOperation.None);
        sourceNode.IsCut.Should().BeFalse();
    }

    [Test]
    public async Task OnDeleteRequested_DeletesFile()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/File.cs", parent);
        parent.Children.Add(node);

        _viewMock.Raise(v => v.SelectionChanged += null, this, (IReadOnlyList<SolutionTreeNodeModel>)[node]);

        _fileMock.Setup(f => f.Exists("/path/to/Parent/File.cs")).Returns(true);
        _viewMock.Setup(v => v.ConfirmDeleteAsync("File.cs", false)).ReturnsAsync(true);

        // Act
        _viewMock.Raise(v => v.DeleteRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _fileMock.Verify(f => f.Delete("/path/to/Parent/File.cs"), Times.Once);
        parent.Children.Should().BeEmpty();
    }

    [Test]
    public async Task OnDeleteRequested_DeletesDirectory()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("Folder", SolutionNodeKind.Folder, "/path/to/Parent/Folder", parent);
        parent.Children.Add(node);

        _viewMock.Raise(v => v.SelectionChanged += null, this, (IReadOnlyList<SolutionTreeNodeModel>)[node]);

        _directoryMock.Setup(d => d.Exists("/path/to/Parent/Folder")).Returns(true);
        _viewMock.Setup(v => v.ConfirmDeleteAsync("Folder", false)).ReturnsAsync(true);

        // Act
        _viewMock.Raise(v => v.DeleteRequested += null, this, EventArgs.Empty);
        await Task.Delay(50);

        // Assert
        _directoryMock.Verify(d => d.Delete("/path/to/Parent/Folder", true), Times.Once);
        parent.Children.Should().BeEmpty();
    }

    #endregion

    #region Public Method Tests

    [Test]
    public void OnRevealInFileManagerRequested_CallsProcessRunner_ForFile()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile, "/path/to/File.cs");

        // Act
        _viewMock.Raise(v => v.RevealInFileManagerRequested += null, this, node);

        // Assert
        _processRunnerMock.Verify(p => p.RevealInFileManager("/path/to/File.cs"), Times.Once);
    }

    [Test]
    public void OnRevealInFileManagerRequested_CallsProcessRunner_ForDirectory()
    {
        // Arrange
        var node = CreateTestNode("Folder", SolutionNodeKind.Folder, "/path/to/Folder");

        // Act
        _viewMock.Raise(v => v.RevealInFileManagerRequested += null, this, node);

        // Assert
        _processRunnerMock.Verify(p => p.RevealInFileManager("/path/to/Folder"), Times.Once);
    }

    [Test]
    public void OnRevealInFileManagerRequested_UsesParentDirectory_ForProject()
    {
        // Arrange
        var node = new SolutionTreeNodeModel("Project", "/path/to/Project/Project.csproj", SolutionNodeKind.Project, null);

        // Act
        _viewMock.Raise(v => v.RevealInFileManagerRequested += null, this, node);

        // Assert
        _processRunnerMock.Verify(p => p.RevealInFileManager("/path/to/Project"), Times.Once);
    }

    #endregion

    #region EditingNameChanged Tests

    [Test]
    public void OnEditingNameChanged_SetsValidationError_WhenNameIsEmpty()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile);
        var args = new EditingNameChangedEventArgs(node, "");

        // Act
        _viewMock.Raise(v => v.EditingNameChanged += null, this, args);

        // Assert
        node.HasValidationError.Should().BeTrue();
        node.ValidationMessage.Should().Be("Name cannot be empty");
    }

    [Test]
    public void OnEditingNameChanged_SetsValidationError_WhenNameIsWhitespace()
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile);
        var args = new EditingNameChangedEventArgs(node, "   ");

        // Act
        _viewMock.Raise(v => v.EditingNameChanged += null, this, args);

        // Assert
        node.HasValidationError.Should().BeTrue();
        node.ValidationMessage.Should().Be("Name cannot be empty");
    }

    [Test]
    [Arguments("/")]
    [Arguments("\0")]
    public void OnEditingNameChanged_SetsValidationError_WhenNameContainsInvalidChars(string invalidChar)
    {
        // Arrange
        var node = CreateTestNode("File.cs", SolutionNodeKind.CSharpFile);
        var args = new EditingNameChangedEventArgs(node, $"invalid{invalidChar}name");

        // Act
        _viewMock.Raise(v => v.EditingNameChanged += null, this, args);

        // Assert
        node.HasValidationError.Should().BeTrue();
        node.ValidationMessage.Should().Be("Name contains invalid characters");
    }

    [Test]
    public void OnEditingNameChanged_SetsValidationError_WhenFileExists()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("OldName.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/OldName.cs", parent);
        node.IsNew = true;
        parent.Children.Add(node);

        _fileMock.Setup(f => f.Exists("/path/to/Parent/NewName.cs")).Returns(true);

        var args = new EditingNameChangedEventArgs(node, "NewName.cs");

        // Act
        _viewMock.Raise(v => v.EditingNameChanged += null, this, args);

        // Assert
        node.HasValidationError.Should().BeTrue();
        node.ValidationMessage.Should().Be("A file with this name already exists");
    }

    [Test]
    public void OnEditingNameChanged_SetsValidationError_WhenDirectoryExists()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("OldFolder", SolutionNodeKind.Folder, "/path/to/Parent/OldFolder", parent);
        node.IsNew = true;
        parent.Children.Add(node);

        _directoryMock.Setup(d => d.Exists("/path/to/Parent/NewFolder")).Returns(true);

        var args = new EditingNameChangedEventArgs(node, "NewFolder");

        // Act
        _viewMock.Raise(v => v.EditingNameChanged += null, this, args);

        // Assert
        node.HasValidationError.Should().BeTrue();
        node.ValidationMessage.Should().Be("A folder with this name already exists");
    }

    [Test]
    public void OnEditingNameChanged_SetsValidationError_WhenProjectDirectoryExists()
    {
        // Arrange
        var projectId = Guid.NewGuid();
        var node = new SolutionTreeNodeModel("OldProject", "/path/to/OldProject/OldProject.csproj", SolutionNodeKind.Project, null, projectId);
        node.IsNew = true;

        _directoryMock.Setup(d => d.Exists("/path/to/NewProject")).Returns(true);

        var args = new EditingNameChangedEventArgs(node, "NewProject");

        // Act
        _viewMock.Raise(v => v.EditingNameChanged += null, this, args);

        // Assert
        node.HasValidationError.Should().BeTrue();
        node.ValidationMessage.Should().Be("A project with this name already exists");
    }

    [Test]
    public void OnEditingNameChanged_ClearsValidationError_WhenNameIsValid()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("OldName.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/OldName.cs", parent);
        node.IsNew = true;
        node.HasValidationError = true;
        node.ValidationMessage = "Previous error";
        parent.Children.Add(node);

        _fileMock.Setup(f => f.Exists("/path/to/Parent/ValidName.cs")).Returns(false);
        _directoryMock.Setup(d => d.Exists("/path/to/Parent/ValidName.cs")).Returns(false);

        var args = new EditingNameChangedEventArgs(node, "ValidName.cs");

        // Act
        _viewMock.Raise(v => v.EditingNameChanged += null, this, args);

        // Assert
        node.HasValidationError.Should().BeFalse();
        node.ValidationMessage.Should().BeNull();
    }

    [Test]
    public void OnEditingNameChanged_SkipsExistenceCheck_WhenNameUnchanged()
    {
        // Arrange
        var parent = CreateTestNode("Parent", SolutionNodeKind.Folder, "/path/to/Parent");
        var node = CreateTestNode("SameName.cs", SolutionNodeKind.CSharpFile, "/path/to/Parent/SameName.cs", parent);
        parent.Children.Add(node);

        var args = new EditingNameChangedEventArgs(node, "SameName.cs");

        // Act
        _viewMock.Raise(v => v.EditingNameChanged += null, this, args);

        // Assert
        _fileMock.Verify(f => f.Exists(It.IsAny<string>()), Times.Never);
        _directoryMock.Verify(d => d.Exists(It.IsAny<string>()), Times.Never);
        node.HasValidationError.Should().BeFalse();
        node.ValidationMessage.Should().BeNull();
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
