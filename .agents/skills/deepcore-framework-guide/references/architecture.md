# 从一场战斗理解工程分层

玩家在大厅点“开始”，进场施放技能，离场后领取奖励。这里同时有两类状态。**这一击命中谁**由本局模拟决定。**这个角色是否已经领奖**由拥有角色进度的业务服务决定。先沿这两个问题划分工作，最后才选程序集。

```mermaid
flowchart TD
    Art["美术资源与地形"] --> Edit["编辑器与游戏插件"]
    Edit --> Data["场景、单位、技能、事件与资源键"]
    Data --> Host["Host 推进规则和碰撞"]
    Data --> View["Slave 还原状态，Unity 呈现"]
    Host -->|"本地队列或网络事件"| View
    View -->|"玩家输入"| Host
    UI["大厅与结算界面"] <--> Client["纯 C# 客户端模块"]
    Client <-->|"请求、响应、通知"| Session["连接与会话"]
    Session <--> Logic["角色逻辑或公共服务"]
    Logic -->|"按业务键保存"| Store["存储适配器"]
    Logic <-->|"项目定义的开局与结算"| Host
```

图中最后一条连接表示业务关系。远端 Host 可能在 Area 内，本地 Host 可能在客户端进程内。沿项目的入场、结算协议查真实传输路径。单机练习可以只跑上半部。

## 先定位状态，再决定改哪一层

| 要改变的事实 | 首先找谁 | 一个能推翻判断的检查 |
| --- | --- | --- |
| 这张地图在哪里生成人物？ | 编辑器保存的场景、出生区域与主角模板，Host 负责实例化 | 重开场景仍正确，运行却进错地图时，核对启动参数和实际数据根 |
| 投射物是否命中敌人？ | 共享模板描述参数，Host 读取并执行规则 | 关闭表现后读取目标生命和命中记录。画面有粒子仍可能没有命中 |
| 角色位置正确但模型朝向不对 | Slave 的 Layer 对象和 Unity 坐标、动作映射 | 比较 Host 朝向、Layer 朝向、模型朝向，找到第一次偏差 |
| 击杀后加公会积分 | 本局产出击杀事实，项目结算入口确认结果，公会服务拥有跨成员积分 | 用同一结算标识重试一次，再用另一位成员查询 |
| 活动、任务、商城、聊天和排行 | 对应的客户端模块与状态所有者 | 关闭界面再打开、换角色或换观察者，检查正确的共享范围 |

课件用小团队说明全栈协作。可以让同一位开发者负责一个功能的界面、表格、协议、处理器和持久化映射。服务端维护者复核并发、存储、部署和容量。策划交付可重开的模板和验收场景，美术交付能解析的资源键与地形。具体人数、并行功能数和工具选型按项目安排。

## 同一套规则怎样部署

| 模式 | 哪一端推进模拟 | 通过连接传什么 | 最小验证 |
| --- | --- | --- | --- |
| 单机或本地预览 | 同一进程运行 Host 与 Slave。`LocalBattleSinglePlay` 或 `ThreadBattleSinglePlay` 可供单人测试 | 进程内传输入与事件，外部账号服务可选 | 同一局核对 Host 玩家与 Layer 主角，再看一次命中 |
| 状态同步 | 服务端运行权威 Host，客户端用 Slave 消费结果 | 输入上行，区域内事件下行。库中可追 `MMOSessionService` 和 `GateBattle` | 两个客户端进入同一实例、处于可见范围，A 移动，B 观察 |
| 弱联网 | 客户端运行本局，服务端按项目约定提供开局数据和结果校验 | 初始快照、操作记录或摘要、结算回执由项目定义 | 固定版本、种子与输入回验一次，再测试重复提交是否重复入账 |
| 帧同步 | 多端按相同顺序推进模拟，服务端可排序、转发或复验输入 | 帧号、输入、同步校验及补帧信息由协议约定 | 给两端相同初态、时间步和输入，比较逐帧状态摘要，找首个差异 |

课件把弱联网与帧同步放在一张图中。选择时分别问“谁确认结算”和“各端是否必须逐帧一致”。共享 C# 代码、开一个战斗线程或使用相同的 CDN 数据都不能单独证明确定性。检查项目是否真的有输入排序、随机数管理、断线恢复和复验实现。课件图中的 Go 服务、资源 CDN、Unreal CLR、Blazor 或 HTML5 是架构选项。接入其他前端时需另验运行时、资源加载、输入和显示适配。

## 用旧课件找今天的代码

| 课件里的名字 | 在 DeepCore 中找 | 在接入项目中找 |
| --- | --- | --- |
| `TinyGateClient`、Tiny 的功能模块 | `Gate.Client/GateClient.cs`、`MMO.Client/MMOClient.cs` | 搜索 `OnInitModules` 和 `AddModule`。当前 Rogue 示例为 `Rogue.Client/RogueGateClient.cs` |
| `Rogue.Core` 的编辑器数据扩展 | `DeepMetaGame.Data/ZoneDataFactory.cs`、`Template/` 下的模板 | 项目共享战斗数据、`RegistPropertiesType`。Rogue 示例为 `Rogue.Battle/Data/RogueZoneDataFactory.cs` |
| `Rogue.Core.Host` | `DeepMetaGame.Host/ZoneHostFactory.cs`、`InstanceZoneFormula.cs` | 宿主工厂与具体玩法。Rogue 示例为 `Rogue.BattleHost/Host/RogueZoneHostFactory.cs` |
| `Rogue.Core.Slave` | `DeepMetaGame.Slave/ZoneSlaveFactory.cs`、`Runtime/AbstractBattle.cs` | 项目 Slave 工厂和显示订阅。Rogue 示例为 `Rogue.Battle/Slave/RogueZoneSlaveFactory.cs` |
| `Rogue.Gen`、`Rogue.GenClient` | `DeepTools.CodeGen` 与项目选定的输入类型 | 共享类型放在协议层。两端分别生成编解码器，ORM 仅进入服务端 |
| `Rogue.Win32Editor`、`SimpleBattleRoot` | 发行版编辑器 DLL、`DeepMetaGame.UnityAssets` 中的启动脚本 | `GameEditorLauncher.Main` 的调用方、项目引导类、预览配置 |

这些项目名只作查找示范。其他游戏可从[初始化技能](../../deepcore-init/SKILL.md)进入[模板清单](../../deepcore-init/assets/init.json)。从[战斗开发规范](../../deepcore-init/assets/_Template_SLN/Rogue/Rogue.Battle/AGENTS.md.tmpl)看战斗工厂与扩展，从[编辑器入口](../../deepcore-init/assets/_Template_SLN/Rogue/Rogue.Win32Editor/Program.cs.tmpl)追踪启动流程。生成后以新工程中展开的文件为准。

**练习**　给一个单位新增可调的减速倍率。先查已有 Buff 与模板字段，再决定是否新加属性。新增属性时，依次验证编辑器可写回、Host 实际速度改变、Slave 位置更新、状态到期恢复。只有需要跨局保留的成长才继续追到角色服务。详见[战斗扩展](../../deepcore-battle-extension/SKILL.md)。
