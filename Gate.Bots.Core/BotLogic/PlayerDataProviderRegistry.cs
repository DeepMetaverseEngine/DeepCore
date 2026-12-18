using System.Collections.Generic;

namespace Common.Bots.BotLogic
{
    public static class PlayerDataProviderRegistry
    {
        private static readonly List<IPlayerDataProvider> _providers = new();

        public static void Register(IPlayerDataProvider provider)
            => _providers.Add(provider);

        public static IReadOnlyList<IPlayerDataProvider> GetAll()
            => _providers;
    }
}
