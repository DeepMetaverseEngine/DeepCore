using System;
using System.IO;
using System.Text.Json;
using __Game__.Protocol;

namespace __Game__.Service.Logic;

// This single-process sample has one writer. Coins and the claimed cursor share a file commit.
public sealed class SignInService
{
    private static readonly int[] Rewards = { 10, 20, 30, 40, 50, 60, 70 };
    private readonly object gate = new();
    private readonly string directory;
    private readonly TimeProvider clock;

    public SignInService(string directory, TimeProvider clock)
    {
        this.directory = Directory.CreateDirectory(directory).FullName;
        this.clock = clock;
    }

    public SignInSnapshot Handle(Guid role, bool claim)
    {
        lock (gate)
        {
            string path = Path.Combine(directory, role.ToString("N") + ".json");
            var state = File.Exists(path)
                ? JsonSerializer.Deserialize<Progress>(File.ReadAllBytes(path)) ?? throw new InvalidDataException(path)
                : new Progress();
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            bool advanced = today > state.LastDay && state.UnlockedDays < Rewards.Length;
            if (advanced)
            {
                state.LastDay = today;
                state.UnlockedDays++;
            }

            bool hasRewards = claim && state.ClaimedDays < state.UnlockedDays;
            if (hasRewards)
            {
                while (state.ClaimedDays < state.UnlockedDays)
                    state.Coins += Rewards[state.ClaimedDays++];
            }

            if (advanced || hasRewards)
            {
                string next = path + ".tmp";
                File.WriteAllBytes(next, JsonSerializer.SerializeToUtf8Bytes(state));
                File.Move(next, path, overwrite: true);
            }
            return new SignInSnapshot { ClaimedDays = state.ClaimedDays, UnlockedDays = state.UnlockedDays, Coins = state.Coins };
        }
    }

    private sealed class Progress
    {
        public DateOnly LastDay { get; set; }
        public int UnlockedDays { get; set; }
        public int ClaimedDays { get; set; }
        public int Coins { get; set; }
    }
}
