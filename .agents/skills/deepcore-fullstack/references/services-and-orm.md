# 服务、ORM 与部署

## 决定写入权和调用边界

沿着业务键追问「两个请求同时改它，谁能判断第二次还能不能做」。个人设置通常归账号，希望同账号的各个角色独立保存时才使用角色键。共享状态可归公会、房间、榜单或其他实体。查找已经拥有该键和生命周期的服务，将读、校验、写交给它。其他服务通过纯数据 RPC 调用。

- **已有服务增加功能。** 在服务初始化处构造功能 Module，复用已有执行器和保存流程。使用 `DeepCrystal.RPC.IServiceModule` 时，其构造函数将实例登记到所属服务，并注册消息处理器。在 Module 上实现 `[RpcHandler]`，从当前服务或已绑定会话取得身份，按业务键执行业务。玩家客户端的功能 Module 可以与它对应。
- **新增公共服务。** 实现 `DeepCrystal.RPC.IService` 抽象基类，决定服务地址、启动与停止时资源的归属，在宿主登记类型并选择节点创建实例。调用方通过 `Provider.GetAsync(address)` 获得代理，再用 `CallAsync<TResponse>(request)` 访问。例如榜单的写入与分页都应进入同一榜单所有者。读取频繁时可选择常驻索引并定义重建方式，也可按请求打开轻量对象、复用存储适配器。
- **并发与重试。** `IService.Properties.IsConcurrent` 可配置，基类默认允许并发，Gate 的玩家 `LogicService` 选择串行。串行调度的范围是一个服务实例。另一个服务有自己的执行器，重登或重启还可能创建新实例。对“发一次奖励”之类有累加效果的操作，校验持久化的业务键或已处理进度。若发奖属于另一服务，重试应携带同一业务操作标识，由发奖方识别已处理结果，再由发起方恢复剩余步骤。

## 从内存变更到可恢复的记录

| 时机 | 实现要点 | 可观察结果 |
| --- | --- | --- |
| 打开状态 | 服务按稳定键创建生成的映射，已有数据调用 `LoadDataAsync()`。业务明确允许首次创建时用 `LoadOrCreateDataAsync()`。在所有者的生命周期内可复用已加载的映射。 | 相同业务键读到相同记录。若需求按角色和活动周期隔离进度，切换其中任一项都应读到独立进度。 |
| 修改状态 | 用生成的属性 setter 或映射集合的增删改方法，使 ORM 追踪变化。若直接改 `mapping.Data` 的普通字段，按该映射调用 `SetFieldDirty(nameof(Model.Field))`。嵌套对象、集合或整块存储的成员，要检查生成访问器追踪哪一层。 | 对一个普通字段分别用 setter 和直接赋值做实验。每次 Flush 后在新映射中读取，核对显式标脏前后的差别。 |
| 提交状态 | 按功能的成功契约选择保存点。`await mapping.FlushAsync()` 将待写的脏字段交给适配器。若多份映射必须一起生效，且属于同一受支持的存储事务，将它们分别 `BatchFlush(trans)`，由事务所有者执行并等待提交。 | 需要向用户承诺“已保存”的操作，应在约定的持久化提交成功后返回该结果。采用周期保存时，明确回包确认的范围和故障后的恢复方式。 |
| 证明已保存 | 从另一映射实例或新服务进程，按同一存储配置和业务键重新加载。核对实际业务值。有联动效果时，同时核对余额等关联数据。 | 排除客户端缓存与服务进程内尚未写出的改动。只观察到重登成功时，仍需确认所属服务有没有被复用。 |

服务侧使用 `DeepCrystal.ORM` 契约，宿主负责装配适配器。使用 `DeepFrozen.Redis` 时，`RedisORMFactory` 将映射操作落到 Redis。隔离测试要给实例或键空间单独配置。持久化验证可以用新进程连接同一存储，不需要清空数据库。

## 服务在哪里运行

`DeepCrystal.NetServer` 提供 `IServer` 和 `ISession` 网络抽象，`DeepCrystal.RPC` 提供服务与代理契约。`DeepFrozen.RPC` 的 NameServer 负责注册与发现，ServiceNode 承载服务实例。服务之间按逻辑地址发送纯数据 RPC。切换部署方式时可以重新分配节点和端点，业务协议与状态所有权继续沿用。

| 定位问题 | 单进程 | 多节点 |
| --- | --- | --- |
| 服务是否可发现？ | 单进程宿主可用 `InAppRpcAppFactory` 装配服务，适合开发与单服部署。检查宿主类型表、实例创建结果和地址，然后用代理查询一次。 | 使用 `DeepFrozen.RPC.ICE` 的 ZeroC Ice 适配器时，先为 NameServer 装配 ORM，再启动注册到同一 NameServer 的节点。核对 `LocalNodeName`、`NameServerEndPoint`、`AcceptTypeMappings` 和实际创建的服务地址。 |
| 请求到了谁？ | 从客户端发请求，依次检查入口 codec、已绑定的 Session、实际业务服务地址、处理器和回包。若项目使用 Gate 的玩家服务，可从 ConnectServer 的消息路由和 SessionService 的角色绑定处观察。 | 将调用方和处理方放在不同进程。从调用节点通过代理发送带有可核对业务键的请求，例如写入分数后分页查回。记录双方节点名、进程 ID、实际服务地址与结果。 |
| 响应正确但重登数据不对？ | 在所有者处核对业务键、脏字段、实际提交结果，再打开新映射回读。 | 除此以外，核对两个节点的存储配置和键空间，以及重登后发现的服务实例，确认读取的是同一份权威记录。 |

## 选角后进入多人场景

使用库的 Gate/MMO 服务时，Gate 给出游戏连接地址，`ConnectServer` 将连接绑定到账号的 Session。选角时 Session 校验角色归属，并按角色 UUID 创建或复用 Logic。已有角色业务模块可以从这里接收请求。项目有自己的账号体系时，通过 `PassportManager` 接入验证。

**首次进图。** 选角成功后，使用默认 MMO 流程的客户端在 `GameSession` 上发送 `ClientEnterZoneRequest`。角色 Logic 的 `AreaModule` 根据上次场景记录或 `DEFAULT_SCENE` 请求入场，`AreaManager` 选择实例和分线，`AreaService` 将玩家加入场景并通知 Session 绑定该 Area。绑定后，战斗输入 `ClientBattleAction` 由 `MMOSessionService` 转给当前 Area。项目已有进图入口时，沿用它选择的地图和入场时机。

**新宿主的装配点。** 先查项目启用的 `MMOServerManager`、`MMOLauncherService` 及已有战斗工厂。库已有 MMO 服务类型映射和启动流程。若沿用默认战斗管理器，服务端的 `MMOServerManager.BattleManager.CreateZoneNode` 返回空，可在项目覆盖点调用现有 Host 工厂的 `CreateServerZoneNode(server, DataRoot)`。客户端的 `MMOClientManager.BattleManager.CreateBattle` 默认给 `GateBattle` 传入空的 Slave 工厂，项目可在此传入已有实例。

**确认角色已入场。** 当前 Logic 的入场处理器按内部响应对象是否为空生成客户端回包，内部失败也可能有响应对象。排查时先核对 `RoleEnterZoneResponse` 的结果码，再看客户端 `ClientEnterZoneNotify.s2c_ZoneUUID` 和 `OnZoneActorEntered` 事件。验证同场同步时，让两个客户端在同一实例的可见范围内相遇，由 A 移动、B 观察位置变化。
