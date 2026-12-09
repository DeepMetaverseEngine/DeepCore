# 把一条战斗规则接成可执行的事件图

1. **选保存对象。** 场景内联图在 SceneEventEditor 写回 SceneData.Host.Events；场景引用可复用事件时在 SceneData.Events 保存模板 ID，另开该模板编辑。UnitEventEditor 写回 UnitEventTemplate.Events，UnitCustomEventEditor 写回所属模板的 CustomEvents，GUIEventEditor 写回 GUI 模板的 Events。开始编辑前记下类型和 ID，避免改到同名的另一份事件。
2. **连接执行端口。** 先放能观察到的触发器，把 CALL 连到动作的 ENTRY。需要过滤时，先接 ConditionAction，再从 Action 或 ElseAction 连对应的效果。动作不分条件继续时才连 NEXT。下游如果接的是触发器，流程到达时会开始监听它。循环走到同一监听入口时，检查是否会多订阅一次。
3. **连接数据端口。** 给每个必需输入指定常量、上下文取值或其他值节点。如“玩家进入区域后给该玩家增益”，区域是监听对象，出现的单位来自触发参数，Buff ID 和等级是动作参数。在 UI 图中使用绑定玩家时确认表单确实有 BindingPlayer。在场景图中使用“绑定单位”时，核对是否应改为“触发单位”。
4. **保存并重开。** 保存当前编辑项、环境变量和事件树，再保存所属模板或场景。重开检查 Active、具体节点类型、常量、NextGUID、OwnerFieldName 和 NextFieldName。按 GUID 和端口还原连接关系，画布坐标与 XML 节点排列只描述编辑布局和存储顺序。
5. **沿第一条断边定位问题。** 从一个无上游入口的触发器出发，沿有效 CALL 到条件或动作，再沿具体值的输入反查输出。空白端口可以保留，玩法用到的端口必须能解析到相应 GUID 和类型。动态 CLR 节点缺失时检查实际加载程序集和 XML 重读结果；公共旧式触发器、动作的 XML 转换器在特定反序列化失败时会保留为 CommentTrigger、CommentAction，画布能重开也可能没有可执行行为。

对已有事件，先检查 Behavior.Nodes 以及 Triggers/Conditions/Actions 两组内容。迁移前后分别统计一次通知会进入几条执行路径。跟踪保存、导出与宿主读盘时可对照[内容生产与加载](content-lifecycle.md)。运行行为详见[绑定、执行与解绑](../../deepcore-battle-authoring/references/events.md)。
