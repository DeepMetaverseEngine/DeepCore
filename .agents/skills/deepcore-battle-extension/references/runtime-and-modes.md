# 让一条规则在正确的场景执行

## 首个可玩的本地场景

新项目在共享程序集引用 `DeepMetaGame.Data`，本地运行入口引用 `DeepMetaGame.Host`、`DeepMetaGame.Slave` 和项目数据程序集。先按[类型扫描与 codec](messages-and-storage.md)生成覆盖公共模板、消息及项目扩展的序列化器。编辑器可通过 `GamePlugin` 装配同一组实现。下面以读取散文件和 JSON 表的开发入口为例，`GameBattleCodec` 是项目的 codec 包装，`GameZone…Factory` 是项目选定的工厂类型，`dataDir` 是含场景文件的编辑器 **data 目录**。

```csharp
// 采用 REF 生成时，实例化项目输出的类型创建器
new ReflectionTypes();
// 本例的表格是 JSON 散表
new NewtonJsonTemplateLoader(true);
TemplateDataCenter.ENABLE_LOAD_FROM_BIN = false;
ZoneDataFactory.Codec = new GameBattleCodec();
var dataFactory = new GameZoneDataFactory();
var hostFactory = new GameZoneHostFactory();
var slaveFactory = new GameZoneSlaveFactory();
var templates = dataFactory.CreateEditorTemplates(dataDir, false);
templates.LoadAllTemplates();
var scene = templates.LoadScene(sceneId);
var battle = new LocalBattleSinglePlay(templates, hostFactory, slaveFactory, scene,
    actorTemplateID: actorTemplateId);
battle.Start();

// 接到项目的更新循环，每帧调用，间隔单位为毫秒
battle.BeginUpdate(elapsedMilliseconds);
battle.Update();
```

`LocalBattle.Start` 经 `LocalBattlePlay.CreateZone` 和 `ZoneHostFactory.CreateZone` 建区，向 Layer 排入 `ClientEnterScene`。`LocalBattleSinglePlay` 在后续更新中从带 `PlayerStartAbilityData` 的出生区域创建主角。若没有可操控角色，核对 `START_Force`、主角模板 ID 和更新循环。发布时使用项目自己的表格式、模板包和加载入口。

**打一击验证接线。** 给主角装备带直接攻击关键帧的技能，将敌对目标放在射程内。等 `battle.Layer.Actor` 和目标的 `LayerUnit` 出现，订阅目标的 `OnHPChanged`，以参数中的新生命值刷新血条或测试文本。通过 `battle.Layer.Actor.SendUnitLaunchSkill(skillId, target.ObjectID)` 发一次指令。检查 Host 的 `DoHitAttack`、目标实际扣血、同一对象的客户端回调和显示值，再用不符合过滤条件的目标验证。运行循环由已有宿主驱动时沿用它，退出场景时解绑订阅并释放战斗实例。

## 公共 Host 还是模式组件

| 规则适用范围 | 写在何处 | 接入框架的位置 |
| --- | --- | --- |
| 项目多个模式共用的行为 | 项目的公共 Host，例如共享场景基类、公式、单位、Buff、法术 | `EditorScene`／`InstanceZone` 派生类或 `ZoneHostFactory` 的相应创建方法。保留已有实例的生命周期、回收和默认分派。 |
| 同一场景体系中可选的一项能力 | 项目的场景或单位组件 | 建区时读取 Ability 或表行，条件满足才安装组件。在初始化时订阅相应事件，在释放时解绑，把本局状态保存在所属实例上。 |
| 有专用的单位创建、胜负条件或运行入口的一整套玩法 | 模式自己的场景和单位类，可放在独立程序集 | 在项目 Host 工厂覆盖 `CreateEditorScene` 选择场景。若本地玩家、输入或战斗结束流程也有差异，再选择对应的 `LocalBattle` 派生运行时。 |

**共享公式。** `InstanceZone` 在构造时调用自己的 `CreateFormula()`，默认委托给 `HostFactory.CreateFormula(this)`。受击时 `InstanceUnit` 调用 `Parent.Formula.OnHit(...)`。因此改公式要检查目标场景最终返回了哪个实例。Rogue 把公式放在 `Rogue.Battle/Host`，Dragon 选用 `RogueZoneFormula`，PVP 选用自己的 `PVPZoneFormula`。在公式里读项目攻击属性，在 Host 记录输入、返回伤害与实际生命变化。

**模式分派。** Rogue 的 `RogueZoneHostFactory.CreateEditorScene` 先检查 Home 标记，再检查 PVP 标记，其余场景默认进入 Dragon。Home 创建建筑和家园宠物，PVP 创建自己的参战单位并安装拖放组件。Dragon 根据单位属性创建龙头、龙身等实例。它们都复用 `RogueZone`。另一个项目应按自己的入口说明无标记场景进入哪个模式，多标记是否允许，以及旧场景如何进入原模式。模式专属类型由装配工厂引用，共享战斗层对公共基类或接口编程。

### 指定敌人死亡增加关卡进度

1. 在关卡表定义触发条件或枚举值，通过场景上的关卡键取行。Rogue 由 `RogueStageAbility.stageId` 找到表行，`RogueDragonZone` 在有效关卡安装 `RogueDragonZoneComponent`。
2. 在组件的 `OnInit` 读取 `T_Stage.ResultType`，订阅 `Zone.OnUnitDead`。死亡回调筛选目标并更新 Host 进度。Rogue 的 `SetEnvironmentVar(StageProgress, ...)` 是进度写入点。若需求还包括结束战斗，继续定位实际触发 `GameOver` 的规则。新增事件节点时在 `ZoneEventTriggerAdapter.cs` 查 `ZoneEventTriggerCollection.CreateAdapter` 或 `ZoneUnitEventTriggerCollection.CreateAdapter`，确定场景或单位作用域。
3. 在满足完成条件的 Host 分支调用 `InstanceZone.GameOver(winForce, reason)`，也可在场景里接[事件节点 GameOverAction](../../deepcore-battle-authoring/references/events.md)。框架只在 `LastGameOver` 为空时发布 `GameOverEvent`。Slave 的 `LayerZone.GameOver` 回调提供胜利阵营和原因，让项目视图据此打开结果界面。若界面打开就需要明细，可用接收端 codec 已注册的扩展数据随 `GameOver` 一并发送，在回调中读 `layer.LastGameOver.ExtandData`。使用独立[补充通知](messages-and-storage.md)时，要在取结算快照前收到明细，或让界面在稍后到达时补齐。
4. 用应计入和应忽略的目标比较进度，用最后一个匹配目标验证只产生一次最终结果。重复死亡通知、零目标、旧关卡缺省值分别按该模式约定检查。若另有发奖动作，再核对奖励只记一次。已有环境变量可继续负责展示进行中的进度。

## Slave 状态与最终表现

`ZoneSlaveFactory.CreateClientZoneLayer` 创建 `LayerZone`，工厂也可为客户端单位、法术等创建项目派生对象。需要维护跨视图的战斗镜像时扩展 Layer。UI、音效和特效则沿当前客户端的订阅者去找。让 Host 决定一次命中或结算的结果，视图读取同步值并表现。

Rogue 的 `Rogue.Battle/Slave/RogueZoneSlave` 只调用基类构造函数。真正消费结算附加数据的是共享客户端 `RogueBattleView`，它订阅 `Layer.MessageReceived`，收到 `RogueBattleCustomDataNotify` 后复制所需字段。Unity 里的具体视图还可监听场景事件。仿照这个链条，为项目确定谁订阅、谁持有状态、何时解除订阅。退出再进入同一场景，触发一次事件应只有一次反馈。

模式验收要走两条实际入口。编辑器可以有专用 `CreatePreviewBattle`，正式客户端可从另一处构造模式运行时。对同一场景分别记录主角、场景类型和一项规则结果，预览进程和参数的定位见[项目插件与预览链](../../deepeditor-project-integration/references/plugin-preview.md)。
