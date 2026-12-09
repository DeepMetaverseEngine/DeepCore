# Buff 怎样生效、叠层和结束

为每条规则记下接收者 Owner、来源 Sender、模板 ID、BuffLevel（传入等级）、OverlayLevel（同一槽位重复施加得到的层号）。实现主要在 `InstanceUnit.Status.EquipBuffAura.cs`。设计叠毒、护盾或加速前先回答：两名施放者是否应共享一个状态，同一人重施时是否应重置周期？

## 新增与重施

1. `AddBuff(LaunchBuff,…)` 先判 `LaunchPercent`，再从 **Sender** 的 Cartridge 按 ID 和等级取模板。公共 `UnitCartridge.cs::GetBuff` 优先取该单位的有效模板，再回退模板管理器；其默认实现只按 ID 查表。实例仍保留传入的 BuffLevel，供互斥和项目逻辑使用。
2. `AddBuff(TAddBuff)` 允许场景公式 `TryAddBuff(ref add)` 修改或拒绝请求。普通模板若 `LifeTimeMS <= 0` 且传入寿命为零，此处直接拒绝。计时用模板寿命或正的传入寿命，装备型另有规则。没有实例时，先核对这一步。
3. `TryRemoveExclusiveBuff` 先检查拒绝条件。相同 ID、相同存储槽，启用 `ExclusiveLevel` 时旧等级严格较高才拒绝。不同 ID 同属非零 `ExclusiveCatgory` 时，只要已有更高 `ExclusivePriority` 就拒绝整次添加；允许后会移除该组其他 ID，优先级相同也可替换。
4. 状态表先按模板 ID 分组。若 `IsDuplicating=false`，所有来源共享该 ID 的一个槽；为 true 时每个 SenderID 占一个槽。占用同一槽就以 `ByReplaced` 结束旧实例，建立新实例。旧实例带 `BuffOverlayAbility` 时将新层号设为 `min(旧层号 + 1, MaxOverlay)`。普通调用首次添加时结构体的层号默认为 **0**。即使达到上限，仍会重建状态。公共实现没有按层数自动乘伤害。
5. `EquipBuff.OnStart` 绑定自定义事件，通知公式、实例钩子和组件，然后应用内置能力，通知获得状态，按 `ClientVisible` 决定是否发给表现端。新实例有自己的关键帧队列、周期计时和有效期。仅延长现有状态时间可追 `AddLifeTimeMS`；需要“继续原周期”的玩法应明确采用何种路径。

## 时间轴、周期和结束帧

| 时机 | 实际执行 |
| --- | --- |
| 单位更新 | `EquipBuff.OnUpdate` 先累计本次间隔，弹出所有到期的 `KeyFrames`；再检查周期计时，触发 `HitKeyFrame`、实例 Tick、公式 Tick 和组件 Tick；随后运行更新钩子，最后检查终止。因此一次更新同时跨过末帧与寿命时，先处理已到时的帧。 |
| 周期 | `Timing.cs::Update` 仅在间隔为正时产生 Tick。`FirstTimeEnable` 让计时余量为零时的这次更新立即触发；恰好整除间隔后余量也会归零。大步长跨过多个间隔可使 `TotalTickCount` 增加多次，但 Buff 消费的是一次布尔返回，本次更新只执行一次 `HitKeyFrame`。模拟固定伤害时应记录每次进入回调的时刻和 TickCount。 |
| 单帧内容 | Host 的 `doKeyFrame` 依次处理 `Attack`（由 Sender 对 Owner 调用 DoHitAttack）、`Spell`（带 Buff 来源进入 BuffLaunchSpell）、`Item`（用模板 ID 调 Owner.UseItem）。规则文档称“UseItem”，实际保存字段为 Item。帧内 Effect 在 Slave 的 `LayerUnit.Status.cs` 按显示时间轴播放。 |
| 结束 | `OnEnd` 撤回自己持有的状态计时、缩放、技能或速度变化，再执行 `EndKeyFrame`、项目和公式结束钩子并解绑。替换路径也会执行结束帧和组件清理，但跳过一般的移除回调和停止同步消息。若结束帧有攻击，反复重施就可能反复执行它。 |

`IsTimeEnd` 先按配置检查 Sender 是否已禁用、Owner 是否已不活跃，再检查装备状态。运行实例 `IsEquip=true` 会跳过普通的寿命与来源技能停用检查；它仍可被前两项终止。普通状态可因来源技能停用或超时结束。单位死亡还会主动调用 `ClearBuffs`，跳过被动和装备状态，只对允许死亡移除且通过移除公式的普通状态执行清理。**死亡清理、自然更新到期与脚本移除的入口不同**，应检查结束原因。玩家的主动取消请求还会查 `IsCancelBySelf`。

## 五种内置能力分别由谁消费

| 能力 | 如何生效与撤销 | 验证 |
| --- | --- | --- |
| `BuffStateChangeAbility` | Host 为眩晕、隐身、无敌、免伤、沉默、锁移动分别加入计时句柄，结束时撤回自己的句柄。`LockMainStateAction` 可进入 `StateBuffAction` 并维持指定主、子动作。本版模板也声明霸体字段 `IsNoneBlock`，但公共 EquipBuff.OnStart 没有为它调用 SetNoneBlockTimeMS。 | 同时加两份沉默，移除一份后检查剩余句柄；做霸体时另查项目组件或动作状态的实现，并验证受击能否中断。 |
| `BuffSpeedChangeAbility` | 移速、施法/CD 速率、动作速率各自乘对应倍率，结束乘倒数。两个可共存的 0.8 倍效果会得到 0.64 倍；同槽重施则会先还原再应用。 | 以正倍率分别观察移动距离、CD 和动作命中帧。零倍率会遇到单位速率下限及结束时的倒数，定身应沿锁移动能力实现。 |
| `BuffEffectAbility` | 公共 Unity 表现从单个 `BindingEffect` 和 `BindingEffectList` 创建绑定特效，释放显示对象时停止。 | 查 `UnityZoneUnit.VisibleBuffStatus.cs::Start` 与对应释放路径。对照 Host 是否有实例、Slave 是否收到状态和模型上是否有特效。 |
| `BuffOverlayAbility` | 为同槽重复施加提供层号上限，Host 将层号随状态同步。每层加多少数值由公式、事件或项目组件决定。模板还可保存按层特效列表；使用它时应追到对应表现实现。 | 同一来源连续施加至上限后再施加一次，分别观察层号、剩余时间、下次周期和结束帧次数。 |
| `BuffAvatarChangeAbility` | 可换皮肤、部位外观、增加正的逻辑体型缩放，或重建单位的基础技能与附加技能，按 `UnitKeepSkillsID` 保留指定项。结束时恢复资源能力的皮肤、减去缩放并按单位规则重置技能。模型替换字段另需表现端消费。 | 两个变身重叠时检查退出顺序。这里恢复的是单位资源或技能配置，无法仅凭模板假定会逐层恢复上一外观。 |

扩展能力时，`BuffComponents.cs::Create` 按实际能力类型查已注册的运行组件。将它的 Start、Tick、Update 和 End 放进上面的生命周期，再以替换、死亡、超时分别走读一次。需要同范围传播给多个接收者时另查[光环规则](auras.md)。
