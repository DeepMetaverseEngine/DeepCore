using DeepCore.IO;
using DeepCore.NetClient;

namespace Rogue.Client.Common;

/// <summary>
/// Uses the host's codec, connection and synchronization context.
/// Requests, notifications and registration disposal run in the host's network Update environment.
/// It neither registers message IDs nor owns the session.
/// </summary>
public sealed class DeepCoreClientTransport
{
    private readonly INetClient client;
    public DeepCoreClientTransport(INetClient client) => this.client = client ?? throw new ArgumentNullException(nameof(client));

    public Task<TResponse> RequestAsync<TResponse>(ISerializable request, CancellationToken cancellationToken = default)
        where TResponse : ISerializable
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ClientTasks.WaitAsync(client.RequestAsync<TResponse>(request), cancellationToken);
    }

    /// <summary>The returned registration must be disposed when its feature/session is reset.</summary>
    public IDisposable Listen<T>(Func<T, Task> observer, Action<Exception> onError) where T : ISerializable
    {
        if (observer == null) throw new ArgumentNullException(nameof(observer));
        if (onError == null) throw new ArgumentNullException(nameof(onError));
        return new Registration<T>(client, observer, onError);
    }

    private sealed class Registration<T> : IDisposable where T : ISerializable
    {
        private IPushHandler? handler;
        private bool disposed;
        public Registration(INetClient client, Func<T, Task> observer, Action<Exception> onError)
        {
            handler = client.Listen<T>(message => ClientTasks.Observe(DeliverAsync(message, observer, onError)));
        }
        private async Task DeliverAsync(T message, Func<T, Task> observer, Action<Exception> onError)
        {
            if (disposed) return;
            try { await observer(message); }
            catch (Exception error) { if (!disposed) onError(error); }
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            var previous = handler;
            handler = null;
            previous?.Clear();
        }
    }
}
