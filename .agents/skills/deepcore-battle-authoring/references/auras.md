# 光环的范围、来源与清理

一个光环有三组对象：持有 `EquipAura` 的 Owner、范围触发器当前看到的单位、每个接收者身上的 `EquipBuff`。三者都应记录对象 ID。光环的等级决定同一所有者能否升级光环；每条 `BindingBuffs` 的 BuffLevel 决定传给 Buff 的等级。

## 开启、进入与停止

1. `InstanceUnit.Status.EquipBuffAura.cs::LaunchAura` 的 LaunchAura 参数重载先判开启概率，经 Owner.Cartridge 查模板。每个单位按 AuraID 储存活动光环。首次需通过 `TryLaunchAura`；已有同 ID 时只允许更高等级通过公式后停旧建新。用相同等级重复施放不会刷新寿命。
2. 有正的 `LifeTimeMS` 才建到期计时。更新优先检查配置的来源技能停用和光环到期，通过后才把 Owner 的位置传给 `ViewTriggerSphereCenter.LookUpdate`。第一次脏检查或视野检查间隔触发时比较成员；单位可能在两次采样间穿过整个区域。实际几何是以 Owner 位置和 Range 为球，对目标腰部位置、阻挡半径构成的球求交。`Triggers.View.cs::Check` 和 `Collider.cs::Sphere_Touch_BlockBody` 是两个检查点。
3. 候选必须活跃，并通过场景公式 `IsExpectTarget(Owner, obj, ExpectTarget)`。这条路径使用目标关系，和普通攻击调用的 IsAttackable 条件不同。进入时逐条调用 `AddAuraBuff`，以光环 Owner 为 Sender 从其 Cartridge 取 Buff，传入来源技能及 `isEquip=true`。这个入口未逐条掷 LaunchBuff 的 LaunchPercent；普通 `AddBuff` 的寿命门槛、互斥和替换仍适用。例如非装备模板的寿命为零时，入场的装备覆盖也不会绕过添加门槛。之后才通知进入光环。观察到进入事件并不能证明每条 Buff 都成功创建。
4. 目标离开时逐条调用 `RemoveAuraBuff`，传入 BuffID、Owner.ObjectID，以 `OutAura` 请求移除，再通知离开。光环手动停止、到期或同 ID 升级会走 `EquipAura.Stop`：它遍历已看到的目标，逐条调 **RemoveBuff(buffID)**，以默认的代码移除原因删除第一个通过公式的匹配项，然后发出离开回调。它没有传 SenderID。Owner 释放时的 `cleanAura` 又是直接 Dispose；若依赖停止时的逐目标清理，应单独覆盖所有者离场路径。

## 两个来源重叠时怎样判断剩余效果

以下假定两个施放者 A、B 的光环引用同一 Buff 模板，目标一直存活，添加和移除公式均放行，进入顺序为 A 后 B。先从目标的实例列表记录每一份状态的 SenderID，再触发一种退出操作。

| 操作 | `IsDuplicating=false`（同 ID 共槽） | `IsDuplicating=true`（按来源分槽） |
| --- | --- | --- |
| B 进入已有 A 的目标 | B 替换 A，目标只保留标记为 B 的实例。 | A、B 各有一个实例。 |
| 目标走出 A，仍在 B 内 | 虽然传入 A 的 ID，BuffList.Get 在共槽模式读取键 0，可移除当前 B 的实例。持续停在 B 内通常不会再得到一次进入事件。 | 通过 A 的 ID 定位 A 的实例并移除；B 的贡献保留。 |
| 目标不动，停止 A 光环 | 可能移除 B 的共用实例。 | Stop 只传模板 ID，删除第一个允许移除的匹配项；应实测或检查剩余 SenderID，不能保证删掉 A。 |

另一个边界是**同一 Owner 的两个不同光环**都授予同一 BuffID。即使开启多来源分槽，其 SenderID 仍相同，两项效果会命中同一槽。需要“持续叠加、精确撤销各自贡献”时，先选择可区分的 BuffID，或者在项目中记录每项贡献的来源与引用次数，并分别验证自然离开、关闭、到期和所有者离场。显示端通过 `LayerUnit.Status.cs::DoLaunchAura` 和 DoStopAura 同步光环 ID、范围和时间，逻辑是否残留以接收者状态表为准。
