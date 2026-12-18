using DeepCore.Xml;

namespace Rogue.Client.Common;

/// <summary>
/// Session lifetime and cache notifications on the host's synchronization context.
/// Calls, snapshots, push callbacks and disposal must use that same context; owns no connection or scheduler.
/// </summary>
public abstract class ClientModule : IDisposable
{
    private CancellationTokenSource session = new();
    private readonly List<IDisposable> subscriptions = new();
    private long generation;
    private long invalidation;
    private int applyDepth;
    private bool disposed;
    private bool stale = true;
    private bool loaded;
    private Task? refreshTask;
    private Exception? refreshError;
    private Exception? notificationError;

    public event Action? Changed;
    public bool IsStale => stale;
    public bool IsLoaded => loaded;
    public Exception? LastRefreshError => refreshError;
    public Exception? LastNotificationError => notificationError;

    /// <summary>DTOs use public fields. Use UTC ticks for times; override for custom data layouts.</summary>
    protected virtual T Copy<T>(T value) => XmlUtil.CloneObject(value);
    protected abstract void ClearState();
    protected virtual void OnReset() { }

    /// <summary>Bind a multi-step operation, including queued work and follow-up refreshes, to one session.</summary>
    protected CancellationTokenSource LinkSession(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        return CancellationTokenSource.CreateLinkedTokenSource(session.Token, cancellationToken);
    }

    protected async Task<T> RequestAsync<T>(Func<CancellationToken, Task<T>> request,
        Action<T>? apply = null, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        var epoch = generation;
        using var cancellation = LinkSession(cancellationToken);
        var token = cancellation.Token;
        token.ThrowIfCancellationRequested();
        var result = Copy(await ClientTasks.WaitAsync(request(token), token));
        ApplyForSession(epoch, () => { if (apply != null) apply(Copy(result)); }, token, notify: apply != null);
        // An observer may reset or dispose the module while handling Changed.
        CheckSession(epoch, token);
        return result;
    }

    protected Task ApplyAsync(Action action, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        return ApplyForSessionAsync(generation, action, cancellationToken, ignoreStale: false);
    }

    private Task ApplyForSessionAsync(long epoch, Action action, CancellationToken token, bool ignoreStale)
    {
        if (ignoreStale && !IsCurrent(epoch)) return Task.CompletedTask;
        try
        {
            ApplyForSession(epoch, action, token, notify: true);
            if (!ignoreStale) CheckSession(epoch, token);
            return Task.CompletedTask;
        }
        catch (OperationCanceledException error)
        {
            if (ignoreStale && !IsCurrent(epoch)) return Task.CompletedTask;
            return Task.FromCanceled(error.CancellationToken.IsCancellationRequested
                ? error.CancellationToken : new CancellationToken(true));
        }
        catch (Exception error) { return Task.FromException(error); }
    }

    protected Func<T, Task> PushHandler<T>(Action<T> apply)
    {
        ThrowIfDisposed();
        var epoch = generation;
        return value =>
        {
            if (!IsCurrent(epoch)) return Task.CompletedTask;
            var snapshot = Copy(value);
            return ApplyForSessionAsync(epoch, () => apply(snapshot), CancellationToken.None, ignoreStale: true);
        };
    }

    protected void TrackSubscription(IDisposable subscription)
    {
        if (subscription == null) throw new ArgumentNullException(nameof(subscription));
        if (!disposed) { subscriptions.Add(subscription); return; }
        subscription.Dispose();
    }

    public void Invalidate()
    {
        if (disposed) return;
        stale = true;
        invalidation++;
        if (applyDepth == 0) NotifyChanged(generation);
    }

    /// <summary>Coalesces refreshes. Caller cancellation cancels its wait; the shared refresh belongs to the session.</summary>
    protected Task RefreshCoreAsync(Func<CancellationToken, Task> load, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();
        TaskCompletionSource<bool>? starter = null;
        var epoch = generation;
        var token = session.Token;
        if (refreshTask == null)
        {
            stale = true;
            starter = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            refreshTask = starter.Task;
        }
        var result = refreshTask;
        if (starter != null) ClientTasks.Observe(RefreshLoopAsync(load, epoch, token, starter));
        return ClientTasks.WaitAsync(result, cancellationToken);
    }

    private async Task RefreshLoopAsync(Func<CancellationToken, Task> load, long epoch, CancellationToken token,
        TaskCompletionSource<bool> completion)
    {
        try
        {
            while (true)
            {
                CheckSession(epoch, token);
                var stamp = invalidation;
                await ClientTasks.WaitAsync(load(token), token);
                var complete = false;
                ApplyForSession(epoch, () =>
                {
                    loaded = true;
                    refreshError = null;
                    complete = invalidation == stamp;
                    stale = !complete;
                    if (complete && ReferenceEquals(refreshTask, completion.Task)) refreshTask = null;
                }, token, notify: true);
                if (complete)
                {
                    CheckSession(epoch, token);
                    completion.TrySetResult(true);
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
            if (ReferenceEquals(refreshTask, completion.Task)) refreshTask = null;
            completion.TrySetCanceled();
        }
        catch (Exception error)
        {
            if (IsCurrent(epoch))
            {
                stale = true;
                refreshError = error;
                if (ReferenceEquals(refreshTask, completion.Task)) refreshTask = null;
                NotifyChanged(epoch);
            }
            if (IsCurrent(epoch)) completion.TrySetException(error);
            else completion.TrySetCanceled();
        }
    }

    private void ApplyForSession(long epoch, Action action, CancellationToken token, bool notify)
    {
        CheckSession(epoch, token);
        applyDepth++;
        try { action(); }
        finally { applyDepth--; }
        if (notify && applyDepth == 0) NotifyChanged(epoch);
    }

    private void NotifyChanged(long epoch)
    {
        if (!IsCurrent(epoch) || Changed == null) return;
        foreach (Action observer in Changed.GetInvocationList())
        {
            if (!IsCurrent(epoch)) return;
            try { observer(); }
            catch (Exception error)
            {
                if (IsCurrent(epoch)) notificationError = error;
            }
        }
    }

    private bool IsCurrent(long epoch) => !disposed && generation == epoch;

    /// <summary>Retain a callback or cleanup failure without interrupting the remaining cleanup.</summary>
    protected void RecordNotificationError(Exception error) => notificationError = error;

    private void ThrowIfDisposed()
    { if (disposed) throw new ObjectDisposedException(GetType().Name); }

    private void CheckSession(long epoch, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!IsCurrent(epoch)) throw new OperationCanceledException("The client session changed.", new CancellationToken(true));
    }

    public void Reset()
    {
        ThrowIfDisposed();
        var previous = session;
        session = new CancellationTokenSource();
        var epoch = ++generation;
        invalidation++;
        stale = true;
        loaded = false;
        refreshError = notificationError = null;
        refreshTask = null;
        var previousSubscriptions = subscriptions.ToArray();
        subscriptions.Clear();
        ClearState();
        Release(previous, previousSubscriptions);
        if (!IsCurrent(epoch)) return;
        OnReset();
        NotifyChanged(epoch);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        generation++;
        var previous = session;
        var previousSubscriptions = subscriptions.ToArray();
        subscriptions.Clear();
        refreshTask = null;
        ClearState();
        Changed = null;
        Release(previous, previousSubscriptions);
    }

    private void Release(CancellationTokenSource previous, IEnumerable<IDisposable> previousSubscriptions)
    {
        var failures = new List<Exception>();
        try { previous.Cancel(); } catch (Exception error) { failures.Add(error); }
        try { previous.Dispose(); } catch (Exception error) { failures.Add(error); }
        foreach (var subscription in previousSubscriptions)
            try { subscription.Dispose(); } catch (Exception error) { failures.Add(error); }
        if (failures.Count > 0)
            notificationError = failures.Count == 1 ? failures[0] : new AggregateException(failures);
    }
}
