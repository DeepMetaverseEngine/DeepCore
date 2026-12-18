# 从美术资源到 Unity 首帧

要回答“为什么编辑器里有，运行时没有”，先记录同一组场景 ID、测试主角模板 ID、数据根、运行模式和一处可辨认的改动。例如把测试出生点移到路的另一侧。沿保存、加载、创建和显示四处核对，找到第一次偏差。

## 把显示和碰撞分别交给引擎

| 输入 | 交付给谁 | 怎么验 |
| --- | --- | --- |
| 场景 Prefab、材质、依赖 | 按项目资源插件导出，例如 AssetBundle。将资源键绑定到 `SceneData.Resource.ResID` | 用目标平台清单定位包和资产，加载后确认模型、缩放与坐标原点 |
| 地形、体素或格子阻挡 | 使用体素的项目将地形导出并绑定 `SceneData.VoxelFileName`，对照 `ZoneDataFactory.CreateVoxelWorld` | 分别走一段空路和一面墙，核对 Host 位置、阻挡和可见网格。若共用体素文件，列出同步会影响的场景 |
| 角色、动画和特效 | 单位模型和动作列表引用显示资源，技能动作与法术关键帧引用对应的动作或效果 | 对照待机、施放和命中三个时刻。动作存在但没伤害时转查 Host 关键帧 |

`DeepMetaGame.Data/ZoneEditor/SceneData.cs` 同时保留资源引用和地形数据。课件将美术和程序拆成两个 Unity 工程以说明交付关系。实际项目可以共用工程，也可以选另一套资产系统，关键是能从保存的资源键查到加载的字节。

场景中，`Points` 连路点，`Regions` 挂出生、刷新或传送等能力，`Units` 和 `Items` 放固定对象，`Decorations` 可配置阻挡，`Areas` 描绘大块不规则区域。路点的 `NextNames` 有方向。装饰模型和阻挡范围分开验。场景事件负责波次，单位事件跟随绑定对象。改动后保存拥有该数据的场景或独立模板，并重开确认。详见[场景行为](../../deepcore-battle-authoring/references/scenes.md)和[内容保存与导出](../../deepeditor-content-workflow/references/content-lifecycle.md)。

## 接通项目插件，先验证无画面的场景

1. 参考[初始化技能](../../deepcore-init/SKILL.md)中的[编辑器启动代码](../../deepcore-init/assets/_Template_SLN/Rogue/Rogue.Win32Editor/Program.cs.tmpl)。普通使用者引用发行版 DLL。配置反射与加载器，设置 `ZoneDataFactory.Codec`，先构造数据工厂，再构造 Host 和 Slave 工厂。二者在构造时取得数据工厂。`GamePlugin` 组合 codec、三个工厂和编辑器插件，由 `GameEditorLauncher.Main(args, plugin)` 启动。
2. 以“单位多一个可编辑字段”为例。共享数据层声明字段和 `[Desc]`，给可序列化类型分配稳定编号，数据工厂注册属性实现。重开模板读回具体类型和字段，Host 公式或组件读取该值，Slave 按需呈现。新事件节点还要有运行侧的触发、条件或动作实现。详见[模板扩展](../../deepcore-battle-extension/references/data-and-tables.md)和[编辑器插件](../../deepeditor-project-integration/SKILL.md)。
3. 对照[训练场景](../../deepcore-init/assets/_Template_Data/GameEditor/data/scenes/1001.xml)和[战斗宿主](../../deepcore-init/assets/_Template_SLN/Rogue/Rogue.BattleHost/Host/RogueZoneHostFactory.cs.tmpl)。[外部战斗验收](../../deepcore-init/references/sample-checks/Battle/BattleCheck.cs.tmpl)从 **data 子目录** 创建 `EditorTemplates`，加载模板和场景，`TryGetStartTestUnit` 核对出生区域与主角。`LocalBattleSinglePlay.Start()` 后还要调用 `BeginUpdate(ms)` 与 `Update()`。验收同时检查 `ActorPlayer` 和 `Layer.Actor.TemplateID`。单纯建区还看不到排队创建的玩家。

已有按[初始化技能](../../deepcore-init/SKILL.md)生成的 Aurora 工程时，可在该工程根目录运行下面的只读场景检查。工程名与 ID 按实际生成结果替换。训练场只演示出生与同步，[防守战](battle-lab.md)里的技能与波次需要另行配置。

```powershell
dotnet run --project .\AuroraSLN\Aurora\Aurora.BattleHost -- .\Data\GameEditor\data 1001
```

## 从课件的 SimpleBattleRoot 对照当前入口

`DeepMetaGame.Unity/DeepMetaGame.Unity.csproj` 明确排除了 `Simple/SimpleBattleRoot.cs`。把课件第 26–28 页拆成下面的职责。公共参考实现位于 `DeepMetaGame.UnityAssets/Assets/Plugins/DeepCore/Battle/`，三个文件均在 `DeepMetaGame.UnityAssets.csproj` 中显式编入。查游戏实际挂载的派生组件和覆写。

| 顺序 | 代码 | 看什么 |
| --- | --- | --- |
| 初始化 | `BattleBootstrap.cs` 的 `GlobalInit` | 解析模式、`-editorRoot` 和资源根，构建 codec、数据、Host、Slave 与 Unity 工厂。由项目具体子类提供工厂实现 |
| 加载 | `OnLoadTemplatesAsync` | 有 ClientManager 时走其初始化。其余分支按模式和 `-meta` 选择聚合模板或散文件，确认实际使用的 `EditorRootPath/data` |
| 选入口 | `UnityLauncher.cs` 的 `Bootstrap_OnFinish` | 公共默认把编辑器预览、资源、场景编辑交给 EditorMain，`-battle` 对应 BattleTest 和 EditorGame，GameClient 进 GameRoot。名称可由项目设置 |
| 建局 | `BaseBattleRoot.cs` 的 `DoStartBattle` 与 `CreateBattleRuntime` | 取 `-SceneID`、`-ActorTemplateID`，加载场景，按 `IsThreadBattle` 选线程或本地单人运行时。真正联网时追项目的 [AreaModule 与 GateBattle](client.md) |
| 绑定表现 | `DeepMetaGame.Unity/BattleView/UnityZone._.cs` 的 `UnityZone.Init` | 配置根节点、镜头和资源，挂接事件并调用运行时 `Start()`。走这条路径时避免外层再次 Start |
| 帧更新与释放 | `BaseBattleRoot.Update`、`OnDestroy` | 单人示范按毫秒执行 `battle.battle.BeginUpdate(ms)`、`battle.battle.Update()`、`battle.Update(ms)`。观察 LayerInit、ActorAdded 和 MessageReceived。退出释放 UnityZone，确认重进时没有旧事件 |

**启动了编辑器画面却没进战斗**　公共 `BattleBootstrap` 先检查 `-editor`，再检查 `-battle`。同时传入两者会优先走编辑器分支。对照启动日志里的 `GameMode =`、完整实参和最终加载的 Unity 场景。

**多出生点与阵营**　`SceneData.TryGetStartTestUnit` 默认按列表顺序找首个能解析主角的出生区，传了随机数对象才先打乱列表。多个出生点时，显式指定测试主角并核对运行实参。当前公共 `DoStartBattle` 将参数或出生区阵营读入局部变量 `_force`，默认 `CreateBattleRuntime` 传的是组件字段 `ActorForce`。角色、场景 ID 都对却进错出生区时，核对实际构造参数和项目覆写。

## 同一场景做三次对照

- **编辑器**　重开场景，选择“测试 → 运行游戏”（F5），或使用版本提供的“运行（UnityRuntime）”。外部预览检查 `u3d_runtime` 展开后的可执行文件、`{EditorRoot}`、`{SceneID}`、`{ActorTemplateID}`。查看[插件与预览链](../../deepeditor-project-integration/references/plugin-preview.md)。
- **Unity 调试**　看实际挂载组件、参数覆盖后的 ID、构造的运行时类型和 Layer 主角。核对测试改动、模型、碰撞和一次命中。缺少预览 Player 时先完成纯 C# 检查，单独报告仍缺的显示验证。
- **正式入口**　从玩家实际入口取场景、角色和模式，比较使用的工厂、模板版本、聚合包与场景文件。进入、结算、重新进入各查一次。预览成功只能证明这套预览配置，正式模式的选角、联网与入账分别取证。
