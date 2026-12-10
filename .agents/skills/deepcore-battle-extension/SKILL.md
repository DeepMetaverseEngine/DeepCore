---
name: deepcore-battle-extension
description: 基于 DeepCore 开发战斗玩法。新项目用它接通首场战斗，已有项目用它扩展模板、表格、Host 规则、模式、消息、客户端表现、编辑器及数据烘焙，并验证实际运行结果。
---

# 基于 DeepCore 开发战斗玩法

若本次功能还涉及玩家会话、局外奖励入账或重新登录后的数据回显，按 [C/S 全栈开发](../deepcore-fullstack/SKILL.md) 接通业务服务和客户端。

先把需求写成一条可观察的行为。例如「指定敌人死亡，关卡进度增加，玩家看见新进度」。找出触发者、改变的 Host 状态和观察这次变化的客户端。能用已有模板、关键帧或事件表达的行为，直接走[战斗内容制作](../deepcore-battle-authoring/SKILL.md)。需要新规则时，在项目中实现相应契约。遇到多个游戏都无法表示、执行或保存的能力，再定位需要调整的公共接口。

## 新项目接通首场战斗

1. 在项目共享战斗程序集里定义模板属性和数据工厂，选择可读写这些类型的 codec。在装载模板前安装 codec 和数据工厂，再构造 Host、Slave 工厂。两个工厂在构造时都会保存当时的 `ZoneDataFactory.Factory`。公共源码里的 `SimpleDataFactory`、`SimpleZoneHostFactory`、`SimpleZoneSlaveFactory` 可用于对照默认实现。
2. 用[编辑器插件与烘焙](references/editor-and-baking.md)装配这套实现。创建一个有玩家出生区域、测试主角和一个可受击目标的场景，记下场景和主角模板 ID。保存、关闭、重开，核对同一份数据。编辑器和运行程序分别构造工厂时，要加载相同的项目类型和数据版本。
3. 从[Host、模式与客户端](references/runtime-and-modes.md)里的最小本地入口加载该场景。用一次命中检查场景的实际类型、Host 目标生命变化、客户端收到的事件和显示。这样就有了可以继续加玩法的基线。首个玩法用到表格、专用消息、词缀或数据库时，再接入相应部分。

## 已有项目按改动位置进入

从目标项目已有的工厂注册、运行入口或工具入口找到下表中的**职责**。一个小项目可以把多个职责放在同一程序集。表中 Rogue 名称仅供在参考项目中搜索，其他项目使用自己的位置和类型。

| 我要做的事 | 项目落点与首个查找对象 | 实施参考 |
| --- | --- | --- |
| 给模板或场景增加可编辑数据 | 共享数据层，属性接口、Ability 和数据工厂（Rogue.Battle/Data） | [模板属性与能力](references/data-and-tables.md) |
| 增加策划表、列或运行时索引 | 源工作簿、行类型、数据中心的注册方法（Rogue.Battle/Data/Table） | [工作簿到 Host 查表](references/data-and-tables.md) |
| 发出战斗指令或通知 | 两端可引用的战斗协议类型，按方向选 BattleMessage 派生类（Rogue.Battle/Data/Battle） | [消息与字节往返](references/messages-and-storage.md) |
| 修改跨模式的伤害、单位或场景行为 | 项目公共 Host，找到实际调用的公式、组件或创建方法（Rogue.Battle/Host） | [公共逻辑与模式选择](references/runtime-and-modes.md) |
| 增加客户端状态、特效或 UI 反馈 | 从 Slave 工厂和 LayerZone 追到共享视图或引擎订阅者（Rogue.Battle/Slave、Rogue.Client） | [Slave 与表现](references/runtime-and-modes.md) |
| 开发独立玩法模式 | 模式场景、专属单位、Host 工厂与运行入口（Rogue.Battle.Dragon、Home、PVP） | [独立模式的装配](references/runtime-and-modes.md) |
| 增加编辑器表格页、资源或预览功能 | 项目启动器、游戏插件及其子插件（Rogue.Win32Editor） | [项目编辑器接入](references/editor-and-baking.md) |
| 生成编解码器或持久化映射 | 数据定义、生成工具、两端生成程序集和运行时注册（Rogue.Gen、Gen.Client、Gen.Server） | [类型扫描、codec 与 ORM](references/messages-and-storage.md) |
| 修改词缀效果并烘焙代码 | 卡牌模板、目标模板字段绑定、生成代码工程和加载点（GameEditor.Code） | [词缀从绑定到生效](references/editor-and-baking.md) |
| 导表、烘焙数据或检查跨表引用 | 项目命令行与 SaveEditorRuntime（Rogue.Tools） | [工具的输入、产物与消费方](references/editor-and-baking.md) |

## 判断改动已经生效

- **字段变更**取一份旧模板和两份能产生不同结果的配置，分别观察编辑器回读值和 Host 行为。自定义施放策略可照[字段与运行时的调用链](references/extension-chain.md)逐步检查。
- **新增规则**给出一个应触发和一个应忽略的对象。记录 Host 的状态变化，再核对客户端结果。新增通信字段时另走真实字节往返。本地同进程玩法可能直接传递对象。
- **生成或烘焙产物**记录手写源、生成命令的输入、输出和消费入口。用实际接收方重新加载的数据或程序集验收。交接时写明所用场景、数据键或词缀等级，使下一位开发者能重现同一行为。
