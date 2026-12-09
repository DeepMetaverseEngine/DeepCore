# 场景对象怎样进入战斗

制作关卡时先决定对象的身份。供脚本按名字寻找的出生区、路标和门是场景标记。需要生命值、阵营、死亡和掉落的对象走单位生命周期。单模板的保存、聚合数据和运行时加载入口见[内容读写链](../../deepeditor-content-workflow/references/content-lifecycle.md)。

| 编辑的数据 | Host 做什么 | 制作时检查什么 |
| --- | --- | --- |
| Points、Regions、Decorations、Areas | `EditorScene.cs::InitEditorObjects` 先建立可按名查找的标记，再初始化绑定能力并调用 InitNexts 解析连线。逻辑关闭的标记也能按名找到。 | 保存后重开，按 Name 核对出生区、起点和终点。标记重名会导致注册失败，改名还要修改字符串引用。 |
| Units | `EditorScene.cs::AddEditUnit` 仅为启用且能解析 UnitTemplateID 的记录创建单位。位置、方向、阵营、等级、覆盖类型、标记及属性可以来自摆放记录。CopyDecorationShape 按装饰名取位置、方向与形状。 | 追到 TAddUnit 和最后创建的实例。设置 StartPointName 时按名字找 ZoneWayPoint，首次激活再 StartAttackTo；名字填写错误也会错过无起点时的 MainStatus 分支。 |
| Items | `EditorScene.cs::AddEditItem` 读取启用记录的物品模板和位置，生成场景里的物品。 | 场景初始即应存在的钥匙用摆放物，周期补给用刷新能力，击杀掉落从单位死亡链进入。三条路径分别验证。[物品规则](items.md) |
| 玩家出生 | InitEditRegion 把 PlayerStartAbilityData 按 START_Force 加入出生区。GetEditStartRegion 选择该阵营首个启用区域。TryGetTestUnit 另读测试主角与等级。 | 分别确认测试主角模板、正式宿主实际送入的主角、所选阵营与出生区。 |

**路点与巡逻。** 在 `InstanceFlag._.cs::InitNexts`，每个 NextNames 指向邻接标记；A 写 B 只建立 A 到 B 的边。名字无法解析会记警告。普通 AI 通过 PopRandomNext 在候选边中排除刚来的点，目标是路点时用其 NextPercent 作权重，最小为 1。零权重也可能被选中。沿 `InstanceUnit.StateMachine.AI.cs::PopNextPos` 查实际下一站；带停留能力的点可在配置的毫秒区间内随机等待。项目能覆盖 StartAttackTo，改用样条轨迹；这时须查看实际移动组件是否读取权重、停留和路点到达回调。验证单向死路、岔路和回程要分别摆点。

**进区与传送。** ZoneRegion 根据形状、方向和高度建立检测体，也为刷新提供位置。其 onUpdate 在标记活动、启用且存在本地进入或离开监听时扫描，由 OnUnitEnter、OnUnitLeave 通知监听者及场景。制作一次性触发时同时检查订阅、阵营过滤和重复进入。`Ability.Trasport.cs::TransportUnitAbility` 启动时先解析目的标记，再订阅源区域；进入后检查对象状态、类型、阵营与可选筛选，传送至目的位置。场景间传送还要经过玩家就绪检查和项目换图回调。ZoneArea 有另一条路径，当前公共源码中 BindMapBlock 的格子绑定和空间通道的换区派发未启用。要用 Area 触发，先找到目标项目实际派发进入事件的位置。

**障碍、建筑和可破坏的门。** `InstanceFlag.Decoration.cs` 中启用带 Blockable 与有效形状的装饰会调用 FillMapBlockByShape，关闭时移去占格。Slave 的对应更新见 LayerFlags.cs。VoxelAstar 与 SceneTerrainAstar 按格子集合增删，无逐障碍计数；两面墙覆盖同格时，应实际核对关掉一面后的寻路。其他寻路实现可能不处理此写入。用模型可见性、寻路格及活单位能否穿过三项分别验收。

受击门可以用 TYPE_BUILDING。工厂创建 InstanceBuilding，身体大小和 NoTouch 影响静态阻挡，实例同时拥有单位的受击及死亡链。若另摆装饰封路，把死亡事件接到 `Actions.Flags.cs::FlagCloseAction` 并指定装饰名；CopyDecorationShape 只复制几何，没有解除原装饰占格的效果。放一个能打门的敌人，检查命中和死亡、关门标记、重新寻路、重复通知及场景重进。装饰自身没有单位生命值。[单位生命周期](units.md)

**相机与表现。** 含相机能力的标记由表现侧读取。`UnityZone.Camera.cs::InitCamera` 消费焦点、观察目标和相机位置。Host 能按名找到这些标记，只能证明场景数据已载入；镜头是否切换应在装有对应表现与相机工厂的客户端观察。刷新与清场的判断见[刷新器运行规则](spawns.md)。
