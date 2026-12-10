using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using __Game__.Generated;
using __Game__.Protocol;

namespace __Game__.Client;

public sealed class SignInClient : IDisposable
{
    private readonly HttpClient http;
    private readonly PacketCodec packets = new PacketCodec();
    private readonly SemaphoreSlim session = new SemaphoreSlim(1, 1);

    public SignInSnapshot State { get; private set; }
    public event Action<SignInSnapshot> Changed;

    public SignInClient(Uri server) => http = new HttpClient { BaseAddress = server };

    public async Task LoginAsync(Guid demoRole)
    {
        await session.WaitAsync();
        try
        {
            using var response = await http.PostAsync("sample/login/" + demoRole.ToString("N"), null);
            response.EnsureSuccessStatusCode();
            string token = await response.Content.ReadAsStringAsync();
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            State = null;
        }
        finally { session.Release(); }
    }

    public Task<SignInSnapshot> QueryAsync() => SendAsync(new QuerySignIn());
    public Task<SignInSnapshot> ClaimAsync() => SendAsync(new ClaimSignIn());

    private async Task<SignInSnapshot> SendAsync(object message)
    {
        SignInSnapshot snapshot;
        await session.WaitAsync();
        try
        {
            using var body = new ByteArrayContent(packets.Write(message));
            using var response = await http.PostAsync("sample/sign-in", body);
            response.EnsureSuccessStatusCode();
            snapshot = (SignInSnapshot)packets.Read(await response.Content.ReadAsByteArrayAsync());
            State = snapshot;
        }
        finally { session.Release(); }
        Changed?.Invoke(snapshot);
        return snapshot;
    }

    public void Dispose() => http.Dispose();
}
