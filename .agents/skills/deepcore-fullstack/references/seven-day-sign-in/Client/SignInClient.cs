using DeepCore.IO;
using SevenDays.Contracts;

namespace SevenDays.Client;

// Adapt this boundary to the authenticated Session available in the consuming project.
public interface ISignInSession
{
    Task<T> RequestAsync<T>(ISerializable request) where T : class, ISerializable;
    event Action<ProgressChanged> ProgressReceived;
}

public sealed class SignInClient : IDisposable
{
    private readonly ISignInSession session;
    private bool disposed;

    public Progress State { get; private set; }
    public event Action<Progress> StateChanged;

    public SignInClient(ISignInSession session)
    {
        this.session = session;
        session.ProgressReceived += OnProgress;
    }

    public async Task QueryAsync()
    {
        var reply = await session.RequestAsync<QueryResult>(new QueryProgress());
        if (!reply.IsSuccess) throw new InvalidOperationException(reply.s2c_msg);
        Apply(reply.State);
    }

    public async Task<bool> ClaimAsync()
    {
        var reply = await session.RequestAsync<ClaimResult>(new ClaimRewards());
        if (!reply.IsSuccess) throw new InvalidOperationException(reply.s2c_msg);
        Apply(reply.State);
        return reply.Granted;
    }

    private void OnProgress(ProgressChanged message) => Apply(message.State);

    // The host dispatches callbacks on this client's execution context.
    private void Apply(Progress next)
    {
        if (disposed || (State != null && next.Revision <= State.Revision)) return;
        State = next;
        StateChanged?.Invoke(next);
    }

    public void Dispose()
    {
        disposed = true;
        session.ProgressReceived -= OnProgress;
        StateChanged = null;
    }
}
