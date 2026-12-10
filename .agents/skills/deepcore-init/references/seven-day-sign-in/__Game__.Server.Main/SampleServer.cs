using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using __Game__.Generated;
using __Game__.Protocol;
using __Game__.Service.Logic;

namespace __Game__.Server;

public static class SampleServer
{
    public static WebApplication Create(SignInService service, int port)
    {
        var builder = WebApplication.CreateSlimBuilder();
        // Local demo login binds a role to a fresh session. The request body never selects the reward owner.
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, port));
        var app = builder.Build();
        var sessions = new ConcurrentDictionary<string, Guid>();
        var packets = new PacketCodec();
        app.MapPost("/sample/login/{role:guid}", (Guid role) =>
        {
            var token = Guid.NewGuid().ToString("N");
            sessions[token] = role;
            return Results.Text(token);
        });
        app.MapPost("/sample/sign-in", async (HttpRequest request) =>
        {
            if (!AuthenticationHeaderValue.TryParse(request.Headers.Authorization, out var auth)
                || auth.Scheme != "Bearer" || auth.Parameter == null || !sessions.TryGetValue(auth.Parameter, out var role))
                return Results.Unauthorized();

            using var body = new MemoryStream();
            await request.Body.CopyToAsync(body);
            var message = packets.Read(body.ToArray());
            if (message is not QuerySignIn && message is not ClaimSignIn)
                return Results.BadRequest();
            return Results.Bytes(packets.Write(service.Handle(role, message is ClaimSignIn)), "application/octet-stream");
        });
        return app;
    }
}
