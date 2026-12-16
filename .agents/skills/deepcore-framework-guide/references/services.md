# 从 SamplePing 追到角色位置

课件让客户端定时发送 `SamplePing`，通过角色逻辑查询当前位置。这个例子能同时解释三件事。客户端向自己的角色发请求，角色服务向场景服务查数据，另一个计时器可独立推送 `SampleNotify`。

**先划清示范边界。** `Gate.Data/Sample/SampleORM.cs` 提供 `SamplePing`、`SamplePong` 和 `SampleNotify`。内层位置查询在 MMO 库中已有实现。外层 `rpc_PingAsync` 需要游戏装配。以 Rogue 为例，`Rogue.Service.Logic.csproj` 排除了 `Modules/SampleModule.cs`，`RogueLogicService` 里的构造语句也已注释。别用这条示例消息判断线上服务是否可达。检查实际连接用项目已经注册的只读请求。

## 先分清 Node、Service 和 Module

| 名称 | 它决定什么 | 从哪里看 |
| --- | --- | --- |
| Node | 哪个宿主承载一组实例。课件按进程画节点，单进程也能装配服务 | `DeepFrozen.RPC/RPC.Remote/ServiceNode/RpcServiceNode.cs`。单进程可查 `InAppRpcAppFactory` |
| NameServer 和服务地址 | 谁登记了哪个地址，调用者能发现哪个实例 | `DeepFrozen.RPC/RPC.Remote/NameServer/RpcNameServer.cs`、`RemoteAddress`。核对 ServiceName、ServiceType、ServiceNode |
| Service | 谁能独立寻址、持有哪些状态、用什么执行策略 | `DeepCrystal/RPC/Service.cs` 的抽象类 `IService`，以及游戏的派生类 |
| Module | 同一服务内怎样组织一项功能和它的处理器 | `DeepCrystal/RPC/ServiceModule.cs` 的构造函数调用 `Service.RegistModule(this)`。先查是否真正构造，再查 `[RpcHandler]` |

例如同一账号的连接归 Session，当前角色的进度归 Logic，分线归 AreaManager，具体实体位置归该 Area 中的场景。排行、聊天等公共服务按项目选择地址和分片方式。服务发现解决找地址的问题，多实例还需核对节点选择和同一业务键是否仍路由到同一所有者。

### 注册、启动和停止

1. 宿主登记服务类型并决定哪些实例常驻。课件以 XML 举例。库中 `MMO.Server/Service/Launcher/MMOLauncherService.cs` 的 `OnStartAsync` 通过 `Provider.CreateAsync` 创建 AreaManager、Area、Gate 和 Connect。另一类是按用户动态创建的实例，见 `Gate.Server/Service/Session/ConnectServer.cs` 的 `CreateSessionServiceAsync` 与 `SessionService.CreateLogicServiceAsync`。
2. `IServiceStart.StartAsync` 依次调用服务 OnStart、模块 OnStart、服务 OnStarted、模块 OnStarted，方法名均以 `Async` 结尾。停止时按服务 OnStop、模块 OnStop、服务 OnStopped、模块 OnStopped 执行。把需要存储和代理的收尾工作安排在这些依赖还可用时。检查初始化异常日志并实际调用一次，单看 `IsStarted` 不足以证明模块就绪。
3. 课件以“像单线程一样写”描述封装效果。`IService.Properties.IsConcurrent` 默认 true，`Gate.Server/Service/Logic/LogicService.cs` 覆写为 false。查具体实例的调度策略。跨服务读写、等待异步结果后条件变化、重登出现新实例，都需要靠业务校验和可重复处理的操作标识保护。

## 跟一条请求走到场景线程

```text
GameSession 请求 SamplePing
  → ConnectServer 按消息号解码路由 → Session 转给角色 Logic
  → 游戏示范模块 rpc_PingAsync
  → AreaManager 根据 roleUUID 找当前实例 → 对应 AreaService
  → AreaZoneNode 在场景内取坐标 → AreaManager 补场景与分线 → Logic 组装 SamplePong
```

| 观察点 | 输入与输出 | 故障如何区分 |
| --- | --- | --- |
| `ConnectServer.ViewSession.Session_OnReceivedBinary` | 通过 route 找 codec。会话请求 `ISessionProtocol` 交给会话代理，普通角色请求继续追 `SessionService.call_connect_OnReceivedBinaryImmediately` | route 未登记先查[消息生成](data.md)。已路由但没有接收者，再看当前角色和处理器是否装配 |
| Logic 的 AreaModule | `MMO.Server/Service/Logic/Module/AreaModule.cs` 在启动时通过 `Provider.GetAsync` 取得 AreaManager 代理 | 看实际返回的代理地址与节点。项目地址约定可从 `MMOServerManager.MMOServerName.GetAreaManagerService` 找到 |
| `MMO.Server/Service/Area/AreaManager.cs` | `logic_rpc_Handle(GetRolePositionRequest)` 查角色和 zone。转发到 `zone.area.service`，为回复补 `line`、`zoneId` 和 `zoneUUID` | 无角色返回 `CODE_ROLE_NOT_EXIST`，角色无场景返回 `CODE_ZONE_NOT_EXIST`。查当前实例 UUID，模板 ID 可被多条分线共用 |
| 同目录的 `AreaService.cs`、`AreaZoneNode.cs` | `area_manager_rpc_GetRolePosition` 查 players，`DoGetPlayerPosition` 经 `QueuePlayerTaskAsync` 取得 x、y、z | 分开记录管理器找到的分线、Area 的玩家表和场景任务返回值。迁移中三处可能处于不同阶段 |

下面的 C# 示例复用 `MMOLogicService` 已安装的 `AreaModule`。在该模块完成启动后，从角色服务上下文调用。请求类型位于 `MMO.Server/Protocol/Protocol.Area.cs`。

```csharp
using System;
using System.Threading.Tasks;
using Gate.Server.Protocol;
using Gate.Server.Service.Logic;

public static class RolePositionLesson
{
    public static Task<GetRolePositionResponse> QueryAsync(MMOLogicService service)
    {
        var manager = service.AreaModule?.areaManager
            ?? throw new InvalidOperationException("AreaManager is unavailable");
        return manager.CallAsync<GetRolePositionResponse>(
            new GetRolePositionRequest { roleUUID = service.RoleID });
    }
}
```

调用方用 `var position = await RolePositionLesson.QueryAsync(Service)` 等待结果。先处理调用异常，确认响应非空且 `position.IsSuccess` 后再读取坐标。示范处理器只把成功时的 `zoneUUID` 放入 `SamplePong.s2c_msg`，失败被合并为通用错误。因此要看内部错误码，客户端仅看 Pong 无法还原全部位置数据。通知用 `Session.Invoke` 另发，不能用通知到达次数推断请求成功次数。

**练习**　分别在已选角未进场、已进场、已离场三个时刻画出地址和返回值。没有实际运行时标为预期，离场时依据管理器是否还保留角色区分两种失败码。需要部署与持久化步骤时读[服务、ORM 与部署](../../deepcore-fullstack/references/services-and-orm.md)。
