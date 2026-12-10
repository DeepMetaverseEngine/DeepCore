using System.Text.Json;
using DeepCore.IO;
using DeepCrystal.ORM.Redis;
using SevenDays.Client;
using SevenDays.Contracts;
using SevenDays.Demo;
using SevenDays.Server;

if (args.Length != 2 || args[0] is not ("exercise" or "readback") || !Guid.TryParse(args[1], out var runId))
    throw new ArgumentException("Usage: Demo <exercise|readback> <run-guid>");
var connection = Environment.GetEnvironmentVariable("SIGNIN_SAMPLE_REDIS")
    ?? throw new ArgumentException("Set SIGNIN_SAMPLE_REDIS to your test Redis connection string.");
using var storage = new RedisORMFactory(connection);
string Key(string account) => $"sample:seven-days:{runId:N}:welcome-v1:{account}";

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

if (args[0] == "readback")
{
    // This mode opens fresh ORM mappings. It does not create missing records or record a login.
    foreach (var (account, claimed, coins) in new[] { ("A", 4, 100), ("B", 2, 30) })
    {
        using var record = new SignInRecordMapping(Key(account));
        var saved = await record.LoadDataAsync();
        Check(saved != null && saved.UnlockedDays == 4 && saved.ClaimedDays == claimed
              && saved.ActivityCoins == coins, $"Unexpected stored values for {account}.");
        Console.WriteLine($"STORE {account}: unlocked={saved.UnlockedDays}, claimed={claimed}, coins={coins}");
    }
    return;
}

using var clientCodec = new IOStreamPool(new SevenDays.Client.Wire.Serializer());
using var serverCodec = new IOStreamPool(new SevenDays.Server.Wire.Serializer());
var rewards = JsonSerializer.Deserialize<int[]>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "seven-days.json")))!;
var start = new DateOnly(2030, 1, 1);
var today = start;
var owners = new Dictionary<string, SignInModule>();

LoopbackSession Bind(string authenticatedAccount)
{
    if (!owners.TryGetValue(authenticatedAccount, out var module))
    {
        module = new SignInModule(Key(authenticatedAccount), rewards, () => today);
        owners.Add(authenticatedAccount, module);
    }
    return new LoopbackSession(module, clientCodec, serverCodec);
}

using var sessionA = Bind("A");
using var sessionB = Bind("B");
using var a = new SignInClient(sessionA);
using var b = new SignInClient(sessionB);
foreach (int offset in new[] { 0, 1, 3, 4 })
{
    today = start.AddDays(offset); // One calendar date is skipped. Only actual logins count.
    await a.QueryAsync();
    await b.QueryAsync();
    if (offset < 2)
    {
        Check(await a.ClaimAsync(), "Expected an initial reward for A. Use a fresh run GUID.");
        Check(await b.ClaimAsync(), "Expected an initial reward for B.");
    }
}
await a.QueryAsync(); // reopening the page on the same day
Check(a.State.UnlockedDays == 4 && a.State.ClaimedDays == 2 && a.State.ActivityCoins == 30, "Invalid baseline.");
Check(b.State.UnlockedDays == 4 && b.State.ClaimedDays == 2 && b.State.ActivityCoins == 30, "Invalid B baseline.");

int notifications = 0, redraws = 0;
string Grid(Progress state) => string.Join(" ", Enumerable.Range(1, 7).Select(day =>
    day <= state.ClaimedDays ? "已领" : day <= state.UnlockedDays ? "可领" : "未解锁"));
string visibleGrid = Grid(a.State);
Check(visibleGrid == "已领 已领 可领 可领 未解锁 未解锁 未解锁", "Wrong initial view.");
sessionA.ProgressReceived += OnNotify;
a.StateChanged += OnRedraw;
Check(await a.ClaimAsync(), "Catch-up claim failed.");
Check(!await a.ClaimAsync(), "Duplicate claim granted a reward.");
Check(notifications == 1 && redraws == 1, "Response and notification must produce one new view state.");
Check(visibleGrid == "已领 已领 已领 已领 未解锁 未解锁 未解锁", "The view did not apply the claim.");
Check(a.State.ClaimedDays == 4 && a.State.ActivityCoins == 100, "Expected day 3 and 4 rewards.");
Check(b.State.ClaimedDays == 2 && b.State.ActivityCoins == 30, "A modified B's client state.");
await b.QueryAsync();
Check(b.State.ClaimedDays == 2 && b.State.ActivityCoins == 30, "A modified B's stored state.");
Console.WriteLine("CLAIM A: days 3+4, coins 30 -> 100; one notification, one redraw; duplicate granted=false");
Console.WriteLine($"VIEW A: {visibleGrid}");
a.StateChanged -= OnRedraw;
sessionA.ProgressReceived -= OnNotify;
a.Dispose();
sessionA.Dispose();

using var reconnected = Bind("A");
using var freshClient = new SignInClient(reconnected);
await freshClient.QueryAsync();
Check(freshClient.State.ClaimedDays == 4 && freshClient.State.ActivityCoins == 100, "Relogin mismatch.");
Console.WriteLine("RELOGIN A: claimed=4, coins=100; B: claimed=2, coins=30");

using var sessionC = Bind("C");
using var c = new SignInClient(sessionC);
today = start;
await c.QueryAsync();
var racing = await Task.WhenAll(
    sessionC.RequestAsync<ClaimResult>(new ClaimRewards()),
    sessionC.RequestAsync<ClaimResult>(new ClaimRewards()));
Check(racing.Count(reply => reply.Granted) == 1, "Concurrent requests both claimed day 1.");
for (int offset = 1; offset <= 7; offset++)
{
    today = start.AddDays(offset);
    await c.QueryAsync();
}
Check(await c.ClaimAsync(), "Expected remaining rewards.");
Check(!await c.ClaimAsync() && c.State.UnlockedDays == 7 && c.State.ClaimedDays == 7
      && c.State.ActivityCoins == 280, "Seven-day limit failed.");
Console.WriteLine("LIMIT C: eight distinct login dates, seven rewards, coins=280");

void OnNotify(ProgressChanged _) => notifications++;
void OnRedraw(Progress state)
{
    visibleGrid = Grid(state);
    redraws++;
}
