using Common.Bots.ActionModule;
using Common.Bots.DefinePlayerActions;
using DeepCore;
using DeepCore.IO;
using DeepCore.Log;
using DeepCore.NetClient;
using DeepCore.Protocol;
using Gate.Client;
using Gate.Data;
using Gate.Data.Protocol;
using System.ComponentModel;
using System.Threading.Tasks.Dataflow;

namespace Common.Bots.BotLogic
{
    public class Bot : Disposable, INotifyPropertyChanged, IProtocolSender
    {
        private static readonly Logger log = new LazyLogger(nameof(Bot));
        private readonly ActionBlock<Func<Task>> _actionQueue =
    new ActionBlock<Func<Task>>(func => func(), new ExecutionDataflowBlockOptions { MaxDegreeOfParallelism = 1 });
        public enum BotStatus
        {
            [Description("离线")]
            Offline,
            [Description("登录中")]
            LoggingIn,
            [Description("游戏中")]
            InGame,
        }
        private string account;
        private RoleSnap _roleSnap;
        private Gate.Data.ServerInfo? _serverAddress;
        private IBotLoginProvider _loginProvider;
        public GateClient Client { get; private set; }
        private BotStatus _botStatus;
        public event EventHandler<string>? BotPropertyChanged;

        public event EventHandler EnterGameEvent;
        public event EventHandler LeaveGameEvent;
        public int LoginDuration { get; private set; }
        public Gate.Data.ServerInfo? ServerAddress => _serverAddress;

        public BotMetrics GetMetricsSnapshot() =>
            new(MsgSendCount, SuccessCount, MsgFailureCount, CaseCount, Ping, LoginDuration);
        #region ActionList
        //TODO:行为列表的读取和替换会是多线程操作，需考虑线程安全
        private List<string> actionlist = new List<string>();
        private int currentIndex = 0;
        private int _currentLoop = 0;
        private int lastActionTime = 0;
        //默认间隔1s
        private int cfgIntervalMs = 1000;
        //默认循环一次
        private int cfgLoopNum = 1;
        private string gmCmdStr;
        #endregion
        #region 数据显示
        private int _msgsendCount;
        private int _successCount;
        private int _msgfailureCount;
        private int _ping;
        private string _roleId;
        private string _caseName;
        private int _caseCount;

        public int CaseCount
        {
            get
            {
                return _caseCount;
            }
            set
            {
                if (_caseCount != value)
                {
                    _caseCount = value;
                    OnPropertyChanged(nameof(CaseCount));
                }
            }
        }
        public int CaseFailCount
        {
            get
            {
                return CaseCount - SuccessCount;
            }
        }
        public RoleSnap roleSnap
        {
            get
            {
                return _roleSnap;
            }
            set
            {
                if (_roleSnap != value)
                {
                    _roleSnap = value;
                    OnPropertyChanged(nameof(RoleID));
                }
            }
        }
        public int MsgSendCount
        {
            get { return _msgsendCount; }
            private set { _msgsendCount = value; OnPropertyChanged(nameof(MsgSendCount)); }
        }
        public int SuccessCount
        {
            get { return _successCount; }
            private set { _successCount = value; OnPropertyChanged(nameof(CaseFailCount)); }
        }
        public int MsgFailureCount
        {
            get { return _msgfailureCount; }
            private set { _msgfailureCount = value; OnPropertyChanged(nameof(MsgFailureCount)); }
        }
        public int Ping
        {
            get
            {
                return this._ping;
            }
            private set
            {
                if (value != this._ping)
                {
                    this._ping = value;
                    OnPropertyChanged(nameof(Ping));
                }
            }

        }
        public bool IsReady => IsStart && Client?.GameSession != null;
        public string Account => account;
        public string RoleID
        {
            get
            {
                return roleSnap != null ? roleSnap.uuid : string.Empty;
            }

        }
        public string ShowStatus
        {
            get
            {
                return GetEnumDescription(Status);
            }

        }
        public string CaseName
        {
            get
            {
                return _caseName;
            }
            set
            {
                if (value != _caseName)
                {
                    _caseName = value;
                    OnPropertyChanged(nameof(CaseName));
                }
            }
        }
        public int CaseloopCount
        {
            get
            {
                return _currentLoop;
            }
            set
            {
                if (value != _currentLoop)
                {
                    _currentLoop = value;
                    OnPropertyChanged(nameof(CaseloopCount));
                }
            }
        }

        #endregion
        private int _isStart = 0; // 0 = false, 1 = true
        public bool IsStart => _isStart == 1;
        public BotStatus Status
        {
            get => _botStatus;
            set
            {
                if (_botStatus != value)
                {
                    _botStatus = value;
                    //StatusChanged?.Invoke(this, _botStatus);
                    this.OnPropertyChanged(nameof(ShowStatus));
                    log.Info($"Bot [{account}] status changed to: {GetEnumDescription(_botStatus)}");
                }
            }
        }
        private Int64 lastheartbeatTime;
        //private bool lastActionComplete = true;
        public Bot(string account, Gate.Data.ServerInfo? serverAddress, IBotLoginProvider loginProvider)
        {
            this.AsSynchronizedDisposing();
            this.account = account;
            this._serverAddress = serverAddress;
            this._loginProvider = loginProvider;
        }
        public void EnqueueBotAction(Func<Task> action)
        {
            _actionQueue.Post(action);
        }


        //开启 登录前设置
        private bool RunStart()
        {
            if (!(Interlocked.CompareExchange(ref _isStart, 1, 0) == 0))
            {
                return false;
            }

            Client = GateClientManager.Instance.CreateGateClient() as GateClient;
            if (Client != null)
            {
                Client.OnError += Client_OnError;
                Client.OnGameDisconnected += Client_OnGameDisconnected;
            }
            return true;
        }
        private void Client_OnGameDisconnected(INetClient client, DeepCore.NetClient.CloseReason reason)
        {
            log.Warn($"{account} GameDisconnected:{reason}");
            EnqueueBotAction(() =>
            {
                //设置action 不能直接调用stop可能会死锁
                this.RunStop();
                return Task.CompletedTask;
            });

        }
        private void Client_OnError(Exception exception)
        {
            //throw new NotImplementedException();
        }

        //关闭 下线后
        private void RunStop()
        {
            if (Interlocked.CompareExchange(ref _isStart, 0, 1) == 1)
            {
                // Stop the bot 数据清理

                var lastStatus = Status;
                Status = BotStatus.Offline;
                LoginDuration = 0;
                Client.Dispose();
                //触发离线事件（游戏中离线）
                if (lastStatus == BotStatus.InGame)
                {
                    this.AfterLeaveGame();
                }
            }
        }
        private volatile bool _isProcessingAction = false;

        public void UpdateOnce(int ts)
        {
            // 这里只做“一次 bot update 应做的事”，并发控制完全交给 GroupBotsManager。
            if (IsStart)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                Client?.Update(ts);
                Ping = Client?.CurrentPing ?? 0;
                sw.Stop();
                if (sw.ElapsedMilliseconds > 100)
                    log.Info($"Bot{account} Client Update elapsed time: {sw.ElapsedMilliseconds} ms");
            }

            // 只有在没有动作执行中时才入队，防止登录期间动作堆积
            if (_actionQueue.InputCount == 0 && !_isProcessingAction)
            {
                _isProcessingAction = true;
                EnqueueBotAction(async () =>
                {
                    var next = NextDoAction();
                    try
                    {
                        HeartBeat();
                        if (!string.IsNullOrEmpty(next))
                            await InvokeActionAsync(next);
                    }
                    catch (Exception ex)
                    {
                        log.Warn($"{next}执行用例失败：{ex.Message}");
                    }
                    finally
                    {
                        _isProcessingAction = false;
                    }
                });
            }
        }

        private async Task InvokeActionAsync(string next)
        {
            if (!string.IsNullOrEmpty(next))
            {
                log.Info($"Bot [{account}] is about to execute action: {next}");
                CaseCount++;
                object[] paramsArg;
                if (next == ActionConstants.GMCmd)
                {
                    paramsArg = new object[] { this, gmCmdStr };
                }
                else
                {
                    paramsArg = new object[] { this };
                }
                var result = await ActionManager.Instance.InvokeByActionNameAsync(next, paramsArg);
                if (result != null && result == true)
                {
                    SuccessCount++;
                }

                log.Info($"{account}-{next}:complete");
            }
        }
        private void HeartBeat()
        {
            if (Client == null || Client.GameSession == null || Status != BotStatus.InGame)
            {
                return;
            }
            //控制每秒发一条
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (now - lastheartbeatTime >= 1)
            {
                lastheartbeatTime = now;
                //  Send方法统计了发送消息数量和失败，不用统计心跳
                _ = Client.GameSession.RequestAsync<ClientPong>(new ClientPing());
            }

        }

        private string NextDoAction()
        {
            lock (account)
            {
                //cfgLoopNum为-1的时候会一直执行
                if (IsEnd)
                {
                    //清空
                    return string.Empty;
                }
                if (actionlist.IsNotEmpty())
                {
                    string action = actionlist[currentIndex % actionlist.Count];
                    CaseName = action;
                    currentIndex++;
                    if (currentIndex >= actionlist.Count)
                    {
                        currentIndex = 0;
                        CaseloopCount++;
                    }
                    return action;
                }
                return string.Empty;
            }
        }
        public bool IsEnd
        {
            get
            {
                return CaseloopCount >= cfgLoopNum && cfgLoopNum >= 0;
            }
        }

        public void SetActionList(List<string> actionlist, int intervalms = 1000, int loopnum = 1, string gmCmd = "")
        {
            lock (account)
            {
                this.actionlist = actionlist;
                this.cfgIntervalMs = intervalms;
                this.cfgLoopNum = loopnum;
                this.gmCmdStr = gmCmd;
                this.currentIndex = 0;
                this.CaseloopCount = 0;

            }
        }
        public virtual async Task<bool> LoginAsync()
        {
            if (!this.RunStart())
            {
                log.Error($"[{account}] RunStart failed, bot already started or client creation failed");
                return false;
            }
            Status = BotStatus.LoggingIn;
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var success = await _loginProvider.LoginAsync(this);
                Status = success ? BotStatus.InGame : BotStatus.Offline;
                if (success) AfterEnterGame();
                return success;
            }
            catch (Exception ex)
            {
                Status = BotStatus.Offline;
                log.Error($"[{account}] LoginAsync exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                return false;
            }
            finally
            {
                stopwatch.Stop();
                LoginDuration = (int)stopwatch.ElapsedMilliseconds;
                log.Info($"[{account}] Login completed. Status: {GetEnumDescription(Status)}, Duration: {LoginDuration}ms");
            }
        }

        public async Task<bool> LogOutAsync()
        {
            var success = await _loginProvider.LogoutAsync(this);
            this.RunStop();
            return success;
        }

        // 修改 Send<RSP> 方法，添加 where RSP : ISerializable 约束，确保 RSP 满足泛型约束要求
        public async Task<RSP> Send<RSP>(ISerializable req) where RSP : ISerializable
        {
            //判断是否启动状态
            if (!IsStart || Client?.GameSession == null)
            {
                log.Warn($"[{account}] Send<{typeof(RSP).Name}> failed: IsStart={IsStart}, Client={Client != null}, GameSession={Client?.GameSession != null}");
                return default!;
            }
            MsgSendCount++;

            try
            {
                var resp = await Client.GameSession.RequestAsync<RSP>(req);
                if (resp != null)
                {
                    if (resp is Response r)
                    {
                        if (!r.IsSuccess)
                        {
                            MsgFailureCount++;
                            log.Warn($"[{account}] Send<{typeof(RSP).Name}> response failed: Code={r.s2c_code}, Msg={r.s2c_msg}");
                        }
                    }
                }
                else
                {
                    log.Warn($"[{account}] Send<{typeof(RSP).Name}> returned null response");
                }
                return resp;
            }
            catch (Exception ex)
            {
                log.Error($"[{account}] Send<{typeof(RSP).Name}> exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                return default!;
            }
        }
        private void AfterEnterGame()
        {
            // 游戏中逻辑

            //触发登录成功事件
            EnterGameEvent?.Invoke(this, EventArgs.Empty);
            log.Info($"{account}:Successfully entered the game.");
        }
        private void AfterLeaveGame()
        {
            LeaveGameEvent?.Invoke(this, EventArgs.Empty);
            log.Info($"{account}:Successfully left the game.");
        }

        public string CurrentActionName
        {
            get
            {
                if (currentIndex < actionlist.Count)
                {
                    return actionlist[currentIndex];
                }
                return string.Empty;
            }
        }
        public int CurrentIndex
        {
            get
            {
                return currentIndex;
            }
        }
        public static string GetEnumDescription(BotStatus value)
        {
            return value switch
            {
                BotStatus.Offline    => "离线",
                BotStatus.LoggingIn  => "登录中",
                BotStatus.InGame     => "游戏中",
                _ => value.ToString(),
            };
        }

        protected override void Disposing()
        {
            this.RunStop();
        }
        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {

            BotPropertyChanged?.Invoke(this, propertyName);

        }
        public void RaiseBotPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
