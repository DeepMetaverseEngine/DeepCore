# 从登录追到第一次进图

先分清四个时刻。**拿到游戏服地址、连接游戏服、选角进入游戏、场景里出现主角**各有自己的成功条件。只做签到或邮件时，先走到已选角色的会话即可。

## 从纯 C# 客户端开始

1. 找项目创建 `GateClientManager` 或 `MMOClientManager` 的地方。检查 `InitAsync` 使用的配置、codec、区服列表和网络工厂。`GateClient` 构造时从 Manager 取得 codec 并创建 GATE 和 GAME 两个客户端，随后调用 `OnInitModules`。课件里的 `TinyGateClient` 是项目派生类。
2. 在派生类的 `OnInitModules` 保留需要的基类装配，再 `AddModule`。例如 `MMO.Client/MMOClient.cs` 在这里安装 `AreaModule`。功能状态跟着当前客户端和角色走，窗口只订阅和绘制。
3. 找到驱动 `GateClient.Update(intervalMS)` 的宿主。一次更新依次经过模块 BeginUpdate、任务队列、计时器、两条连接的 Update 和模块 Update。WinForms、无窗口测试和 Unity 都要确认谁在推进它。Unity 可把 Task 转成 UniTask，避免在负责更新的线程阻塞等回包。
4. 用单个测试账号走通一次请求。调机器人时让每个连接有独立的角色和模块状态，分别记录请求发出、响应、异常、超时与断开。多开面板只会增加观察者，不能验证多账号隔离。

## 逐步读 `Gate.Client/GateClient.cs`

| 时刻 | 查哪个调用 | 继续的依据 |
| --- | --- | --- |
| 选服与连接 | `MockLoginGetRolesAsync` 按 serverID 取区服，`ConnectGateAndServerAsync` 内部先 ConnectGate 再 ConnectGameServer | 查看异常及 `ClientEnterServerResponse` 的业务结果。示范方法只记录连接响应就继续拉角色，接入时显式处理失败 |
| 取角色 | `GameSession.RequestAsync<ClientGetRolesResponse>(new ClientGetRolesRequest())` | 先查响应成功，再读 `s2c_snaps`。课件截图中的 `s2c_roles` 是旧字段 |
| 空列表建角 | `MockEnterGameAsync` 用 `ClientCreateRoleRequest.c2s_name` 建角并重新取列表 | 查新列表有预期的角色。示范取第一项，产品按玩家所选 UUID 进入。测试方法会实际发请求并可能创建角色 |
| 进入游戏 | `ClientEnterGameRequest.c2s_roleUUID` → `Gate.Server/Service/Session/SessionService.cs` | Session 校验角色，创建或复用 Logic。核对 `ClientEnterGameResponse` 和当前角色 ID |
| 首次入场 | 使用库默认 MMO 流程时，另发 `ClientEnterZoneRequest`，项目有自己的模式入口时跟随该入口 | 核对内部 `RoleEnterZoneResponse`、`ClientEnterZoneNotify.s2c_ZoneUUID`、主角事件，见下节 |

## 为什么已经登录却没有主角

```text
GameSession → Logic 的 AreaModule → AreaManager 选择场景实例和分线
                                 → AreaService 加入玩家，Session 绑定 Area
客户端收到 ClientEnterZoneNotify → 创建 GateBattle → Layer.ActorAdded → OnZoneActorEntered
后续 ClientBattleAction → MMOSessionService → 已绑定的 Area
```

- **只收到入场响应。** 在 `MMO.Server/Service/Logic/Module/AreaModule.cs` 看 `client_rpc_Handle` 和 `RequestEnterZoneAsync`。前者按返回对象是否为空决定外层结果。内部可能返回带失败码的非空对象。查内部结果、上次记录或默认场景、实例分配与服务端建区。
- **已收到进区通知，缺少主角。** 查 `MMO.Client/Modules/AreaModule.cs` 中 `Area_OnClientEnterZoneNotify`、`Area_OnClientBattleEvent`、`Layer_ActorAdded`。延迟释放模式下新事件优先交给 `NextBattle`，主角出现后才切换当前战斗。确认正在更新正确的客户端。
- **新宿主没有战斗实例。** 核对项目覆写。`MMO.Server/MMOServerManager.cs` 的默认 `BattleManager.CreateZoneNode` 返回 null，`MMO.Client/MMOClientManager.cs` 的 `BattleManager.CreateBattle` 默认向 `GateBattle` 传空工厂。将已有 Host/Slave 工厂接到项目扩展点，参见[库提供的进图流程](../../deepcore-fullstack/references/services-and-orm.md#选角后进入多人场景)。
- **主角事件已到，画面仍为空。** 对照 Layer 对象、相机与模型绑定，转[Unity 首帧](editor-unity.md)。同场同步还要检查两个角色的实例 UUID、可见性和移动反馈。

## 一次操作为什么刷新了两次

请求的响应说明这次操作的结果。通知能让别的观察者或未主动请求的客户端得知变化。两者都携带同一快照时，由一个状态对象按业务版本归并。

| 订阅方式 | 注册与退出 |
| --- | --- |
| `GameSession.Listen<T>(handler)` | 适合有明确起止时间的订阅。保存返回的 `IPushHandler`，结束时调用 `Clear()` |
| 模块方法加 `[NotifyHandler]` | 在 `GateClientModule` 构造时经 `NotifyInvoker.Regist` 扫描。使用单参数、返回 void 的实例方法。模块释放时清理注册。实现见 `DeepCore/NetClient/ClientHandler.cs` |

**练习**　对照[真实会话适配器](../../deepcore-fullstack/references/seven-day-sign-in/GateBridge/GateSignInSession.cs)和[客户端状态](../../deepcore-fullstack/references/seven-day-sign-in/Client/SignInClient.cs)。让同一版本的通知先于响应到达，预期只刷新一次。再关闭面板、换角色、重新查询，确认旧订阅没有影响新角色。回环样例可以验证编解码与归并逻辑，真实登录和网络重连需另用项目连接验证。
