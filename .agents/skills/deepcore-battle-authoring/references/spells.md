# 法术的发射、命中与销毁

制作投射物时先选[运动与判定形状](spell-motion.md)，再选触发方式。一次发射请求、一次空间接触、一次攻击成功和一次法术移除是四个不同的观察点。持续区域、穿透弹与接触爆炸都可使用相同的几何形状。

## 谁发出这一枚法术

- `LaunchSpell` 描述一次发射的模板 ID、概率、数量、阵形、起点和目标选择；`SpellTemplate` 描述创建出的实例如何运行。`InstanceZone.UnitAttack.cs::SkillLaunchSpell` 先判发射概率，从施放单位的 Cartridge 取法术，检查数量为正及公式允许发射，再准备 `TAddSpell`。记录原始施放单位 `LauncherOwner`、本次发射源 `Sender`、目标对象和单独传入的目标点。连锁的 Sender 可以是上一枚法术，攻击仍使用 LauncherOwner 及其阵营。
- `StartLaunchSpellPosType` 先发第一批，同时满足 `RepeatCount > 0` 与 `RepeatIntervalMS > 0` 时才安排后续批次，定时回调重新取起点与方向。默认单发分支每批只创建一个，即便 Count 更大。横排、扇形、环形与随机发射有各自的数量及位置计算。技能发射节点还可递归处理 `SubSpells`。验证连射应数实际实例 ID 和出生时刻。
- `InstanceZone.Objects.cs::AddSpell` 检查 sender 和模板，处理自动选敌；标为 `IsNeedTarget` 的类型在目标为空时拒绝创建，包括 Missile、BindingTarget、SelectTarget、Chain、AOE_BindingTarget。创建后绑定目标和链上下文，定位及 `TryAddSpell` 成功才加入对象表。ClientVisible 决定是否发送出生显示消息。实例将关键帧入队并通过数据工厂选择 Host 运动实现。
- **嵌套与上限**。`SpellLaunchSpell` 沿父法术的链上下文再次检查。`AddUnit.cs::TryLaunch` 只为与链起始 SpellID 相同的发射递增层数，第一次同 ID 发射也占一层。达到上限时走当前发射节点的 `FinalChainSpell`（如有）；其他 ID 的发射可通过而不消耗这个计数。对于 A → B → A，应将两条边和最终分支一起走读。链中排除已选单位、继承上次伤害目标和每枚子弹的命中计数各有独立数据。

## Host 在何时运行关键帧

`InstanceSpell.New.cs::onUpdate` 在暂停时返回。正常更新先视情况尝试重选失效目标，保存上一位置，推进运动，再按结束标志分支。活动法术进入 `updateKeyFrames`。若 `NoTouchTimeMS` 尚未到期，该方法提前返回，时间轴、接触和间隔计时都会等到开放判定后才处理；运动与外层寿命检查仍继续。已到期的时间轴帧可在第一次开放判定的更新中集中弹出。

| 制作意图 | 填哪个字段 | 何时触发、如何去重 |
| --- | --- | --- |
| 第 N 毫秒做一件事 | `KeyFrames[].FrameMS` | 用法术自己的 `PassTimeMS` 弹出到点帧。对区域法术，即使区域无目标，帧内子法术和召唤仍可执行；需要先碰到目标才触发时应选接触分支。 |
| 穿透，每个目标成功受击一次 | `HitOnExplosion=false`、`HitIntervalMS=0`、`HitIntervalKeyFrame` | 区域或范围内的单目标路径会过滤已记入命中表的对象。写入通常依赖该帧的 Attack 成功。只有特效或子法术的帧可能对同一对象反复触发。`CleanHitIntervalMS>0` 时，已记录的时间加该值严格小于当前场景时间后才清除，之后可再次命中。 |
| 区域每隔 N 毫秒生效 | `HitOnExplosion=false`、正的 `HitIntervalMS`、`HitIntervalKeyFrame` | 间隔计时属于法术实例，处在同一区域的单位共享节拍；到点按当时位置重新取候选。进入区域的时刻不会给该单位新开一个计时器。编辑器的 `IntervalHitKeyFrame` 和 `OnceHitKeyFrame` 是同一底层字段的两个属性入口。 |
| 接触就爆炸并结束 | `HitOnExplosion=true`、`HitOnExplosionKeyFrame` | 普通区域分支在一次有效扫描中有合格候选就分派爆炸并 `Finish(false)`，即使爆炸帧没造成伤害也可结束。不要把间隔帧再算一次；对应代码走互斥分支。导弹、炮弹和接触地图有各自入口。 |
| 结束时生成残留物 | `LastKeyFrame` | 正常结束分支在延迟销毁到期后、移除前用 `affectToDummy` 执行，可放特效、法术、召唤。它没有 Attack 消费者。显式立即移除绕过这一分支。 |

## 同一关键帧在不同入口的效果

| 执行路径 | 消费字段与顺序 | 容易遗漏的条件 |
| --- | --- | --- |
| `affectToSingle` | Effect → Attack → Spell → Summon | 达到总命中上限会跳过整帧。在目标公式通过且 `DoHitAttack` 成功后登记命中时间、增加计数，触发首次命中及本次命中回调。子法术可使用当前命中对象。 |
| `affectToMulti` | 可选 Effect → 对候选集 Attack → 一次 Spell → 一次 Summon | 先按剩余总次数截断列表，`UnitAttackDirect` 剔除实际未命中的单位。子法术按调用触发一次，候选有多个时也只走一次；首个剩余候选可决定反射方向。区域时间轴和正间隔分支传入 `effect=false`，该 Host 调用不会发帧内特效消息。表现层的时间轴需单独核对。 |
| `affectToMap`、`affectToDummy` | 可选 Effect → Spell → Summon | 两者均无直接单位攻击。撞墙分支还能把反射方向传给子法术。要做“撞墙也伤到旁边的单位”，可由此发出具有范围攻击的子法术。 |

`MaxAffectUnit` 限制一次区域查询的候选数，超出时按 `FilterAffect` 交公式排序再裁剪。`MaxHitCount` 约束本枚法术累计成功受击次数，零表示不设该上限。一次扫描可以打多个对象，也可能发现对象但无伤害。观测时分别记录候选 ID、每次成功受击的 ID、累计计数和首次命中回调。

## 哪条路径结束了法术

活动分支处理完关键帧后按顺序检查总命中上限、寿命及地图接触。寿命为正时比较经过时间；非正时检查 Sender 是否存在且启用。`MapBlockExplosion` 位于同一条条件链末尾，只有正寿命且尚未到期、未先达到命中上限时才到达。入场时记下初始地图接触状态，此后从“未接触”变成“接触”才触发地图爆炸帧。

`Finish(false)` 标记结束，正的 `DestoryTimeMS` 可延迟移除。结束分支对 Cannon 有单独处理：若尚未有成功命中，会查询落点范围并执行爆炸帧。配置了延迟移除且一直没有成功攻击时，该检查可跨多次更新，验收时留意只有子法术或召唤的落地帧。`Finish(true)` 直接移除对象。移除回调若启用 `StopBindingSkillOnRemoved`，会中断原施放者**当时正在执行**的技能。要求精确中止某个技能时，应核对实例退出时的施放者状态。

**验收一个持续区。** 选择静止圆形、足够长的正寿命、500 ms 命中间隔、无总次数上限。在首个有效节拍前让 A 入区，第二个节拍前让 B 入区并让 A 离开。按更新记录两次候选及实际受击者。保留位置和目标，改为零间隔再走读：A 留在区内能否再次受击取决于命中表及清除时间。用离区又重入的 A 检查跨节拍和跨进入的区别。
