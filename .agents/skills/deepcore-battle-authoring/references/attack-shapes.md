# 近战攻击帧怎样选中目标

`Template.Skill.cs` 中技能级 `AttackShape` 供所有动作共用。某段设置 `OverrideAttackShape` 时，`InstanceUnit.StateMachine.Skill.cs::doHitAttack` 在这段的攻击帧使用覆盖值。下面描述其实际调用的 `AttackRangeHelper.cs::GetShapeAttackable` 空间查询重载。对预先给定的单位列表筛选、法术移动时的扫掠各有另外的入口。

## 先确定攻击原点和大小

区域形状的基点取攻击帧执行时的单位位置，再沿当前朝向移动 `OffsetRadius`。半径或纵向长度取“单位阻挡半径 + 形状 AttackRange × 单位逻辑缩放”，宽度为 `StripWide × 单位逻辑缩放`，高度取单位有效身高。技能模板上的 `BodyScale` 用于动作期间显示缩放。把施放者朝向调转或让目标站上更高的平台，能区分平面示意图与 Host 三维命中。

| 技能形状 | 空间查询 | 适合用来复查的布置 |
| --- | --- | --- |
| `Single` | 单独取当前锁定单位，复查 `CheckTargetRange(true)`，再经场景目标公式。模板开启 `AttackMustBeInRange` 且默认形状为 Single 时，在施放和命中时用三维距离与目标受击半径判断；关闭时命中复查走圆柱与受击体相交。 | 让同阵营与敌方角色交错经过，观察被锁定者的 ID。默认形状和动作覆盖不同时，还要核对距离检查读取的模板级形状。 |
| `Round` | 以原点为中心的圆柱对单位受击体求交。 | 正前与正后放等距的两个合格目标，再改变其中一个的高度。 |
| `Fan` | 以当前朝向为中线，两侧各展开 `AttackAngle / 2`。底层存弧度，编辑器的 `AttackAngle360` 提供角度换算。 | 在扇形边沿内外各放一个小目标。 |
| `Strip`、`StripRay` | 前者的胶囊中心线在原点前后各展开半长；后者从原点向前延伸全长。胶囊的圆端半径为宽度的一半。 | 比较身后半程与远端圆角处的目标。 |
| `StripRayTouchEnd` | 与向前胶囊射线使用相同候选查询；候选多于一个时按 `ObjectBodySorterNearest` 排序并只留第一项。 | 射线上放两个敌人，再把近处对象改为友方，观察过滤后的首个命中对象。 |
| `RectStrip`、`RectStripRay` | 使用矩形条带，有平直端面。前者居中，后者从原点沿朝向伸出。 | 在端面外、相邻胶囊圆端能覆盖处放一目标，比较两种形状。 |
| `WideStrip` | 本版近战查询调用居中的矩形条带，并交换纵向长度与宽度，形成横扫。 | 正前方、左右两侧和条带角落各放目标，用角落检查横向矩形的边界。 |
| `Circle` | 外圆先做圆柱相交与目标公式检查。有效半径大于宽度时，内半径为两者之差。此实现若目标受击半径大于内半径直接接受，否则排除与内圆接触的目标（`CMath.cs::IncludeRoundRound` 在这里按两半径之和计算）。宽度达到外半径时退化为实心圆柱。 | 在内圆中心、紧贴内缘、环带中间分别放目标，再用大体型目标重复，同一中心点可能得到不同结果。 |

`LineToTarget`、`LineToStart`、`LineToSender` 以及 `LineToTargetPos` 存在于公共 `Misc.AttackShape`，技能编辑字段 `UnitActionData.AttackShape.Shape` 列出的十种值见上表。制作激光、绳索、回钩时从 `SpellTemplate` 的形状和运动消费者入手，检查线段两端由谁更新、哪些命中帧实际扫描线段。

**身体攻击另有时钟。** 若动作配置了 `BodyHit`，普通动作位移分支的 `doBodyHit` 用上一位置到当前位置的扫掠胶囊查找对象，半径取正的 `BodyHitSize`，否则取自身受击半径。命中对象按 ID 记录，防止本次技能状态重复身体命中；可在首次有效命中后推进下一段。动作的 `IsMoveToTarget`、`IsJumpToTarget` 走各自分支。调试冲撞时应区分动作的身体扫掠、独立的 Attack 帧和法术接触。
