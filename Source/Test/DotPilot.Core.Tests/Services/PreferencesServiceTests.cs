using System.IO.Abstractions;
using AwesomeAssertions;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Services;
using Moq;

namespace DotPilot.Core.Tests.Services;

public sealed class PreferencesServiceTests
{
    private readonly Mock<IFileSystem> _fileSystem = new();
    private readonly Mock<IFile> _file = new();
    private readonly Mock<IPaths> _paths = new();
    private readonly PreferencesService _sut;

    private const string TestPreferencesPath = "/test/preferences.toml";

    public PreferencesServiceTests()
    {
        _fileSystem.Setup(fs => fs.File).Returns(_file.Object);
        _paths.Setup(p => p.PreferencesFile).Returns(TestPreferencesPath);
        _sut = new PreferencesService(_fileSystem.Object, _paths.Object);
    }

    #region Initial State

    [Test]
    public void Current_IsDefaultPreferences_Initially()
    {
        // Assert
        _sut.Current.Should().NotBeNull();
        _sut.Current.CodeEditor.Should().NotBeNull();
        _sut.Current.KeyboardShortcuts.Should().NotBeNull();
    }

    [Test]
    public void LastLoadError_IsNull_Initially()
    {
        // Assert
        _sut.LastLoadError.Should().BeNull();
    }

    #endregion

    #region Load

    [Test]
    public void Load_CreatesDefaultAndSaves_WhenFileDoesNotExist()
    {
        // Arrange
        _file.Setup(f => f.Exists(TestPreferencesPath)).Returns(false);

        // Act
        _sut.Load();

        // Assert
        _file.Verify(f => f.WriteAllText(TestPreferencesPath, It.IsAny<string>()), Times.Once);
    }

    [Test]
    public void Load_ReturnsSuccess_WhenFileDoesNotExist()
    {
        // Arrange
        _file.Setup(f => f.Exists(TestPreferencesPath)).Returns(false);

        // Act
        var result = _sut.Load();

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Preferences.Should().NotBeNull();
    }

    [Test]
    public void Load_ParsesAndReturnsSuccess_WhenValidToml()
    {
        // Arrange
        const string validToml = """
            [code_editor]
            show_column_ruler = false
            column_ruler_position = 120
            convert_tabs_to_spaces = false
            highlight_current_line = false
            code_editor_theme = "Light"

            [keyboard_shortcuts]
            go_to_definition = "F11"
            """;

        _file.Setup(f => f.Exists(TestPreferencesPath)).Returns(true);
        _file.Setup(f => f.ReadAllText(TestPreferencesPath)).Returns(validToml);

        // Act
        var result = _sut.Load();

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Preferences.Should().NotBeNull();
    }

    [Test]
    public void Load_SetsCurrentFromFile_WhenValidToml()
    {
        // Arrange
        const string validToml = """
            [code_editor]
            show_column_ruler = false
            column_ruler_position = 120
            convert_tabs_to_spaces = false
            highlight_current_line = false
            code_editor_theme = "Light"

            [keyboard_shortcuts]
            go_to_definition = "F11"
            """;

        _file.Setup(f => f.Exists(TestPreferencesPath)).Returns(true);
        _file.Setup(f => f.ReadAllText(TestPreferencesPath)).Returns(validToml);

        // Act
        _sut.Load();

        // Assert
        _sut.Current.CodeEditor.ShowColumnRuler.Should().BeFalse();
        _sut.Current.CodeEditor.ColumnRulerPosition.Should().Be(120);
        _sut.Current.CodeEditor.ConvertTabsToSpaces.Should().BeFalse();
        _sut.Current.CodeEditor.HighlightCurrentLine.Should().BeFalse();
        _sut.Current.CodeEditor.CodeEditorTheme.Should().Be("Light");
        _sut.Current.KeyboardShortcuts.GoToDefinition.Should().Be("F11");
    }

    [Test]
    public void Load_ReturnsFailure_WhenInvalidToml()
    {
        // Arrange
        const string invalidToml = "this is not valid toml [[[";

        _file.Setup(f => f.Exists(TestPreferencesPath)).Returns(true);
        _file.Setup(f => f.ReadAllText(TestPreferencesPath)).Returns(invalidToml);

        // Act
        var result = _sut.Load();

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().NotBeNullOrEmpty();
    }

    [Test]
    public void Load_SetsLastLoadError_WhenInvalidToml()
    {
        // Arrange
        const string invalidToml = "this is not valid toml [[[";

        _file.Setup(f => f.Exists(TestPreferencesPath)).Returns(true);
        _file.Setup(f => f.ReadAllText(TestPreferencesPath)).Returns(invalidToml);

        // Act
        _sut.Load();

        // Assert
        _sut.LastLoadError.Should().NotBeNullOrEmpty();
        _sut.LastLoadError.Should().Contain(TestPreferencesPath);
    }

    #endregion

    #region Save

    [Test]
    public void Save_WritesTomlToPreferencesFile()
    {
        // Act
        _sut.Save();

        // Assert
        _file.Verify(f => f.WriteAllText(TestPreferencesPath, It.IsAny<string>()), Times.Once);
    }

    #endregion
}
