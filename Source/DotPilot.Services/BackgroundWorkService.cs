using System.Threading.Channels;
using DotPilot.Abstractions.Threading;
using Microsoft.Extensions.Logging;

namespace DotPilot.Services;

public abstract class BackgroundWorkServiceBase<TRequest, TResult> : IAsyncDisposable
    where TRequest : class
    where TResult : class
{
    private readonly Channel<TRequest> _inputChannel = Channel.CreateUnbounded<TRequest>();
    private readonly Channel<TResult> _outputChannel = Channel.CreateUnbounded<TResult>();
    private readonly Task _workerTask;
    private readonly CancellationTokenSource _shutdownCts = new();
    private readonly ILogger _logger;
    private readonly IDispatcher _dispatcher;

    protected CancellationToken ShutdownToken => _shutdownCts.Token;

    protected BackgroundWorkServiceBase(IDispatcher dispatcher, ILogger logger)
    {
        _dispatcher = dispatcher;
        _logger = logger;
        _workerTask = Task.Run(WorkerLoopAsync);
    }

    public void EnqueueRequest(TRequest request)
    {
        _inputChannel.Writer.TryWrite(request);
    }

    private void PumpEvents()
    {
        while (_outputChannel.Reader.TryRead(out var result))
        {
            try
            {
                DispatchResult(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error dispatching result {ResultType}", result.GetType().Name);
            }
        }
    }

    private async Task WorkerLoopAsync()
    {
        try
        {
            await foreach (var request in _inputChannel.Reader.ReadAllAsync(_shutdownCts.Token))
            {
                try
                {
                    var result = await ProcessRequestAsync(request, _shutdownCts.Token);
                    await _outputChannel.Writer.WriteAsync(result, _shutdownCts.Token);
                    _dispatcher.Post(PumpEvents);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing request {RequestType}", request.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _outputChannel.Writer.Complete();
        }
    }

    protected abstract Task<TResult> ProcessRequestAsync(TRequest request, CancellationToken cancellationToken);
    protected abstract void DispatchResult(TResult result);

    public async ValueTask DisposeAsync()
    {
        await _shutdownCts.CancelAsync();
        _inputChannel.Writer.Complete();

        try
        {
            await _workerTask.WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (TimeoutException ex)
        {
            _logger.LogWarning(ex, "Background worker did not terminate in time");
        }

        _shutdownCts.Dispose();
        GC.SuppressFinalize(this);
    }
}
