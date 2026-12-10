# 七日签到的实现与回读

把这个目录复制到可写位置，配上 DeepCore 就能运行。你将得到两个独立客户端、一组真实的 RPC 处理器、双端生成的 codec 和写入 Redis 的 ORM 映射。测试宿主在进程内绑定账号并传输二进制消息。正式工程用自己的登录入口、Session 和玩家服务承接这三个位置。

## 先跑一遍

需要 .NET 10 SDK、完整 DeepCore 源码和一个可访问的测试 Redis。DeepCore 源码根目录内应有 `DeepCore/`、`DeepCrystal/`、`DeepFrozen.RPC/`、`DeepFrozen.Redis/`、`DeepTools.CodeGen/` 等工程。在 **`seven-day-sign-in` 根目录**打开 PowerShell。以下以已经监听本机 6380 端口的 Redis 为例，地址和数据库按自己的配置填写。

```powershell
$env:DeepCoreRoot = (Resolve-Path 'D:/SDK/DeepCore').Path
$env:SIGNIN_SAMPLE_REDIS = '127.0.0.1:6380;db=0'
dotnet run --project CodeGen
dotnet build Demo
$runId = [guid]::NewGuid().ToString()
dotnet run --no-build --project Demo -- exercise $runId
dotnet run --no-build --project Demo -- readback $runId
```

最后两条命令是两个进程。整套演练使用新的 run ID，回读复用刚才的 ID 和 Redis。默认配置下，`exercise` 应看到 A 补领第 3、4 天，积分从 30 变成 100，只触发一次通知和一次界面刷新。A 重登仍是 100，B 保持 30。角色 C 登录八个不同日期，最终只领七份，积分 280。`readback` 应打印：

```text
STORE A: unlocked=4, claimed=4, coins=100
STORE B: unlocked=4, claimed=2, coins=30
```

## 顺着一次领取读代码

| 环节 | 代码入口 | 应观察到什么 |
| --- | --- | --- |
| 定协议 | [Contracts/Messages.cs](Contracts/Messages.cs) | 查询和领取请求均无业务字段。账号由会话确定，客户端不能提交日期、待领天数或积分。查询结果、领取结果和通知携带同一种进度快照。 |
| 定存储与规则 | [签到记录](Contracts/SignInRecord.cs) · [七日奖励配置](Data/seven-days.json) | 活动和账号共同确定记录键。记录保存上次计数日、已解锁天数、已领天数、活动积分及快照版本。奖励数组的第一个元素对应第 1 天。 |
| 生成 | [CodeGen/Program.cs](CodeGen/Program.cs) | 编译契约后，分别生成 Client 和 Server 的消息代码，并在 Server 生成 `SignInRecordMapping`。手写协议或存储字段变动后，先重新生成再构建宿主。生成器会重建样例两端的 `generated_*` 目录。 |
| 客户端发送 | [Client/SignInClient.cs](Client/SignInClient.cs) | `ClaimAsync` 通过已绑定的 Session 发送 `ClaimRewards`。只有成功且 `Granted` 为真才产生新的奖励。 |
| 服务端处理 | [Server/SignInModule.cs](Server/SignInModule.cs) | `[RpcHandler] ClaimAsync` 用服务端业务日期补记一次登录，再按 `[已领天数, 已解锁天数)` 遍历奖励数组。积分与进度使用同一映射，一次等待 `FlushAsync()` 后才发通知、返回成功。重复请求返回当前快照和 `Granted=false`。 |
| 收到通知并回显 | [进程内 Session](Demo/LoopbackSession.cs) · [客户端状态更新](Client/SignInClient.cs) | 请求和回包经两端 codec 编解码。宿主用框架的 `RpcServiceInvoker` 按 route 调用处理器。通知也经过编解码。客户端将响应和通知交给同一个 `Apply`，已处理的版本只刷新一次，过期的快照被丢弃。 |
| 重登与验收 | [Demo/Program.cs](Demo/Program.cs) | 订阅通知与状态事件，记录界面刷新次数，退订后关闭会话并新建客户端。核对不同账号、跳过一个自然日、重复领取、并发领取和七天上限。另起的 `readback` 进程只读相同业务键，不会补记登录。 |

## 移到自己的工程

1. **先决定资格在哪个时点获得。** 样例用可控业务日期代替等待七天，在每次模拟登录时主动查询。正式项目若约定“登录即解锁”，应在服务端的进入账号或角色事件调用同一计数逻辑，查询和领取也可补记。业务日按服务器配置的时区和切日点计算。若活动按赛季重开，将赛季写入业务键，切换时重建客户端的活动状态。
2. **让一个服务拥有一个账号的活动记录。** 样例宿主按账号复用 `SignInModule`，同一所有者的操作串行执行。使用玩家 LogicService 时，从已认证的账号或角色和活动 ID 构造键，在服务的模块装配处创建处理器。可用 `Provider.RegistInvoker(feature)` 登记样例对象的 `[RpcHandler]`，或将处理器方法放进会自动登记的 `IServiceModule`。键仍由服务决定。多个节点能同时写同一键时，需要在服务寻址或存储条件提交处落实单写者或冲突处理。
3. **接入真实会话。** 用项目分配的消息号和既有业务路由约定替换样例编号，安装生成的双端 codec。客户端实现 `ISignInSession`，把 `RequestAsync<T>` 转给已认证连接，把收到的 `ProgressChanged` 交给 `ProgressReceived`。使用 Gate 的客户端可在 `GateClientModule` 的 `[NotifyHandler]` 中做这步转发。服务端将 `feature.Changed` 转发给所属玩家的 Session，模块释放或会话更换时解除旧订阅。重新连接时主动查询，即使错过了通知也能恢复。
4. **接入已有奖励系统。** 例中的活动积分由签到自己拥有，因此可以和进度一起写入同一条记录。项目若把奖励发到已有钱包或背包，把相应映射与签到进度加入同一受支持的保存事务。奖励归远端服务时，为每次领取使用稳定的业务标识，由奖励服务去重并记录结果，签到服务在重试时据此完成进度推进。
5. **显示状态。** 面板打开时订阅客户端的 `StateChanged`，用已有 `State` 绘制，首次载入或重连时查询。第 `n` 格在 `n <= ClaimedDays` 时已领，在 `ClaimedDays < n <= UnlockedDays` 时可领。点击可领格调用 `ClaimAsync()`。关闭面板时解除视图订阅，退出登录时释放旧的 `SignInClient`。参考[客户端与联调](../client-and-verification.md)。

### 使用 Gate 的两个装配点

[GateSignInSession.cs](GateBridge/GateSignInSession.cs) 是可编译的 Gate 客户端适配器。完成前面的代码生成后，可用 `dotnet build GateBridge` 单独编译。在项目的 `GateClient.OnInitModules` 里调用 `AddModule(new GateSignInSession(this))`。角色进入成功时用此适配器构造 `SignInClient` 并调用 `QueryAsync()`，退出角色时释放这个客户端状态对象。

以下代码放在项目现有的玩家服务中。`activityKey` 是该服按活动周期和当前角色组装的存储键，`rewards` 和 `serverBusinessDate` 来自项目配置及服务端时钟。

```csharp
var feature = new SignInModule(activityKey, rewards, serverBusinessDate);
Provider.RegistInvoker(feature);
feature.Changed += SendProgress;

void SendProgress(ProgressChanged message) => Session?.Invoke(message);
```

将 `feature` 和通知处理函数保存在服务上，释放时用同一个处理函数退订。使用玩家服务已有的 Session 路由，在项目 codec 中包含这些消息与依赖类型，并按项目约定标记角色逻辑协议。收到查询、领取和通知后，再用真实连接验证登录、掉线重连和当前用户的界面回显。

### 换成早上五点切日

如果项目约定 UTC+8 的 05:00 开始新的一天，改创建服务端 Module 时传入的函数即可。先转成运营时区的本地时间，再减去五小时取日期。

```csharp
static DateOnly BusinessDay(DateTimeOffset now)
{
    var localTime = now.ToOffset(TimeSpan.FromHours(8));
    return DateOnly.FromDateTime(localTime.AddHours(-5).DateTime);
}
```

把 `() => BusinessDay(serverClock.GetUtcNow())` 传给 `SignInModule`，测试时推进可控时钟。在同一个本地自然日，04:59 领取第 1 天，05:00 可领第 2 天，23:00 重开仍为 2 天。客户端继续显示服务端的快照。若改的是七日奖励数值，则改 [seven-days.json](Data/seven-days.json) 并同步更新演练与回读中的预期积分。
