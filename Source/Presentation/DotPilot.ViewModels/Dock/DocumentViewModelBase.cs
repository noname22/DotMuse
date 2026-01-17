using CommunityToolkit.Mvvm.ComponentModel;
using Dock.Model.Mvvm.Controls;

namespace DotPilot.ViewModels.Dock;

public abstract partial class DocumentViewModelBase : Document
{
    [ObservableProperty]
    private string _filePath = string.Empty;

    [ObservableProperty]
    private bool _isDirty;

    partial void OnIsDirtyChanged(bool value)
    {
        UpdateTitle();
    }

    partial void OnFilePathChanged(string value)
    {
        UpdateTitle();
    }

    private void UpdateTitle()
    {
        var name = Path.GetFileName(FilePath);
        Title = IsDirty ? $"{name}*" : name;
    }
}
