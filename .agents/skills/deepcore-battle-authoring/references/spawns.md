# 刷新、清场和波次推进

从场景标记的 Abilities 找 SpawnUnitAbilityData 或 SpawnItemAbilityData，再查 `ZoneHostFactory.cs::CreateAbility` 是否为该容器创建对应的 Host 能力。区域可以承载刷新器，具备单位刷新能力的建筑也可成为容器。一次刷新建立几个对象，由 `Ability.Spawn.cs` 的 AbstractSpawnAbility、SpawnUnitAbility、SpawnItemAbility 决定。

1. **何时尝试。** OnStart 按开始延迟与间隔注册计时任务。每次 spawnOnce 先看容器是否启用、有无候选模板、WithoutAlive 是否仍有已跟踪对象，以及总量和同时在场上限。TotalLimit 或 AliveLimit 为 0 表示对应上限开放。关闭容器期间跳过刷新。
2. **本批选谁。** 单位可从模板列表或配置的模板目录形成候选组。每批选组，组内逐项轮转，再按每项 Percent 尝试，组的权重、条目的概率、OnceCount 各管一件事。站位可由容器和阵型提供；贴地模式还需有相应体素层。只有成功创建并跟踪的实例才使定时路径的累计数量加一。未刷足时先查失败条目、位置和容器条件。
3. **刷出来以后。** 单位得到模板、阵营、等级、方向与标签等参数。可移动单位绑定有效起点时，首次激活会走 StartAttackTo。物品走独立的 SpawnItemAbility，条目选择和地面定位后创建物品，随后按拾取、超时等路径移除。两者都可以订阅生成和移除；单位另有死亡通知。
4. **何时再刷。** WithoutAlive 与 AliveLimit 使用已生成且尚未从场景移除的对象集合。单位的 AliveCount 在死亡时已可下降，尸体仍能占刷新名额，直到 OnObjectRemoved。要求“击杀立刻补怪”时应以这两个时间点验收。

| 波次信号 | 源码判断 | 可以据此判断什么 |
| --- | --- | --- |
| 单个刷新器的 OnSpawnOver | 定时路径成功生成对象时检查自身 IsSpawnOver | 该刷新器已用完有限配额。末只怪物此刻可能刚出生。 |
| 单个刷新器的 OnLastObjectRemoved | removeSpawned 时，自身已满配额且跟踪集合为空 | 这个刷新器的最后一个跟踪对象已离场。 |
| 容器 SpawnCollection.OnSpawnOver | AddSpawn 订阅各刷新器的 OnLastObjectRemoved。收到通知后检查集合 IsSpawnOver，即所有刷新器的配额已满。 | 多刷新器容器可能在另一个刷新器仍有活物时通知，也可能在另一个清空时再次通知。 |
| 容器 IsSpawnNoneAlive | 检查各刷新器的配额和 AliveCount，满足后缓存结果 | 读取时须知道统计集合及其生命周期。ResetSpawn 会逐个重置刷新器，此方法自身没有清除两个集合完成缓存。 |

**设计一个能分辨错误的波次。** 同一区域放两个各刷一只的刷新器 A、B。两只均生成后，先击杀并移除 A，保留 B。记录 A/B 各自累计量、存活数、跟踪数、区域通知及波次号。B 仍活时应保持当前阶段；B 也死亡或离场后，按设计条件推进一次。重复投递结束事件，再重进场景检查订阅和缓存。用有限配额结束的关卡要显式指定 TotalLimit；无限增援应自行定义停刷和清场的条件。[事件执行与解绑](events.md)

**手动刷与重置。** ManualSpawn 和带委托的 SpawnOnce 有自己的入参及生成路径，不能据其生成数推算定时刷新的 TotalLimit 进度。Reset 清理计数和跟踪关系，调用方若要清场须另外处理已在场的单位。若要复用同一容器，分别验收旧对象、两个完成缓存、下一波首次生成和第二次完成通知。
