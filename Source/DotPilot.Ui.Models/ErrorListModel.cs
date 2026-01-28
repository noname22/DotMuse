using DotPilot.Abstractions;
using DotPilot.Ui.Abstractions.Models;

using System.Collections.ObjectModel;

namespace DotPilot.Ui.Models;

public class ErrorListModel : ObservableModel
{
    private bool _showErrors = true;
    private bool _showWarnings = true;
    private bool _showMessages = true;
    private int _errorCount;
    private int _warningCount;
    private int _messageCount;

    public ObservableCollection<DiagnosticItemModel> Diagnostics { get; } = [];

    public bool ShowErrors
    {
        get => _showErrors;
        set => SetProperty(ref _showErrors, value);
    }

    public bool ShowWarnings
    {
        get => _showWarnings;
        set => SetProperty(ref _showWarnings, value);
    }

    public bool ShowMessages
    {
        get => _showMessages;
        set => SetProperty(ref _showMessages, value);
    }

    public int ErrorCount
    {
        get => _errorCount;
        set => SetProperty(ref _errorCount, value);
    }

    public int WarningCount
    {
        get => _warningCount;
        set => SetProperty(ref _warningCount, value);
    }

    public int MessageCount
    {
        get => _messageCount;
        set => SetProperty(ref _messageCount, value);
    }
}
