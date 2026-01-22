using DotPilot.Core.Abstractions.Services;

namespace DotPilot.LanguageServices.Queue;

public sealed class RoslynQueueService : IRoslynQueueService, IDisposable
{
    private readonly RoslynWorkQueue _workQueue;
    private readonly RoslynResultDispatcher _dispatcher;

    public event EventHandler<CompletionResultEventArgs>? CompletionReceived;
    public event EventHandler<SignatureHelpResultEventArgs>? SignatureHelpReceived;
    public event EventHandler<HoverInfoResultEventArgs>? HoverInfoReceived;
    public event EventHandler<DiagnosticsResultEventArgs>? DiagnosticsReceived;
    public event EventHandler<GoToDefinitionResultEventArgs>? GoToDefinitionReceived;
    public event EventHandler<FindReferencesResultEventArgs>? FindReferencesReceived;
    public event EventHandler<FindImplementationsResultEventArgs>? FindImplementationsReceived;

    public RoslynQueueService(RoslynWorkQueue workQueue, RoslynResultDispatcher dispatcher)
    {
        _workQueue = workQueue;
        _dispatcher = dispatcher;

        _dispatcher.CompletionReceived += (s, e) => CompletionReceived?.Invoke(this, e);
        _dispatcher.SignatureHelpReceived += (s, e) => SignatureHelpReceived?.Invoke(this, e);
        _dispatcher.HoverInfoReceived += (s, e) => HoverInfoReceived?.Invoke(this, e);
        _dispatcher.DiagnosticsReceived += (s, e) => DiagnosticsReceived?.Invoke(this, e);
        _dispatcher.GoToDefinitionReceived += (s, e) => GoToDefinitionReceived?.Invoke(this, e);
        _dispatcher.FindReferencesReceived += (s, e) => FindReferencesReceived?.Invoke(this, e);
        _dispatcher.FindImplementationsReceived += (s, e) => FindImplementationsReceived?.Invoke(this, e);
    }

    public Guid RequestCompletion(
        string filePath,
        int line,
        int column,
        string documentText,
        CompletionTriggerKind triggerKind,
        char? triggerCharacter,
        string filterText,
        int startOffset)
    {
        var request = new CompletionRequest(filePath, line, column, documentText, triggerKind, triggerCharacter, filterText, startOffset);
        _workQueue.Enqueue(request);
        return request.Id;
    }

    public Guid RequestCompletionFilter(Guid sessionId, string filterText)
    {
        var request = new CompletionFilterRequest(sessionId, filterText);
        _workQueue.Enqueue(request);
        return request.Id;
    }

    public void InvalidateCompletionSession(Guid sessionId)
    {
        _workQueue.InvalidateCompletionSession(sessionId);
    }

    public Guid RequestSignatureHelp(
        string filePath,
        int line,
        int column,
        string documentText)
    {
        var request = new SignatureHelpRequest(filePath, line, column, documentText);
        _workQueue.Enqueue(request);
        return request.Id;
    }

    public Guid RequestHoverInfo(
        string filePath,
        int line,
        int column)
    {
        var request = new HoverInfoRequest(filePath, line, column);
        _workQueue.Enqueue(request);
        return request.Id;
    }

    public Guid RequestDiagnostics(string filePath)
    {
        var request = new DiagnosticsRequest(filePath);
        _workQueue.Enqueue(request);
        return request.Id;
    }

    public Guid RequestGoToDefinition(
        string filePath,
        int line,
        int column)
    {
        var request = new GoToDefinitionRequest(filePath, line, column);
        _workQueue.Enqueue(request);
        return request.Id;
    }

    public Guid RequestFindReferences(
        string filePath,
        int line,
        int column)
    {
        var request = new FindReferencesRequest(filePath, line, column);
        _workQueue.Enqueue(request);
        return request.Id;
    }

    public Guid RequestFindImplementations(
        string filePath,
        int line,
        int column)
    {
        var request = new FindImplementationsRequest(filePath, line, column);
        _workQueue.Enqueue(request);
        return request.Id;
    }

    public void Dispose()
    {
        _dispatcher.Dispose();
        _workQueue.Dispose();
    }
}
