namespace DotPilot.Models;

public class DocumentModel : ObservableModel
{
    public string FilePath { get; set => SetProperty(ref field, value); } = string.Empty;
    public string FileName { get; set => SetProperty(ref field, value); } = string.Empty;
    public bool IsDirty { get; set => SetProperty(ref field, value); }
    public int CaretLine { get; set => SetProperty(ref field, value); } = 1;
    public int CaretColumn { get; set => SetProperty(ref field, value); } = 1;
    public int ScrollLine { get; set => SetProperty(ref field, value); }
    public int ScrollColumn { get; set => SetProperty(ref field, value); }
}
