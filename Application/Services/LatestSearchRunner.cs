namespace TinyFileViewer.Application.Services;

/// <summary>
/// Coordinates cancelable single-flight background search operations.
/// Starting a new search automatically cancels the previous in-flight search so only
/// the latest query is executed and applied.
/// </summary>
public sealed class LatestSearchRunner : IDisposable
{
    private readonly object _gate = new();
    private CancellationTokenSource? _activeCts;
    private long _generation;
    private bool _disposed;

    /// <summary>
    /// Cancels any currently running search operation.
    /// </summary>
    public void Cancel()
    {
        CancellationTokenSource? toCancel;
        lock (_gate)
        {
            _generation++;
            toCancel = _activeCts;
            _activeCts = null;
        }

        if (toCancel is not null)
        {
            try
            {
                toCancel.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
            finally
            {
                toCancel.Dispose();
            }
        }
    }

    /// <summary>
    /// Cancels any prior search and runs <paramref name="work"/> asynchronously on a background thread.
    /// Returns <c>(true, result)</c> if this run completed as the latest active search,
    /// or <c>(false, default)</c> if it was canceled or superseded by a newer search.
    /// </summary>
    public async Task<(bool Completed, TResult? Result)> RunAsync<TResult>(
        Func<CancellationToken, TResult> work)
    {
        ArgumentNullException.ThrowIfNull(work);

        CancellationTokenSource cts;
        CancellationTokenSource? previous;
        long myGeneration;

        lock (_gate)
        {
            if (_disposed)
            {
                return (false, default);
            }

            myGeneration = ++_generation;
            previous = _activeCts;
            cts = new CancellationTokenSource();
            _activeCts = cts;
        }

        if (previous is not null)
        {
            try
            {
                previous.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
            finally
            {
                previous.Dispose();
            }
        }

        CancellationToken token = cts.Token;

        try
        {
            TResult result = await Task.Run(() =>
            {
                token.ThrowIfCancellationRequested();
                return work(token);
            }, token).ConfigureAwait(true);

            if (token.IsCancellationRequested)
            {
                return (false, default);
            }

            lock (_gate)
            {
                if (_disposed || myGeneration != _generation)
                {
                    return (false, default);
                }
            }

            return (true, result);
        }
        catch (OperationCanceledException)
        {
            return (false, default);
        }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_activeCts, cts))
                {
                    _activeCts = null;
                    cts.Dispose();
                }
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
        }
        Cancel();
    }
}
