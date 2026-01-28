using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using DotPilot.Abstractions.Models;
using DotPilot.Infrastructure.LanguageServices;

namespace DotPilot.Ui.Views.Editor.SignatureHelp;

public sealed class SignatureHelpHandler : IDisposable
{
    private readonly TextEditor _editor;
    private OverloadInsightWindow? _signatureHelpWindow;
    private CancellationTokenSource? _signatureHelpCts;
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

    public void RequestViaDelegate(string filePath, int line, int column, string documentText, SignatureHelpProviderDelegate provider)
    {
        _ = Task.Run(() => ShowSignatureHelpAsync(filePath, line, column, documentText, provider));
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
        _signatureHelpCts?.Cancel();
        _signatureHelpWindow?.Close();
        _signatureHelpWindow = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Close();
        _signatureHelpCts?.Dispose();
    }

    private async Task ShowSignatureHelpAsync(
        string filePath,
        int line,
        int column,
        string documentText,
        SignatureHelpProviderDelegate provider)
    {
        if (_signatureHelpCts is not null)
            await _signatureHelpCts.CancelAsync();
        _signatureHelpCts = new CancellationTokenSource();
        var token = _signatureHelpCts.Token;

        try
        {
            var signatureHelp = await provider(
                filePath,
                line,
                column,
                documentText,
                token).ConfigureAwait(false);

            if (signatureHelp is null || signatureHelp.Signatures.Count == 0)
            {
                await Dispatcher.UIThread.InvokeAsync(Close);
                return;
            }

            await Dispatcher.UIThread.InvokeAsync(() => ShowSignatureHelpWindow(signatureHelp));
        }
        catch (OperationCanceledException)
        {
        }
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
