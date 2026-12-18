namespace Rogue.Client.Common;

/// <summary>Cancel this caller's wait without closing a shared network session; preserves the caller's context.</summary>
public static class ClientTasks
{
    public static async Task<T> WaitAsync<T>(Task<T> pending, CancellationToken token)
    {
        if (!token.CanBeCanceled) return await pending;
        var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = token.Register(() => cancelled.TrySetResult(true));
        if (await Task.WhenAny(pending, cancelled.Task) != pending || token.IsCancellationRequested)
        {
            Observe(pending);
            token.ThrowIfCancellationRequested();
        }
        return await pending;
    }

    public static async Task WaitAsync(Task pending, CancellationToken token)
    {
        if (!token.CanBeCanceled) { await pending; return; }
        var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = token.Register(() => cancelled.TrySetResult(true));
        if (await Task.WhenAny(pending, cancelled.Task) != pending || token.IsCancellationRequested)
        {
            Observe(pending);
            token.ThrowIfCancellationRequested();
        }
        await pending;
    }

    internal static void Observe(Task task) => _ = task.ContinueWith(t => { _ = t.Exception; },
        CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
        TaskScheduler.Default);
}
