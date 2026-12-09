# 一次技能施放如何执行

把技能拆成四个可单独观察的时刻：Host 接受施放请求、正式开始动作、执行命中帧、目标发生变化。以下顺序来自公共 `InstanceUnit`。项目可覆盖施放公式、装备技能状态与单位回调。

## 请求、扣费与冷却

1. **接受请求**。`InstanceUnit.Skill.cs::LaunchSkill` 用目标对象 ID 查本场实例。死亡、缺少装备技能，或沉默时尝试施放基础技能以外的技能，都会提前返回。若参数要求 `BlockCurrentSkill`，它在检查新技能的沉默、距离、资源之前先中止当前动作。做连招时要覆盖“旧招已停、新招被拒绝”的情形。
2. **检查资格**。单位的施放钩子和场景的 `TryLaunchSkill` 均可拒绝。`InstanceUnit.Status.EquipSkill.cs::TryLaunch` 检查装备技能是否激活、HP 和 MP 是否分别大于等于消耗值，以及冷却或动作是否已就绪。`StateSkill.tryLaunch` 要求动作队列非空并再查距离。若第一段需要冲向目标，还须能寻到路径，且其长度在该段时长和移动速度所能覆盖的距离内。距离开关对单体与区域有不同效果，见[命中形状](attack-shapes.md)。
3. **吟唱与正式发动**。`ChantTimeMS > 0` 时先发吟唱事件，并在每次 Host 更新中复查目标距离，按模拟毫秒推进。吟唱未结束便失去所需距离或被打断，可在扣费前结束。零吟唱则在进入状态时直接发动。`InstanceUnit.StateMachine.Skill.cs::beginLaunch` 先调用装备技能的 `Launch`，再经回调进入 `InstanceUnit.Skill.cs::OnOverLaunchSkill` 扣 HP 与 MP，发送包含动作索引、速度与目标的 `UnitLaunchSkillEvent`，开始第一段。检查扣费应观察这个回调；检查扣血应观察后面的攻击帧与伤害公式。
4. **再次可用**。普通模式在正式发动时清零经过时间并开始 CD，默认时长来自 `CoolDownMS`。每次装备技能更新按“更新间隔 × 技能 FastCastRate × 单位 FastCastRate”累加，达到总 CD 时解除。禁用并暂停的装备技能会停止计时。`IsCoolDownWithAction` 模式改用当前动作状态判断就绪：状态已清空、已结束或已开放技能取消窗口时，`IsDone` 才允许再次施放。项目仍可另设条件。动作播放速率与 CD 速率是两组独立的参数。

## 动作时钟与打断

- 一个 `UnitActionData` 的 `TotalTimeMS` 直接取 `Action.TimeMS`。普通模式顺次播放整个 `ActionQueue`。`IsSingleAction` 每次施放只取当前索引的一段；自动推进时，`EquipSkill.NextAction` 用上次停止后的间隔、动作或 CD 时长及 `SingleActionCoolDownMS` 判断递增并取模，超出连段窗口回到第 0 段。项目也可显式指定索引。
- `nextAction` 将本段时间置零，加入本段关键帧并装入该段的取消、转向、碰撞和控制标志。`OnUpdate` 按“更新间隔 × 装备动作速率 × 单位动作速率”推进，正的模板 `ActionSpeedRate` 已乘入装备动作速率。一个更新可跨过多个关键帧，`KeyFrames.cs::PopKeyFrames` 按时间取出所有 `FrameMS <= 已过时间` 的帧。相同毫秒的独立帧只有时间排序，没有第二排序键。需要先改目标再攻击可放在同一个关键帧对象。
- 每段通常在到达时长后切换，也可能因冲到目标或身体攻击命中提前切段。当前实现切段时对待执行帧列表调用 `AddRange`，未在这里清空旧帧；新段时间又从零开始。设计提前切段时应避免留下具有副作用的晚帧，或用提前结束的短段与足够长的下一段检查是否串段。单纯缩短动画资源的时长不会修改 Host 状态机。
- `InstanceUnit.StateMachine.Skill.cs::OnBlock` 在吟唱或动作已结束时允许换状态。通常，死亡、眩晕、强制状态可以打断；普通受击在当前动作霸体时被阻止；新技能可借反击标志、严格更高的优先级或当前技能取消窗口打断；其他状态看移动取消窗口。显式 `CancelSkill` 则要求当前技能 ID 匹配且模板允许手动撤销。动作退出发出结束回调与停止消息。要验证前后摇，分别在窗口前、窗口内请求换招。

## 同一个关键帧上的执行顺序

下列字段都是可选项。Host 的 `InstanceUnit.StateMachine.Skill.cs::doKeyFrame` 逐项检查，所以一次挥击可以同时造成直接伤害并产生一个独立法术。

| 顺序 | 字段 | Host 的操作与观察点 |
| --- | --- | --- |
| 1 | `ChangeStatus` | 用帧值更新移动或技能可取消、无碰撞、朝向目标、可控移动与转向。当前 Host 的霸体、隐身两项在这里重新取**动作段**的标志并按剩余时间设置。Slave 相应字段的读取见 `LayerUnit.Skill.cs`。用 Host 状态验证取消或霸体窗口。 |
| 2 | `ChangeTarget` | 通过 `SeekSkillAttackableUnit` 重选并更新目标 ID，可选更改朝向和目标点。无候选时清目标 ID。后续同帧的单体攻击会看到更新后的目标。 |
| 3 | `Effect` | 发出施放单位的 `UnitEffectEvent`，供表现层播放。观察者能看见特效并不能说明命中。 |
| 4 | `Attack` | 立即用本段有效形状求目标。单体走 `UnitAttackSingle`，区域攻击先求候选集合再走 `UnitAttackDirect`。伤害和受击状态继续追到目标的 `DoHitAttack`。 |
| 5 | `Spell` | 把施放状态与发射配置交给 `SkillLaunchSpell`。发射概率、模板和数量等条件决定创建结果，后续由法术自己运动和判定。分别记录发射者、法术实例与目标。 |
| 6 | `Summon` | 缺少指定落点时以单位当前位置为起点。有合法目标点时，超出施放半径的水平坐标会被拉回边界，再进入 `UnitSummonUnit`。观察新单位及召唤关系。 |
| 7 | `SelfBuff` | 以施放者作为 Buff 接收者和来源调用 `AddBuff`。同帧的直接攻击已在此前分派。若该状态要增强此次打击，应让它在更早的帧生效，并核对公式的取值时机。 |
| 8 | `SelfAura` | 在施放者上调用 `LaunchAura`。哪些单位获得效果由光环自己的范围和绑定状态决定。 |
| 9 | `Move` | 开始或替换受控位移。由 Host 控制时按配置启动，指定目标且启用接触时可设置阻挡目标。观察各 Host 帧的位置与碰撞。 |
| 10 | `Blink` | 可发起点特效，再执行 `MoveBlink`、强制同步位置、发终点特效。同帧直接攻击发生在闪现之前。需要落地攻击时应放到后续帧。 |

`CustomAction` 继承自基础关键帧。`LayerUnit.Skill.cs` 的播放路径把它交给 `DoKeyFrameCustomAction`；上表的 Host 分派没有相同调用。自定义伤害应有可定位的 Host 消费者。美术动作驱动显示，影响玩法的位移应进入模拟，验收时分别查看 Host 坐标与表现端落脚点。

**走读一个前摇。** 设吟唱 200 ms、动作 600 ms、打击帧 300 ms，速率均为 1。在吟唱中打断，观察未进入 `beginLaunch`；发动后但打击帧前打断，观察已扣费、普通 CD 已启而目标尚未被此帧命中；让动作完整执行，再记录命中时的目标、位置与公式结果。实际回调会对齐模拟更新，验收以事件顺序和跨过阈值的更新为准。
