using DeepCore.IO;
using DeepCrystal.RPC;
using DeepFrozen.RPC.Invoker;
using SevenDays.Client;
using SevenDays.Contracts;
using SevenDays.Server;

namespace SevenDays.Demo;

// In-process transport for this example. The host selects the owner when binding the session.
internal sealed class LoopbackSession : ISignInSession, IDisposable
{
    private readonly IOStreamPool clientCodec;
    private readonly IOStreamPool serverCodec;
    private readonly RpcServiceInvoker handlers;
    private readonly SignInModule owner;
    private bool disposed;

    public event Action<ProgressChanged> ProgressReceived;

    public LoopbackSession(SignInModule owner, IOStreamPool clientCodec, IOStreamPool serverCodec)
    {
        this.owner = owner;
        this.clientCodec = clientCodec;
        this.serverCodec = serverCodec;
        handlers = new RpcServiceInvoker(typeof(SignInModule), serverCodec);
        owner.Changed += DeliverNotification;
    }

    public async Task<T> RequestAsync<T>(ISerializable request) where T : class, ISerializable
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var completion = new TaskCompletionSource<BinaryMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var sent = clientCodec.ToBinary(request);
        bool found = handlers.RpcInvoke(RemoteAddress.NULL, owner, sent, (reply, error) =>
        {
            if (error != null) completion.TrySetException(error);
            else completion.TrySetResult(reply);
        });
        if (!found) throw new InvalidOperationException($"Missing RPC handler for {request.GetType().Name}.");
        var received = await completion.Task.WaitAsync(TimeSpan.FromSeconds(15));
        return clientCodec.ToSerializable<T>(received) ?? throw new InvalidDataException("Invalid reply.");
    }

    private void DeliverNotification(ProgressChanged notification)
    {
        var copy = clientCodec.ToSerializable<ProgressChanged>(serverCodec.ToBinary(notification));
        ProgressReceived?.Invoke(copy ?? throw new InvalidDataException("Invalid notification."));
    }

    public void Dispose()
    {
        disposed = true;
        owner.Changed -= DeliverNotification;
    }
}
