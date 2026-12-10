# 一套完整 C/S 工程可以怎样组织

下列目录名用 `Game` 代表项目自己的名字。选择目录时看代码由谁维护、在哪个进程运行、能引用哪些程序集。已有项目可将这些职责映射到自己的目录，小项目也可先把相邻职责放在同一工程。

```text
Game/
├─ Shared/
│  └─ Game.Contracts/         请求、响应、通知、共享结构、需生成映射的纯数据类型
├─ Tools/
│  ├─ Game.CodeGen/           编排生成器，列出输入程序集、模板与输出工程
│  └─ Game.DataTools/         从策划源表导出运行时配置，校验键与引用
├─ Generated/
│  ├─ Game.Gen.Client/        客户端消息 codec 和按需生成的类型创建器
│  └─ Game.Gen.Server/        服务端消息 codec、内部 RPC codec 与 ORM 映射
├─ Server/
│  ├─ Game.Server.Common/     服务端共用的寻址规则、配置加载和可复用业务代码
│  ├─ Game.Service.Player/    在线玩家服务和按功能组织的 Modules/
│  ├─ Game.Service.Ranking/   跨玩家共享的榜单服务，拥有榜单写入与查询
│  └─ Game.ServerMain/        装配服务类型、节点、网络、codec 与存储适配器
├─ Client/
│  ├─ Game.Client/            纯 C# 连接、Session、每个客户端实例的 Modules/
│  ├─ Game.Client.WinForms/   可选交互测试壳，登录并调用相同的客户端方法
│  └─ Game.Client.Bots/       无窗口登录，驱动多个独立客户端并断言业务结果
├─ Unity/                     可选视图，订阅状态、绘制并发起操作
└─ Data/                      策划源表与按项目约定发布的运行时数据
```

**依赖方向。** 客户端和服务端各自引用共享契约及本端的生成产物。生成器读取手写定义编译出的 DLL。业务处理器属于拥有状态的服务。客户端与服务端交互只需契约和服务地址。Unity、WinForms、Bots 引用同一份纯 C# 客户端，每个登录实例有各自的 Session 和状态。只有需要独立寻址与生命周期的公共功能才增加服务工程。

**以新增签到为例。** 在 Contracts 写查询、领取和进度通知，执行 CodeGen。在 Player 的 Modules 中完成业务日计数、校验、发奖与保存，在 Client 的 Modules 中实现查询、领取与状态刷新。奖励表由 DataTools 校验导出，ServerMain 装配好玩家服务和存储后，Bots 可直接验证两个账号与重登。接 Unity 时，窗口使用已有客户端方法和事件。

Rogue 是这种分工的一个完整实例。共享定义对应 `Rogue.Protocol.Data`，生成入口和消费方对应 `Rogue.Gen`、`Rogue.Gen.Client`、`Rogue.Gen.Server`。玩家逻辑与公共排行分别对应 `Rogue.Service.Logic` 和 `Rogue.Service.Ranking`，单进程宿主是 `Rogue.Server.Main`。纯 C# 客户端位于 `Rogue.Client`，WinForms 和 Bots 分别是可替换的宿主。上面的依赖关系可以直接用于只拥有 DeepCore 的项目。
