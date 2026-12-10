---
name: deepcore-init
description: 只拿到 DeepCore 源码时，在空目录创建 Rogue 布局的新游戏工程，生成战斗、协议、客户端、服务端及七日签到示例，编译解决方案并打包可独立启动的 Windows GameEditor。
---

# 从 DeepCore 初始化新游戏

以项目名替换下面的 `Aurora`。名称同时用于 C# 命名空间、程序集和目录。用户给出项目名时沿用该名称。输入是完整、已展开 Git LFS 的 DeepCore 源码目录，包含 `.outputs/net10.0-windows` 下的发行 DLL。构建机需要 Windows、Python 3.8+、.NET 10 SDK 和可还原 DeepCore 依赖的 NuGet 源或缓存。Unity 仅在打开客户端工程时使用。

在 DeepCore 根目录执行。目标可以尚未创建，也可以是已有的空目录。

```powershell
python .\.agents\skills\deepcore-init\scripts\init_project.py --name Aurora --dest 'E:\Games\Aurora'
```

[初始化脚本](scripts/init_project.py)会复制当前 DeepCore 源码、写入模板、生成协议 codec 和类型创建器，执行 Release 构建及无窗口验收。生成结果可移动到另一处独立构建。如果技能与源码分开放置，传 `--core <DeepCore根目录>`。只需生成源码时加 `--generate-only`。构建或还原失败后，在已生成的根目录修复依赖，并运行 `.\Build.ps1 -Verify` 续跑。

| 要开发或验证的部分 | Aurora 工程入口 |
| --- | --- |
| 战斗模板和运行 | `AuroraSLN/Aurora/Aurora.Battle` 继承 DeepCore 的默认数据、Host 和 Slave 工厂。`Aurora.BattleHost` 加载场景 1001，驱动本地战斗直到 Host 与 Slave 都有主角 1001。 |
| 协议与业务 | `Aurora.Protocol.Data` 定义消息，`Aurora.Gen` 运行 DeepTools.CodeGen，`Aurora.Gen.Shared` 编译两端共用的 codec。`Aurora.Client`、`Aurora.Service.Logic`、`Aurora.Server.Main` 分别承载客户端状态、业务写入和服务入口。 |
| 编辑器 | 从 `Data/GameEditor/GameEditor.bat` 启动，打开 **1001 · Training Ground**。WinForms 项目从当前 DeepCore 发行 DLL 构建。第一次打包把 `Data/Templates/InitialEditorData` 写入成品，后续编辑在 `Data/GameEditor/data` 保存。 |
| 客户端与内容 | `AuroraUnity` 是 Unity 6 工程，构建时接收共享客户端 DLL。`Assets/Scenes/SevenDaySignIn.unity` 已挂载签到组件。美术源文件放 `Artist`，策划文档放 `Docs`，FairyGUI 工程放 `Data/FGUIEditor`。 |

## 验收与交付

在新项目根目录运行 `.\Build.ps1 -Verify`。验收分别检查编辑器插件与数据根、场景序列化、Host/Slave 主角创建，以及签到服务的双角色隔离、并发领取、七天上限和重启读盘。在有 Windows 桌面的环境追加 `-VerifyWindow`，等待真实 GameEditor 主窗口完成加载并自动退出。普通开发也可以直接运行 `dotnet build .\AuroraSLN\Aurora\Aurora.slnx`，同一打包目标会生成编辑器。

交付时给出解决方案路径、整个 `Data/GameEditor` 目录及实际运行过的验收结果。成品使用 .NET 10 Windows Desktop Runtime。内置场景可以在纯 C# 宿主运行。需要在编辑器嵌入自有 Unity Player 时，按[编辑器项目接入](../deepeditor-project-integration/SKILL.md)配置预览后端。

## 扩展示例

[七日签到源码](references/seven-day-sign-in)是生成器实际复制的模板。`__Game__` 在路径及代码中都会被替换为项目名。

- 从[共享消息](references/seven-day-sign-in/__Game__.Protocol.Data/SignInProtocol.cs)、[客户端](references/seven-day-sign-in/__Game__.Client/SignInClient.cs)、[服务端逻辑](references/seven-day-sign-in/__Game__.Service.Logic/SignInService.cs)和[本机服务入口](references/seven-day-sign-in/__Game__.Server.Main/SampleServer.cs)追踪一次领取。示例按 UTC 业务日累计，单进程服务把金币与领取进度一起保存到角色文件。回环地址上的演示登录用于本机联调。
- [可执行验收](references/seven-day-sign-in/__Game__.SampleChecks/Program.cs)用可控时钟推进日期。A、B 都解锁 4 天并领了前 2 天，两个 A 会话同时领取第 3、4 天。检查 A 为 100 金币、B 仍为 30，重新创建服务后继续推进到第 7 天，总额为 280。
- 新游戏的命名与构建骨架维护在 [assets/workspace](assets/workspace)，示例业务类维护在 `references`。需要把示例接入已有 Gate 或 ORM 时，参照同目录下的 [C/S 全栈开发](../deepcore-fullstack/SKILL.md)。
