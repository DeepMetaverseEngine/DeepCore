# 战斗事件由谁监听、怎样执行、何时结束

先写一句可观察的规则，例如“第二波激活期间，指定区域最后一个敌人退出后，开始倒计时再开门”。圈出监听者、触发来源、条件、动作对象和监听结束时机。场景阶段通常归场景持有，单位的被动效果归单位或装备持有。同一个 UnitEventTemplate 可以绑定到场景或单位，两种绑定能访问的对象不同。

## 选绑定对象

| 数据挂在哪里 | 实际绑定入口 | 作用域与清理 |
| --- | --- | --- |
| 场景内联事件、场景引用的公共事件模板 | EditorScene 构造时创建 ZoneEventTriggerCollection，先装 Data.Host.Events，再从 Data.Events 的 ID 读取 UnitEventTemplate.Events；FirstUpdate 先绑定场景变量再 Start | 两种数据都在场景上下文运行。需要拿到单位时，从本次触发参数或显式查询取得。场景释放其事件集合。 |
| 运行中给场景追加公共事件 | `EditorScene.cs::BindUnitEvent` 克隆模板、创建 ZoneUnitEventTriggerCollection 并立即 Start | 保存集合句柄可单独 Unbind；按 ID 解绑会清空该 ID 的列表。BindUnitEventOnce 以字典是否存在键判断，清空列表后键仍可能存在，同场景再次调用 Once 会返回空。 |
| 单位绑定公共事件 | `InstanceUnit.EventTrigger.cs::BindUnitEvent` 按 ID 从单位 Cartridge 查模板，并按模板 ID 保存 UnitEventTriggerCollection | IsDuplicating 为真允许同 ID 多个实例；LearnUnitEvent 已有同 ID 时直接返回。RemoveBindEvent 可按实例或按 ID 移除，CleanBindEvents 清理整套。 |
| 单位、装备的技能、已施加的 Buff、持有的卡自带事件 | 各自把 CustomEvents 交给单位 BindCustomUnitEvent，生成 CustomUnitEventTriggerCollection。源码入口分别是 InstanceUnit.cs、InstanceUnit.Status.EquipSkill.cs、InstanceUnit.Status.EquipBuffAura.cs 和 UnitCartridge.cs | 由持有者保留集合句柄，释放技能、Buff 或卡时核对对应 RemoveCustomEvent。这里的绑定单位可以和攻击来源、Buff 施加者、命中目标不同。 |
| 战斗 UI | HostGUIForm 创建 GUIEventTriggerCollection，`EventArguments.cs` 的适配器用 form.BindingPlayer 和 form 建立上下文 | 校验触发的是哪个表单和玩家，UI 操作写入 Host 后再核对客户端反馈。 |

HostEventExecutorCollection.Start 先为所有非空节点创建适配器，建立名称索引，通知场景，再逐个 Start。名称重复时列表仍保留多个适配器，按名 GetEditEvent 只能取到索引指向的那个。在同一集合里做按名启停时使用唯一的事件名。

## 触发、条件、动作和取值

| 环节 | 运行时发生什么 | 制作与排查 |
| --- | --- | --- |
| Trigger | AbstractTrigger.StartListen 写入当前 Listener，再由具体 Listen 注册回调。回调填好 EventArguments 后调用 TestAndDoAction。 | 查具体监听的 C# 事件和注册时取的对象。例如 `Triggers.Flags.cs` 的 SpawnUnitRegionSpawned 订阅选定区域的 OnObjectSpawned，SpawnUnitRegionIsDone 订阅 OnSpawnOver。传错区域或监听建立时查不到区域，后续不会收到这条路径的通知。 |
| Value | 值在消费者调用 GetValueAs 时取出。可以是常量、运算、场景变量、选择的单位、触发参数或迭代对象。 | `EventArguments.cs` 区分绑定单位、TriggingUnit、TriggingCounterPart、TriggingFlag、TriggingBuffSender 等。检查具体触发器实际填了哪些字段。克隆触发参数会保留其中的实体引用；延迟执行前确认对象仍有效。 |
| Condition | 列表事件按顺序对所有非空条件 DoTest，遇到 false 就结束。图中的 ConditionAction 在执行到它时读取布尔值，并调用 Action 或 ElseAction。 | 必须满足的动作连到条件分支。在图中把下一个动作接到条件节点通用 NEXT，条件真假两种情况下都可能走到它。 |
| Action | 列表按保存的顺序逐项 Invoke。图按边执行，触发器的 CALL 接动作或另一触发器，动作的 NEXT 在 InvokeActionDone 时分派。 | 在 `Actions.cs::Invoke` 与具体 Run 上检查实际写入。启用 EventExecutor.ENABLE_TRACE 后可沿已执行的节点 GUID 排查。排查未触发时先看 Listener，再查条件和动作对象。 |

两种事件表示都可保存在 EventDataNode。图路径由 `ZoneEvent.cs::GetRuntimeBehavior` 组装。EventBehaviorAssembly 依次 Init、Bind、InitEnd，按 GUID 和端口连接；EventBehaviorExecutor.Start 初始化图的局部变量，为无上游入口的触发器注册监听。有上游入口的触发器在执行流抵达它时才 StartListen。EventExecutor.Start 还会为列表中的 EventTriggers 注册监听。一次回调走哪种执行逻辑取决于 args.Behavior。转换旧数据后，检查同一业务监听是否同时留在两种表示中。

**变量寿命。** 图的局部变量在图启动时初始化，存在该事件执行器上。列表路径在每次通过活跃检查后先清空局部表、重新计算初值，再测条件。跨事件共享的波号、阶段可用场景环境变量；各单位独有的连击数可用单位环境变量，单位写入节点另有 SyncToClient 参数。查 SceneEnvironment.Actions.cs、UnitEnvironment.Actions.cs 及对应 Values 文件。需要保存到下一局的值还要接项目存档。

## 计时、暂停与撤销

- 场景定时触发器按延时、周期或限定次数注册。EventExecutor 的 AddTimeDelaySEC、AddTimePeriodicSEC、AddTimeTaskSEC 转成毫秒，加入 Zone 计时器，同时把任务登记在当前执行器的 mTimes。TimeTaskMS.Update 按传入的时间步推进，一个长步可能积累多次回调。验收同时记录模拟时刻和触发次数。
- **用 DelayedAction 做延时效果时，把届时要做的动作放进 DelayAction 字段。** 它登记任务后立即从 Run 返回，普通 NEXT 可以在同次触发里继续执行。`Actions.Default.cs` 中名为 Wait 的节点会调用 Task.Delay(...).Wait() 阻塞调用线程，编辑器描述为“模拟卡顿”。
- EventDeactive 把 IsActive 置为 false，暂停已登记的计时器，TestAndDoAction 会略过新通知。重新激活会恢复计时。解除绑定则 Dispose 集合：先逐个 Stop，再 Dispose 执行器；通过 Listen(on, off) 注册的监听在 OnDisposed 解除，登记的 TimeTaskMS 也会被 Dispose。对项目自行订阅、排入其他队列或使用一次性回调的节点，须沿该节点自身的清理路径检查。
- 持有者刷新数据时，HostEventExecutorCollection.RefreshData 会看模板引用与 IsOriginal。运行中的原始模板换成另一份时 Stop → 替换 → Start，订阅和局部状态会重新创建；使用本地副本时走卡牌字段复制。要求跨刷新保留的进度，应有明确的场景或单位状态归属。

**最小验收。** 给同一事件做条件为真、为假、重复通知三次走读，再在倒计时到期前分别停用、恢复和解绑。记录场景/单位 ID、集合句柄、触发器、实际目标、分支、预定及实际执行时刻。开门、发奖或推进波次应能指出写状态的唯一分支。公共 GameOverAction 最终到 `InstanceZone.API.cs::GameOver`，同一场景只在 LastGameOver 为空时记录并发布结果；此前已经执行的奖励或刷新动作仍要各自处理重复通知。
