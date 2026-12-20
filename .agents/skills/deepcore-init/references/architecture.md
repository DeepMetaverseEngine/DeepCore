# 模块、装配与发布

[主解决方案](../assets/_Template_SLN/Rogue/Rogue.slnx.tmpl)包含 16 个业务项目，以及 `0.Library` 下的全部框架依赖。工程分层见[生成后的开发规范](../assets/_Template_SLN/Rogue/AGENTS.md.tmpl)。新业务只在项目声明自己的模块和协议。框架已有的连接、会话、角色服务、Area 与 ORM 运行时继续复用。

## 从 Rogue 提取的基础结构

下表按职责标出参照点。初始化时只需当前技能与同版本框架。新游戏不依赖原仓库。

| Rogue 的入口 | 新项目保留的职责 | 留给具体游戏决定的内容 |
| --- | --- | --- |
| Rogue.BattleHost/Host/RogueZoneHostFactory | [场景与运行时共用的工厂](../assets/_Template_SLN/Rogue/Rogue.BattleHost/Host/RogueZoneHostFactory.cs.tmpl)，[玩法接口](../assets/_Template_SLN/Rogue/Rogue.Battle/Host/IBattleMode.cs.tmpl)，默认场景及预览 | 玩法 DLL、匹配能力、专用场景与运行时 |
| Rogue.Server.Main/RogueGateMainLoop、RogueLauncherService | [服务映射](../assets/_Template_SLN/Rogue/Rogue.Server.Main/RogueGateMainLoop.cs.tmpl)，单进程 Launcher、Gate、Connect、AreaManager 和 Area | 聊天、排行等独立服务的部署及发现 |
| Rogue.Server.Main/RogueGateService | [GateServer 入口](../assets/_Template_SLN/Rogue/Rogue.Server.Main/RogueGateService.cs.tmpl)沿用框架 ViewSession 发放连接令牌 | 若要在登录前增加握手，按原工程覆写 Acceptor_CreateViewSession，未接管的协议交给基类 Session_OnValidateAsync。平台换码不随模板交付。 |
| Rogue.Server/RogueGateServerManager | [项目管理器](../assets/_Template_SLN/Rogue/Rogue.Server/RogueGateServerManager.cs.tmpl)在 Server 类库内创建验证器、服表、角色映射与战斗节点工厂 | 平台登录、正式网络与持久化配置 |
| Rogue.Server.Main/RogueSessionService | [验证账号角色索引、快照和主数据](../assets/_Template_SLN/Rogue/Rogue.Server.Main/RogueSessionService.cs.tmpl)，交给框架管理选角与重连 | 角色模板限制、渠道条件和业务校验 |
| Rogue.Service.Logic/RogueLogicService、Rogue.Client/RogueGateClient | [按角色注册服务模块](../assets/_Template_SLN/Rogue/Rogue.Service.Logic/RogueLogicService.cs.tmpl)和[客户端会话模块](../assets/_Template_SLN/Rogue/Rogue.Client/RogueGateClient.cs.tmpl)，保留 Area、角色查询与校时 | 养成、战斗结算、活动、背包与经济系统 |

## Server 和 Server.Main 的分工

依赖从项目文件的 ProjectReference 读取。以下只列关键直接引用，箭头指向被依赖的类库。

```text
Aurora.Server.Main/Aurora.ServerMain.csproj
    ├── Aurora.Server ──────────→ Gate.Server、MMO.Server、BattleHost
    │      └───────────────────→ Gen.Client、Gen.Server、Protocol.Data
    ├── Aurora.Service.Logic ───→ Aurora.Server、Gen.Server、Protocol.Data、MMO.Server
    ├── Aurora.Client、Gen.Client、Gen.Server、Protocol.Data
    └── MMO.Server.Main

Aurora.Server.Common ───────────→ DeepCrystal
```

- **原工程的 Server** 是 netstandard2.1 类库。RogueGateServerManager 的主文件与 Mapping、ServerList 分部，IggPassport、平台验证、BusChannel、TimeUtil 等都在这里。Logic 引用它来使用服务时钟和服务间通道。新模板保留[类库边界](../assets/_Template_SLN/Rogue/Rogue.Server/AGENTS.md.tmpl)。开发验证器替代具体平台，默认角色使用 Gate.Data 的类型与 Gen.Server 的映射。原工程通过生成库间接取得 BattleHost，模板为实际调用建区工厂的 Server 显式声明引用。
- **原工程的 Server.Main** 容纳 Program、RogueGateMainLoop、Launcher、Gate、Session、本机数据库管理与日志装配。主循环选择服务类型并把它们注册给框架。模板[启动工程](../assets/_Template_SLN/Rogue/Rogue.Server.Main/AGENTS.md.tmpl)保留进程装配和首个 Connector 就绪后开放开发服的行为，使用外部开发库。目录名与程序集名沿用 Rogue。原工程的 Rogue.Server.MainWeb 也引用 Rogue.ServerMain 并创建主循环。模板保留公开的 GateMainLoop 和可传入的配置，不默认生成 Web 宿主。原宿主面向 net9.0，模板沿用初始化工具链的 net10.0。原 RogueSessionService 直接继承 SessionService，模板通过 MMOSessionService 保留 Area 转发，再叠加原工程的角色归属检查。
- **双端服务器列表** 参照 Rogue.Protocol.Data/RogueServerList 放在 [Protocol.Data](../assets/_Template_SLN/Rogue/Rogue.Protocol.Data/RogueServerList.cs.tmpl)。Client 发现服表，Server 校验 Realm 和区服，Main 读取启动参数和私有配置。Server 无需引用 Client 或 Main。
- **独立组件** 参照 Rogue.Service.Chat、Rogue.Service.Ranking 使用 Server.Common 的方式，由实际接入方选择引用。Server 和 Service.Logic 的默认项目均不需要依赖这些组件。可选组件需要持久化时，Gen.Server 按清单引用 Server.Common 并生成映射。
- **新增独立服务** 在其服务工程实现接口，需要的公共服务名和组件放 Server。由 Server.Main 引用该工程，在 GateMainLoop 配置类型映射，并由 Launcher 启动。避免在 Server 内引用具体服务。原工程的聊天、排行、BI、GM 时间偏移和平台 SDK 均未加入默认模板。

## 选择业务

| 可选模块 | 加入内容 |
| --- | --- |
| [seven-day-sign-in](features/seven-day-sign-in/README.md) | 完整教学业务，包含 Excel、注册、共享和内部消息、双端模块、Unity 操作和独立验收。 |
| [chat](features/chat/README.md)、[guild](features/guild/README.md)、[mail](features/mail/README.md) | 成对的通用客户端与服务源码，业务协议、路由和授权规则由游戏决定。 |
| [player-name](features/player-name/README.md)、[ranking](features/ranking/README.md)、[social](features/social/README.md) | 名称、排名和社交的通用建模与存储服务。按实际范围选择，不默认开放网络接口。 |

## 增加功能

1. 在 features 下建独立目录，把输入按 SLN、Unity、Data 分类。SLN 相对 AuroraSLN/Aurora，后两者相对 AuroraUnity 与 Data。源码用 `__Game__` 作占位符。每个文件在 feature.json 显式登记，再在 assets/init.json 的 features 声明选项。
2. `register.client` 在 OnInitModules 注册客户端模块，`register.logic` 构造 IServiceModule，`register.ui` 在登录后绘制入口。`register.logic-reference` 只向 Service.Logic 的项目文件添加选装模块需要的引用，例如签到的 JSON 依赖。多个选项按选择顺序组合，允许空注册。客户端通过 GetModel 取模块。按模块生命周期清理订阅，不要重复实现同一个 partial 方法。
3. 在 Client.Common 选通用组件、在 Server.Common 放其服务。`orm: true` 只把 Server.Common 加到服务端映射输入一次。公开消息仍从 Protocol.Data 生成，内部消息放 Protocol.Server。映射生成后还需绑定适配器和存储键。不能由继承 IObjectMapping 推断客户端可见范围。
4. 新增的业务验收放在 [Checks](../assets/_Template_Root/Checks/) 对应目录，显式区分离线读写与真实 Gate 联机。验收工具不得作为业务工程的项目引用。
