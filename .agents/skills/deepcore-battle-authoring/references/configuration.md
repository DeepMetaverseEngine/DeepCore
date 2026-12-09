# 配置如何进入一场战斗

定位问题时记下正在运行的场景 ID、加载入口和一个可观察的字段。以重力为例，应能从编辑器写入的配置追到本场 Host 的 `Gravity`。以下文件名和成员均可在公共源码中检索。

## 场景使用哪份配置

| 内容 | 装载和作用域 | 如何确认生效 |
| --- | --- | --- |
| `DefaultConfig`，基础运行参数 | 从散文件启动时，`EditorTemplates.cs::LoadCFG` 读 `config.xml`，以新建的 `Config` 作为缺省值。从聚合包启动时，`LoadAllTemplatesMeta` 从元数据赋值。建区时 `InstanceZone` 先取模板默认配置，有 `SceneData.OverrideConfig` 时整对象替换。Slave 的 `LayerZone` 也读取场景覆盖。 | 对照默认与场景各自的 `GLOBAL_GRAVITY` 和 `SYSTEM_FPS`。Host 构造时取前者赋给 `Gravity`，`ThreadBattle` 取有效 FPS。修改默认值后，已有覆盖对象的场景仍采用该对象的其他字段；新开两场分别有、无覆盖来比较。 |
| `DefaultExtCFG`，项目的通用扩展配置 | `config_ext.xml` 的接口为 `ICommonConfig`，缺省对象由 `ZoneDataFactory.CreateCommonCFG` 提供。建区时 `OverrideExtConfig` 可整份替换为本场的 `ExtCFG`。 | 找到实际消费字段的代码，确认它读 `Zone.ExtCFG` 还是 `Templates.DefaultExtConfig`。例如公共事件字段读取器 `Values.Fields.Ext.cs` 的实现直接读后者。给两份对象的同一字段填不同值，就能辨别读取路径。 |
| `GlobalCFG`，项目全局配置 | `config_global.xml` 对应 `IGlobalConfig`。数据工厂按注册类型构建缺省对象，装载器赋给 `TemplateManager.GlobalConfig`。项目经 `GlobalConfigAs<T>()` 等入口消费。 | 查项目的接口实现、工厂注册和字段读取点。仅在编辑器看到字段只能证明类型可编辑。场景构造中的两个覆盖分支分别处理基础与通用扩展配置。 |

同一份聚合元数据还装载 `ResourcePropertiesMap` 和 `CardAffects`。资源属性或词缀绑定更新后，应查当前进程从散文件还是聚合数据取得它们，再检查单位最终使用的资源或模板。

## 地块、体素与可走区域

`terrain_definition.xml` 的 `TerrainDefinitionMap.Brushes` 把 ARGB 值关联到名称、标签和 `MapBlockBrushFlag`。标志有 `NA`、`Walkable`、`Block`、`Safe`；`MapBlockBrush.IsBlock` 检查 Block 位，`TryGetMapBlockBrushByFlag` 则按完整标志相等查找。组合标志可能通过前者却匹配不到后者。按索引读取的事件也依赖画刷顺序。

`InstanceZone.Terrain.cs::InitTerrain` 先选择场景的 `OverrideTerrainDefinition` 或默认表，再以场景体素文件、区域数据和工厂创建体素世界，将有效配置的寻路步数上限传给寻路器。区域颜色的业务含义由消费该标记的规则决定。制作安全区时分别检查三件事：格子读到的 ARGB、该位置上的寻路结果、攻击规则是否根据区域拒绝伤害。三者可在同一坐标得到不同结果。

## 单位的状态怎样映射为动作

`unit_action_definition.xml` 的键是 `UnitActionStatus` 与可选的 `SubState`。每项的 `ActionQueue` 为一组显示帧，可指定播放时长、状态名、层、速度、循环、特效和声音。使用公共 Unity 表现实现时，`UnityZoneUnit.UnitActionStatus.cs::InitActionStatus` 先追加默认映射，再追加单位资源上的 `OverrideActionMap`，相同键以后追加的条目为准。

- 有明确子状态时，`UnitActionMap.GetAction` 查这个具体键。子状态为空时优先查空键，再取该状态组中的第一项。需要稳定的缺省动作时给该组配置空键。
- `GetOrCreateActionStatus` 对带显式名字的动作事件走自定义动作，对技能状态走专用 `SkillActionStatus`，其他状态才查映射，查不到时走自定义动作。验收待机替换时观察单位资源与状态键；验收一次攻击时另在 Host 记录技能关键帧和目标生命变化。

## 数据版本与跨场景连接

| 产物 | 生产者与读取者 | 诊断方法 |
| --- | --- | --- |
| 聚合数据 | `EditorTemplates.cs::SaveToMeta` 由当前模板集合生成 `data.bytes` 和 `data.bytes.xml`，启用压缩时另写压缩包。`LoadAllTemplatesMetaFromBin` 经解码将元数据灌入模板集合。 | 记录单文件、聚合 XML、消费端有效模板的同一字段。只有最后一个值能说明该局用到哪项改动。 |
| 资源版本 | 公共编辑器运行库 `EditorRuntime.cs` 汇集保存路径，对存在的文件计算摘要、大小及相对路径，再对清单文本求摘要，写到 `ver.md5` 首行。`EditorTemplates.cs::LoadResVersion` 把首行作为 `ResourceVersion`。 | 比较加载的数据根、版本首行和实际条目。判断某个文件是否进入这份版本，须查看生成清单；判断单局选了哪个模板仍需检查实例。 |
| 场景连接图 | 保存连接图后核对 `scene_graph.xml`。`EditorTemplates.cs::LoadSceneGraphData` 读出 `SceneGraphData`。`SceneMapNode.connect` 的每条边包含源旗标名及位置、目标场景 ID、目标旗标名及位置。 | 验收传送时先核对源节点上的有向边和目标旗标，再追项目的转场调用与到达位置。需要往返时分别核对两个方向。 |
