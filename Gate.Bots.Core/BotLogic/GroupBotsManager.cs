using DeepCore.Log;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;
using Common.Bots.ActionModule;
using static Common.Bots.BotLogic.Bot;
using Common.Bots.Core;

namespace Common.Bots.BotLogic
{
    public class GroupBotsManager
    {
        private static readonly Logger log = new LazyLogger(nameof(Bot));
        private const int FrameIntervalMs = 30;
        private const int SchedulerTickMs = 5;
        private static readonly int WorkerCount = Math.Max(4, Environment.ProcessorCount * 2);
        private const int SummaryLogIntervalMs = 5000;
        private const int ScheduledDelayWarnMs = 3000;
        private const int UpdateCostWarnMs = 1000;
        private const int QueuedWaitWarnMs = 3000;

        // 调度状态只归 manager 持有，避免 bot 自己参与线程竞争。
        private sealed class BotScheduleState
        {
            // 下一次允许被重新调度的时间点。
            public DateTime NextRunAtUtc;
            // 已经进入就绪队列，避免重复入队。
            public bool Queued;
            // 正在某个 worker 上执行，避免同一个 bot 并发更新。
            public bool Running;
            // 最近一次入队时间。
            public DateTime LastQueuedAtUtc;
            // 最近一次被 worker 取出的时间。
            public DateTime LastDequeuedAtUtc;
            // 最近一次执行完成时间。
            public DateTime LastFinishedAtUtc;
            // 最近一次实际开始执行时，相对计划时间的延迟。
            public int LastScheduledDelayMs;
            // 最近一次单步更新耗时。
            public int LastUpdateCostMs;
        }

        private sealed class WorkerRuntimeState
        {
            public long ProcessedCount;
            public DateTime LastDequeuedAtUtc;
            public DateTime LastFinishedAtUtc;
            public string? CurrentAccount;
            public string? LastAccount;
            public bool Running;
            public int LastUpdateCostMs;
            public int LastScheduledDelayMs;
            public string? LastError;
        }

        /// <summary>
        /// 应用层可在程序启动时设置此工厂，覆盖默认的 DefaultBotLoginProvider。
        /// 例如 DP.Client.Bots 在 Program.cs 中注入 DPClientLoginProvider。
        /// </summary>
        public static Func<IBotLoginProvider>? LoginProviderFactory { get; set; }
        public BotsLeftShowInfo? LeftShowInfo { get; private set; }
        private CancellationTokenSource? _cts;
        private Task? _updateTask;
        private Task? _schedulerTask;
        private List<Task> _workerTasks = new();
        private Channel<Bot>? _readyQueue;
        private readonly object _scheduleLock = new();
        private readonly Dictionary<Bot, BotScheduleState> _scheduleStates = new();
        private readonly object _workerStateLock = new();
        private WorkerRuntimeState[]? _workerStates;
        private int _queuedBotCount;
        private int _busyWorkerCount;
        private DateTime _lastSummaryLogAtUtc = DateTime.MinValue;
        private int _lastSnapshotCount = -1;
        private List<Bot> _botsSnapshot = new();

        private List<Bot> GetBotsSnapshot()
        {
            var allItems = bots.AllItems;
            if (allItems.Count != _lastSnapshotCount)
            {
                _botsSnapshot = allItems.ToList();
                _lastSnapshotCount = allItems.Count;
            }
            return _botsSnapshot;
        }

        public PagedBindingList<Bot> bots { get; private set; } = new PagedBindingList<Bot>([], 25);
        public TestScenario? settings;
        public event EventHandler<string>? BotPropertyChanged;
        //用例执行按钮是否开启
        private bool _execBtnStart;
        public bool ExecBtnStart
        {
            get
            {
                return _execBtnStart;
            }
            set
            {
                _execBtnStart = value;
                if (LeftShowInfo != null)
                {
                    LeftShowInfo.ExecButtonText = value ? "停止" : "执行";
                }
            }
        }
        public void StartLogin(string accountPrefix, int botCount,
                               Gate.Data.ServerInfo? serverAddress = null,
                               IBotLoginProvider? loginProvider = null)
        {
            if (string.IsNullOrEmpty(accountPrefix.Trim()) || botCount < 0)
                return;

            var provider = loginProvider ?? LoginProviderFactory?.Invoke() ?? new DefaultBotLoginProvider();

            LeftShowInfo = new BotsLeftShowInfo
            {
                AccountPrefix = accountPrefix,
                BotCount = botCount
            };
            var pad = botCount.ToString().Length;
            for (int i = 1; i <= botCount; i++)
            {
                var botAccount = botCount == 1 ? accountPrefix : $"{accountPrefix}{i.ToString().PadLeft(pad, '0')}";
                var bot = BotFactory.Instance.CreateBot(botAccount, serverAddress, provider);
                bot.EnterGameEvent += OnBotEnterGame;
                bot.LeaveGameEvent += OnBotLeaveGame;
                bot.BotPropertyChanged += OnBotPropertyChanged;
                //初始化 设置登录
                bot.SetActionList(["登录"]);
                bots.AddToAll(bot);
            }
            StartBotLoop();
        }

        private void OnBotPropertyChanged(object? sender, string e)
        {
            BotPropertyChanged?.Invoke(sender, e);
        }

        private void OnBotLeaveGame(object? sender, EventArgs e)
        {
            if (LeftShowInfo == null) return;

            LeftShowInfo.DecrementOnlineCount();

        }

        private void OnBotEnterGame(object? sender, EventArgs e)
        {
            if (LeftShowInfo == null) return;

            LeftShowInfo.IncrementOnlineCount();
        }
        public void StartBotLoop()
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                return;
            }

            _cts = new CancellationTokenSource();
            _queuedBotCount = 0;
            _busyWorkerCount = 0;
            _lastSummaryLogAtUtc = DateTime.MinValue;
            _workerStates = Enumerable.Range(0, WorkerCount).Select(_ => new WorkerRuntimeState()).ToArray();
            // 单写多读的 ready queue：调度线程负责投递，worker 负责消费。
            _readyQueue = Channel.CreateUnbounded<Bot>(new UnboundedChannelOptions
            {
                SingleWriter = true,
                SingleReader = false,
                AllowSynchronousContinuations = false
            });
            // 1 个调度器 + 固定数量 worker，替代“每个 bot 自己抢线程”。
            _schedulerTask = Task.Run(() => SchedulerLoopAsync(_cts.Token), _cts.Token);
            _workerTasks = Enumerable.Range(0, WorkerCount)
                .Select(i => Task.Run(() => WorkerLoopAsync(i, _cts.Token), _cts.Token))
                .ToList();
            _updateTask = Task.WhenAll(_workerTasks.Append(_schedulerTask));
        }

        public void StopBotLoop()
        {
            var cts = _cts;
            if (cts == null)
            {
                return;
            }

            _cts = null;
            cts.Cancel();
            _readyQueue?.Writer.TryComplete();
            try
            {
                _updateTask?.Wait();
            }
            catch (AggregateException ex) when (ex.InnerExceptions.All(e => e is TaskCanceledException || e is OperationCanceledException))
            {
            }
            finally
            {
                cts.Dispose();
                _schedulerTask = null;
                _workerTasks.Clear();
                _updateTask = null;
                _readyQueue = null;
                _queuedBotCount = 0;
                _busyWorkerCount = 0;
                lock (_workerStateLock)
                {
                    _workerStates = null;
                }
                lock (_scheduleLock)
                {
                    _scheduleStates.Clear();
                }
            }
        }

        public void StartAllBotUpdates(TestScenario scenario)
        {
            this.settings = scenario;
            var subActions = BotActionManager.Instance.GetSubActions(scenario.ActionName);
            if (subActions.Count == 0)
                subActions.Add(scenario.ActionName);

            foreach (var bot in bots.AllItems)
                bot.SetActionList(subActions, scenario.IntervalMs, scenario.LoopCount, scenario.GmCmd);

            this.ExecBtnStart = true;
        }
        public void StopAllBotUpdates()
        {
            ExecBtnStart = false;
            //用例清除
            foreach (var bot in bots.AllItems)
            {
                //设置用例
                bot.SetActionList(new List<string> { });
            }
            //execBtnStart = false;
            ////TODO:清除用例
            //if (LeftShowInfo != null)
            //{

            //    LeftShowInfo.ExecButtonText = "执行";
            //}


        }

        private async Task SchedulerLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                var startedAt = DateTime.UtcNow;
                var snapshot = GetBotsSnapshot();
                int notEndedCount = 0;
                lock (_scheduleLock)
                {
                    var liveBots = snapshot.ToHashSet();
                    foreach (var staleBot in _scheduleStates.Keys.Where(bot => !liveBots.Contains(bot)).ToList())
                    {
                        if (_scheduleStates.TryGetValue(staleBot, out var staleState) && staleState.Queued)
                        {
                            Interlocked.Decrement(ref _queuedBotCount);
                        }
                        _scheduleStates.Remove(staleBot);
                    }

                    foreach (var bot in snapshot)
                    {
                        if (!_scheduleStates.TryGetValue(bot, out var state))
                        {
                            state = new BotScheduleState
                            {
                                NextRunAtUtc = startedAt
                            };
                            _scheduleStates.Add(bot, state);
                        }

                        if (ExecBtnStart && !bot.IsEnd)
                        {
                            notEndedCount++;
                        }

                        if (state.Queued || state.Running || state.NextRunAtUtc > startedAt)
                        {
                            continue;
                        }

                        // 只有“到时间、未入队、未运行”的 bot 才会进入 ready queue。
                        state.Queued = true;
                        state.LastQueuedAtUtc = startedAt;
                        if (_readyQueue?.Writer.TryWrite(bot) != true)
                        {
                            state.Queued = false;
                        }
                        else
                        {
                            Interlocked.Increment(ref _queuedBotCount);
                        }
                    }
                }

                ExecBtnStart = ExecBtnStart ? notEndedCount > 0 : ExecBtnStart;
                TryLogSchedulerSummary(snapshot, startedAt);

                var elapsed = (int)(DateTime.UtcNow - startedAt).TotalMilliseconds;
                var delay = SchedulerTickMs - elapsed;
                if (delay > 0)
                {
                    await Task.Delay(delay, token);
                }
                else
                {
                    // 即使本轮扫描偏慢，也至少让出一次调度，避免空转占满 CPU。
                    await Task.Delay(1, token);
                }
            }
        }

        private async Task WorkerLoopAsync(int workerId, CancellationToken token)
        {
            var reader = _readyQueue!.Reader;
            log.Info($"BotScheduler worker started: workerId={workerId}");
            try
            {
                while (await reader.WaitToReadAsync(token))
                {
                    while (reader.TryRead(out var bot))
                    {
                        BotScheduleState? state;
                        lock (_scheduleLock)
                        {
                            if (!_scheduleStates.TryGetValue(bot, out state))
                            {
                                continue;
                            }

                            if (!state.Queued)
                            {
                                continue;
                            }

                            Interlocked.Decrement(ref _queuedBotCount);
                            state.Queued = false;
                            if (state.Running)
                            {
                                continue;
                            }

                            // worker 拿到 bot 后立刻标记为运行中，后续只能等本次执行结束再调度。
                            var dequeuedAt = DateTime.UtcNow;
                            state.LastDequeuedAtUtc = dequeuedAt;
                            state.LastScheduledDelayMs = Math.Max(0, (int)(dequeuedAt - state.NextRunAtUtc).TotalMilliseconds);
                            state.Running = true;
                            Interlocked.Increment(ref _busyWorkerCount);
                        }

                        lock (_workerStateLock)
                        {
                            var workerState = _workerStates?[workerId];
                            if (workerState != null)
                            {
                                workerState.Running = true;
                                workerState.CurrentAccount = bot.Account;
                                workerState.LastAccount = bot.Account;
                                workerState.LastDequeuedAtUtc = DateTime.UtcNow;
                                workerState.LastScheduledDelayMs = state?.LastScheduledDelayMs ?? 0;
                            }
                        }

                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        try
                        {
                            bot.UpdateOnce(FrameIntervalMs);
                        }
                        catch (Exception ex)
                        {
                            lock (_workerStateLock)
                            {
                                var workerState = _workerStates?[workerId];
                                if (workerState != null)
                                {
                                    workerState.LastError = ex.Message;
                                }
                            }
                            log.Error($"Bot worker {workerId} update failed for {bot.Account}: {ex.Message}", ex);
                        }
                        finally
                        {
                            sw.Stop();
                            lock (_scheduleLock)
                            {
                                if (_scheduleStates.TryGetValue(bot, out state))
                                {
                                    state.Running = false;
                                    state.LastFinishedAtUtc = DateTime.UtcNow;
                                    state.LastUpdateCostMs = (int)sw.ElapsedMilliseconds;
                                    state.NextRunAtUtc = DateTime.UtcNow + GetNextRunDelay(bot);
                                }
                            }
                            Interlocked.Decrement(ref _busyWorkerCount);
                            lock (_workerStateLock)
                            {
                                var workerState = _workerStates?[workerId];
                                if (workerState != null)
                                {
                                    workerState.Running = false;
                                    workerState.ProcessedCount++;
                                    workerState.LastFinishedAtUtc = DateTime.UtcNow;
                                    workerState.LastUpdateCostMs = (int)sw.ElapsedMilliseconds;
                                    workerState.CurrentAccount = null;
                                }
                            }
                            TryLogSlowBot(bot, state);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                log.Info($"BotScheduler worker stopped: workerId={workerId}");
            }
        }

        private static TimeSpan GetNextRunDelay(Bot bot)
        {
            // 用更短的调度间隔提高登录阶段的推进速度；在线 bot 保持常规帧率；
            // 其余状态降频，避免占用 worker。
            return bot.Status switch
            {
                BotStatus.LoggingIn => TimeSpan.FromMilliseconds(10),
                BotStatus.InGame => TimeSpan.FromMilliseconds(FrameIntervalMs),
                _ => TimeSpan.FromMilliseconds(100),
            };
        }

        private void TryLogSchedulerSummary(List<Bot> snapshot, DateTime nowUtc)
        {
            if ((nowUtc - _lastSummaryLogAtUtc).TotalMilliseconds < SummaryLogIntervalMs)
            {
                return;
            }

            List<string> delayedLoggingIn;
            List<string> queuedLoggingIn;
            List<string> busyWorkerTop;
            int maxScheduledDelay;
            int maxUpdateCost;
            int maxQueuedWait;
            int recentWorkerCount;
            int loggingInCount = 0;
            int inGameCount = 0;
            int offlineCount = 0;

            lock (_scheduleLock)
            {
                _lastSummaryLogAtUtc = nowUtc;
                delayedLoggingIn = _scheduleStates
                    .Where(kv => kv.Key.Status == BotStatus.LoggingIn)
                    .OrderByDescending(kv => kv.Value.LastScheduledDelayMs)
                    .Take(3)
                    .Select(kv =>
                    {
                        var state = kv.Value;
                        return $"{kv.Key.Account}(delay={state.LastScheduledDelayMs}ms,cost={state.LastUpdateCostMs}ms,queued={state.Queued},running={state.Running})";
                    })
                    .ToList();
                queuedLoggingIn = _scheduleStates
                    .Where(kv => kv.Key.Status == BotStatus.LoggingIn && kv.Value.Queued && !kv.Value.Running)
                    .OrderByDescending(kv => (nowUtc - kv.Value.LastQueuedAtUtc).TotalMilliseconds)
                    .Take(3)
                    .Select(kv =>
                    {
                        var waitMs = Math.Max(0, (int)(nowUtc - kv.Value.LastQueuedAtUtc).TotalMilliseconds);
                        return $"{kv.Key.Account}(queuedWait={waitMs}ms,lastDelay={kv.Value.LastScheduledDelayMs}ms,lastCost={kv.Value.LastUpdateCostMs}ms)";
                    })
                    .ToList();
                maxScheduledDelay = _scheduleStates.Count > 0 ? _scheduleStates.Values.Max(s => s.LastScheduledDelayMs) : 0;
                maxUpdateCost = _scheduleStates.Count > 0 ? _scheduleStates.Values.Max(s => s.LastUpdateCostMs) : 0;
                maxQueuedWait = _scheduleStates.Count > 0
                    ? _scheduleStates.Values
                        .Where(s => s.Queued && !s.Running && s.LastQueuedAtUtc != DateTime.MinValue)
                        .Select(s => Math.Max(0, (int)(nowUtc - s.LastQueuedAtUtc).TotalMilliseconds))
                        .DefaultIfEmpty(0)
                        .Max()
                    : 0;
            }

            lock (_workerStateLock)
            {
                var workerStates = _workerStates ?? Array.Empty<WorkerRuntimeState>();
                recentWorkerCount = workerStates.Count(w =>
                    w.Running || (w.LastFinishedAtUtc != DateTime.MinValue && (nowUtc - w.LastFinishedAtUtc).TotalMilliseconds <= SummaryLogIntervalMs));
                busyWorkerTop = workerStates
                    .Select((w, idx) => new { WorkerId = idx, State = w })
                    .Where(x => x.State.Running || x.State.LastFinishedAtUtc != DateTime.MinValue)
                    .OrderByDescending(x => x.State.Running)
                    .ThenByDescending(x => x.State.LastFinishedAtUtc)
                    .Take(3)
                        .Select(x =>
                    {
                        var runMs = x.State.Running
                            ? Math.Max(0, (int)(nowUtc - x.State.LastDequeuedAtUtc).TotalMilliseconds)
                            : 0;
                        return $"w{x.WorkerId}(running={x.State.Running},account={x.State.CurrentAccount ?? x.State.LastAccount ?? "-"},runMs={runMs},processed={x.State.ProcessedCount},lastCost={x.State.LastUpdateCostMs}ms,lastErr={x.State.LastError ?? "-"})";
                    })
                    .ToList();
            }

            foreach (var bot in snapshot)
            {
                switch (bot.Status)
                {
                    case BotStatus.LoggingIn:
                        loggingInCount++;
                        break;
                    case BotStatus.InGame:
                        inGameCount++;
                        break;
                    default:
                        offlineCount++;
                        break;
                }
            }

            var summary =
                $"BotScheduler summary: total={snapshot.Count}, loggingIn={loggingInCount}, inGame={inGameCount}, offline={offlineCount}, " +
                $"queue={Math.Max(0, Volatile.Read(ref _queuedBotCount))}, busyWorkers={Math.Max(0, Volatile.Read(ref _busyWorkerCount))}/{WorkerCount}, " +
                $"recentWorkers={recentWorkerCount}/{WorkerCount}, maxDelay={maxScheduledDelay}ms, maxQueuedWait={maxQueuedWait}ms, maxCost={maxUpdateCost}ms, " +
                $"queuedTop=[{string.Join(", ", queuedLoggingIn)}], delayedTop=[{string.Join(", ", delayedLoggingIn)}], workerTop=[{string.Join(", ", busyWorkerTop)}]";

            if (maxQueuedWait >= QueuedWaitWarnMs)
            {
                log.Warn(summary);
            }
            else
            {
                log.Info(summary);
            }
        }

        private void TryLogSlowBot(Bot bot, BotScheduleState? state)
        {
            if (state == null)
            {
                return;
            }

            if (state.LastScheduledDelayMs >= ScheduledDelayWarnMs || state.LastUpdateCostMs >= UpdateCostWarnMs)
            {
                log.Warn(
                    $"BotScheduler slow: account={bot.Account}, status={bot.Status}, delay={state.LastScheduledDelayMs}ms, " +
                    $"cost={state.LastUpdateCostMs}ms, queuedAt={state.LastQueuedAtUtc:HH:mm:ss.fff}, dequeuedAt={state.LastDequeuedAtUtc:HH:mm:ss.fff}, " +
                    $"finishedAt={state.LastFinishedAtUtc:HH:mm:ss.fff}, queue={Math.Max(0, Volatile.Read(ref _queuedBotCount))}, " +
                    $"busyWorkers={Math.Max(0, Volatile.Read(ref _busyWorkerCount))}/{WorkerCount}");
            }

        }

    }
}
