using __Game__.Client;
using __Game__.Protocol;
using __Game__.Server;
using __Game__.Service.Logic;

var directory = Directory.CreateTempSubdirectory("sign-in-check-");
var clock = new SampleClock();
var roleA = Guid.NewGuid();
var roleB = Guid.NewGuid();
try
{
    using (var service = SampleServer.Create(new SignInService(directory.FullName, clock), 0))
    {
        await service.StartAsync();
        var url = new Uri(service.Urls.Single());
        using var a = new SignInClient(url);
        using var b = new SignInClient(url);
        await a.LoginAsync(roleA);
        await b.LoginAsync(roleB);
        for (int day = 1; day <= 4; day++)
        {
            if (day > 1) clock.Advance();
            foreach (var client in new[] { a, b })
            {
                Check(await client.QueryAsync(), day, Math.Min(2, day - 1), day == 1 ? 0 : day == 2 ? 10 : 30);
                if (day <= 2) await client.ClaimAsync();
            }
        }
        using var secondSessionA = new SignInClient(url);
        await secondSessionA.LoginAsync(roleA);
        var results = await Task.WhenAll(a.ClaimAsync(), secondSessionA.ClaimAsync());
        foreach (var result in results) Check(result, 4, 4, 100);
        Check(await a.ClaimAsync(), 4, 4, 100);
        Check(await b.QueryAsync(), 4, 2, 30);
        await service.StopAsync();
    }
    // A fresh service and login must recover the committed reward and cursor from disk.
    using var restarted = SampleServer.Create(new SignInService(directory.FullName, clock), 0);
    await restarted.StartAsync();
    using var returning = new SignInClient(new Uri(restarted.Urls.Single()));
    await returning.LoginAsync(roleA);
    Check(await returning.QueryAsync(), 4, 4, 100);
    for (int day = 5; day <= 8; day++)
    {
        clock.Advance();
        Check(await returning.QueryAsync(), Math.Min(day, 7), 4, 100);
    }
    Check(await returning.ClaimAsync(), 7, 7, 280);
    await restarted.StopAsync();
    Console.WriteLine("PASS: seven-day cap, catch-up claim, retries, role isolation and reload.");
}
finally
{
    directory.Delete(recursive: true);
}

static void Check(SignInSnapshot state, int unlocked, int claimed, int coins)
{
    if (state.UnlockedDays != unlocked || state.ClaimedDays != claimed || state.Coins != coins)
        throw new InvalidOperationException($"Expected {unlocked}/{claimed}/{coins}, got {state.UnlockedDays}/{state.ClaimedDays}/{state.Coins}.");
}

sealed class SampleClock : TimeProvider
{
    private DateTimeOffset now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => now;
    public void Advance() => now = now.AddDays(1);
}
