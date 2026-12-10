using DeepCrystal.RPC;
using SevenDays.Contracts;

namespace SevenDays.Server;

public sealed class SignInModule
{
    private readonly string recordKey;
    private readonly int[] rewards;
    private readonly Func<DateOnly> businessDate;
    private readonly SemaphoreSlim writer = new(1, 1);

    public event Action<ProgressChanged> Changed;

    // The host binds one owner to a trusted account and activity. No request accepts that identity.
    public SignInModule(string recordKey, IReadOnlyList<int> dailyRewards, Func<DateOnly> businessDate)
    {
        if (dailyRewards.Count != 7 || dailyRewards.Any(value => value <= 0))
            throw new ArgumentException("Expected seven positive rewards.", nameof(dailyRewards));
        this.recordKey = recordKey;
        rewards = dailyRewards.ToArray();
        this.businessDate = businessDate;
    }

    [RpcHandler]
    public async Task<QueryResult> QueryAsync(QueryProgress request)
    {
        var result = await ApplyAsync(claim: false);
        return new QueryResult { State = result.State };
    }

    [RpcHandler]
    public async Task<ClaimResult> ClaimAsync(ClaimRewards request)
    {
        var result = await ApplyAsync(claim: true);
        if (result.Granted)
            Changed?.Invoke(new ProgressChanged { State = result.State });
        return result;
    }

    private async Task<ClaimResult> ApplyAsync(bool claim)
    {
        await writer.WaitAsync();
        try
        {
            // A new mapping reads committed state on retries, including after a failed acknowledgement.
            using var record = new SignInRecordMapping(recordKey);
            await record.LoadOrCreateDataAsync();
            int day = businessDate().DayNumber;
            bool newDay = record.UnlockedDays < rewards.Length && day > record.LastLoginDay;
            if (newDay)
            {
                record.LastLoginDay = day;
                record.UnlockedDays++;
            }

            bool grant = claim && record.ClaimedDays < record.UnlockedDays;
            if (grant)
            {
                // Array index 0 is day 1. Only the unclaimed suffix contributes to the balance.
                int balance = record.ActivityCoins;
                for (int index = record.ClaimedDays; index < record.UnlockedDays; index++)
                    balance = checked(balance + rewards[index]);
                record.ActivityCoins = balance;
                record.ClaimedDays = record.UnlockedDays;
            }

            if (newDay || grant)
            {
                record.Revision++;
                await record.FlushAsync();
            }

            return new ClaimResult
            {
                Granted = grant,
                State = new Progress
                {
                    UnlockedDays = record.UnlockedDays,
                    ClaimedDays = record.ClaimedDays,
                    ActivityCoins = record.ActivityCoins,
                    Revision = record.Revision
                }
            };
        }
        finally
        {
            writer.Release();
        }
    }
}
