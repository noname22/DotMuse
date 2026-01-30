using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class ErrorListModel : ObservableModel
{
    public ObservableCollection<DiagnosticItemModel> Diagnostics { get; } = [];

    public bool ShowErrors { get; set => SetProperty(ref field, value); } = true;
    public bool ShowWarnings { get; set => SetProperty(ref field, value); } = true;
    public bool ShowMessages { get; set => SetProperty(ref field, value); } = true;
    public int ErrorCount { get; set => SetProperty(ref field, value); }
    public int WarningCount { get; set => SetProperty(ref field, value); }
    public int MessageCount { get; set => SetProperty(ref field, value); }
}
