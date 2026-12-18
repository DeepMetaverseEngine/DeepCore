using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Common.Bots.BotLogic
{
    /// <summary>
    /// 压测编排入口。可在 WinForms 中使用，也可在无 UI 的控制台中使用（headless）。
    /// </summary>
    public class StressTestEngine
    {
        private readonly GroupBotsManager _manager;
        private readonly TestScenario _scenario;
        private readonly List<IMetricsExporter> _exporters = new();

        public event Action<StressTestStats>? OnProgress;
        public event Action<StressTestStats>? OnCompleted;

        public StressTestEngine(TestScenario scenario, Gate.Data.ServerInfo? serverAddress,
                                IBotLoginProvider? loginProvider = null)
        {
            _scenario = scenario;
            _manager = new GroupBotsManager();
            _manager.StartLogin(scenario.AccountPrefix, scenario.BotCount,
                                serverAddress, loginProvider);
        }

        public void AddExporter(IMetricsExporter exporter) => _exporters.Add(exporter);

        public async Task RunAsync(CancellationToken ct = default)
        {
            _manager.StartAllBotUpdates(_scenario);

            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(1000, ct).ConfigureAwait(false);
                var stats = CollectStats();
                OnProgress?.Invoke(stats);
                foreach (var e in _exporters) e.Export(stats);

                if (_manager.bots.AllItems.All(b => b.IsEnd))
                {
                    OnCompleted?.Invoke(CollectStats());
                    break;
                }
            }
        }

        public void Stop() => _manager.StopAllBotUpdates();

        private StressTestStats CollectStats() => new(
            OnlineCount:  _manager.LeftShowInfo?.OnlineCount ?? 0,
            TotalSent:    _manager.bots.AllItems.Sum(b => b.MsgSendCount),
            TotalSuccess: _manager.bots.AllItems.Sum(b => b.SuccessCount),
            TotalFailed:  _manager.bots.AllItems.Sum(b => b.MsgFailureCount)
        );
    }
}
