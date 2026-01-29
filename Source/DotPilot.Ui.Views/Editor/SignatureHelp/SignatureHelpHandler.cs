using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using DotPilot.Abstractions.Models;
using DotPilot.Infrastructure.LanguageServices;

namespace DotPilot.Ui.Views.Editor.SignatureHelp;

public sealed class SignatureHelpHandler : IDisposable
{
    private readonly TextEditor _editor;
    private OverloadInsightWindow? _signatureHelpWindow;
    private Guid? _pendingRequestId;
    private bool _disposed;

    public SignatureHelpHandler(TextEditor editor)
    {
        _editor = editor;
    }

    public Guid RequestViaQueue(IRoslynBackgroundWorkService queueService, string filePath)
    {
        var location = _editor.Document.GetLocation(_editor.CaretOffset);
        var request = new SignatureHelpRequest(filePath, location.Line, location.Column, _editor.Document.Text);
        _pendingRequestId = queueService.Request(request);
        return _pendingRequestId.Value;
    }

    public void OnResultReceived(SignatureHelpResult result)
    {
        if (result.RequestId != _pendingRequestId) return;

        if (!result.Success || result.SignatureHelp is null || result.SignatureHelp.Signatures.Count == 0)
        {
            Close();
            return;
        }

        ShowSignatureHelpWindow(result.SignatureHelp);
    }

    public void Close()
    {
        _signatureHelpWindow?.Close();
        _signatureHelpWindow = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Close();
    }

    private void ShowSignatureHelpWindow(SignatureHelpInfo signatureHelp)
    {
        if (_signatureHelpWindow is not null)
        {
            _signatureHelpWindow.Provider = new SignatureHelpOverloadProvider(signatureHelp);
        }
        else
        {
            _signatureHelpWindow = new OverloadInsightWindow(_editor.TextArea)
            {
                Provider = new SignatureHelpOverloadProvider(signatureHelp)
            };
            _signatureHelpWindow.Closed += (_, _) => _signatureHelpWindow = null;
            _signatureHelpWindow.Show();
        }
    }
}
