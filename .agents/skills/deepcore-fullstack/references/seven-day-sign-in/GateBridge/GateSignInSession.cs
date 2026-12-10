using DeepCore.IO;
using DeepCore.Protocol;
using Gate.Client;
using SevenDays.Client;
using SevenDays.Contracts;

namespace SevenDays.GateBridge;

// Install once per GateClient. Create a fresh SignInClient for each authenticated role.
public sealed class GateSignInSession : GateClientModule, ISignInSession
{
    public GateSignInSession(GateClient client) : base(client) { }

    public event Action<ProgressChanged> ProgressReceived;

    public Task<T> RequestAsync<T>(ISerializable request) where T : class, ISerializable
        => GameSession.RequestAsync<T>(request);

    [NotifyHandler]
    private void Receive(ProgressChanged change) => ProgressReceived?.Invoke(change);

    protected override void OnDisposing() => ProgressReceived = null;
}
