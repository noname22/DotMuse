using System.ComponentModel;
using System.Runtime.CompilerServices;
using Dock.Model.Avalonia.Controls;

namespace DotPilot.Ui.Presenters.Dock;

public abstract class DocumentViewModelBase : Document
{
    private string _filePath = string.Empty;
    private bool _isDirty;

    public new event PropertyChangedEventHandler? PropertyChanged;

    public string FilePath
    {
        get => _filePath;
        set
        {
            if (_filePath == value) return;
            _filePath = value;
            OnPropertyChanged();
            UpdateTitle();
        }
    }

    public bool IsDirty
    {
        get => _isDirty;
        set
        {
            if (_isDirty == value) return;
            _isDirty = value;
            OnPropertyChanged();
            UpdateTitle();
        }
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private void UpdateTitle()
    {
        var name = Path.GetFileName(FilePath);
        Title = IsDirty ? $"{name}*" : name;
    }
}
