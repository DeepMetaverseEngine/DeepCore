# 物品从哪里来，奖励在哪一步生效

先确定奖励的持有者和生效时刻。地上的 InstanceItem 有独立的对象 ID、阵营、寿命和可拾取次数。背包槽按模板 ID 保存数量。生命、金钱、Buff 和词缀都是单位的状态。联调时分别记录这三者，尤其是在满包、冷却或读条取消时。

## 从死亡到地面实体

`InstanceZone.Events.cs` 的死亡回调把攻击者的 Force 传给死者的 `InstanceUnit.cs::deadDropItems`。有掉落生成器时，逐组调用 `DropItem.cs::DropOnce`，每组至多选一项。它在 [0,100) 上抽数，按累计 DropPercent 命中区间，未命中返回空；随后按 DropCount 展开同一模板。注意当前实现会用随机下标的值直接覆写数组元素，同组多项可能被重复或覆盖。策划要求精确权重分布时须核对本版本实现并设计分布测试。GetDropPos 从死者附近取点并尝试贴地，AddItem 的 creater 为死者，掉落所属阵营来自攻击者。项目也可以直接构造 TAddItem 选取模板、阵营、创建者和位置。

## 配置与实际行为

| Template.Item.cs 能力 | 何时由谁读取 | 制作时检查什么 |
| --- | --- | --- |
| ItemPickable | InstanceItem 构造时建立范围触发器。onUpdate 在附近有玩家时推进 GotCoolDownTimeMS 并扫描，IsPickable 检查启用、剩余次数、同时拾取、单位类型、PlayerOnly、阵营、AOI 和项目回调 | DropForAll 关闭时必须同阵营。接受类型数组逐项比较，每个非 TYPE_NA 项均需匹配，填两个不同的接受类型会拒绝两者。拒绝数组任一匹配即拒绝。 |
| ItemInventory | 单位有 UnitInventoryAbility 时，InitBagSlots 按容量建槽并尝试装入初始列表；AddItemToEmptyInventory 需要物品具有 ItemInventory | 同 ID 先叠已有槽，再填其他槽。MaxStackCount 管单槽，正的 HoldingLimit 管整个背包；关闭 IsDuplicateInventory 后，已有该 ID 时拒绝，首次至多装一个。用返回的实际增量验收。 |
| ItemEquip | doGotInventoryItem 对成功入槽的装备逐项 AddBuff；doLostInventoryItem 按 BuffID 移除 | 部分消耗也会走丢失回调。两件装备授予同一 Buff 或一格尚有余量时，同时观察物品数量和实际状态。[Buff 移除规则](buffs.md) |
| ItemUseable | 单位 UseItem 通过公式与按模板 ID 计的冷却检查后，设置冷却，依次处理特效、法术、召唤、自身 Buff 和 UseCards | 地面立即使用时可把掉落创建者传入；法术启动、召唤归属和 Buff 来源分别沿调用参数核对。UseCards 写入拾取者的 Cartridge。[卡牌操作](cards.md) |
| ItemUseValue | 同一 UseItem 在上述能力之后向使用单位依次应用 HP、MP、SP 固定值、三种百分比、经验、金钱 | 区分使用时 AddMoney 与拾取时独立的 DropMoneyMin/Max。两者都配置可能同时结算。 |
| ItemMotion | DirectPickItem 用尽次数后通过 BeginRemove 让物品向拾取者移动，到达时播效果并移除 | 飞向单位之前，拾取逻辑已经执行。手动路径 FinishPickItem 用尽次数直接移除。 |
| ItemResource | LayerItem 缓存资源能力供表现端读取；同步信息提供对象、模板和位置 | 对照实际表现层的模型、体素和特效绑定。ClientVisible 关掉仍要核对 Host 实体。 |
| ItemBuyable | InstanceItem 和 LayerItem 都取得此能力 | 本次在公共拾取和库存执行路径只定位到能力读取。制作商店时单独定位扣款、库存交付、失败返回的项目调用方。 |

## 两种拾取与奖励失败

1. 普通拾取走 `InstanceItem.cs::PickItem`。可拾取后按 CheckItemBodySize 决定是否要求接触，再执行准入回调。正的 PickTimeMS 进入 StatePickObject，完成才走 FinishPickItem；取消会清掉当前拾取者。零时长可当场完成。此方法的返回值表示是否进入新状态，不能据此统计获得件数。
2. 范围触发走 AutoPickItem，仅在 PickTimeMS ≤ 0 时调用 DirectPickItem。直接路径仍调用 IsPickable，随后尝试获得物品；它可在通过准入后返回 true，即使获得回调未通过。普通路径可能多次检查准入，涉及奖励写入的项目代码应检查实际调用时机。
3. 单位的 `InstanceUnit.Status.Inventory.cs::tryGotItem` 先验证 AOI。DropMoneyMin 和 Max 都为正时，两端排序后在含两端的区间抽取金钱。GotOnUse 为真时调用 UseItem，为假时尝试入包。当前基类在通过 AOI 后把返回值初始化为 true。满包、缺少库存能力或使用遇到冷却，都可能继续进入获得回调和减少拾取次数。获得回调在奖励尝试之后，返回 false 也不会回滚已经加的钱或物品。
4. RemoveOnFinishPick 启用时，成功结算一次消耗一个正的 PickTimes，耗尽后移除。关闭该选项时这条路径保留物品且不扣次数。正的 LifeTimeMS 另有过期移除计时。不要把不同玩家共同拾取与每人独立领取混为一个计数。

## 背包使用的验收

用同一件物品分别做即时拾取、入包后按槽使用，再测试背包已满、使用读条取消和连续使用两件。记录起止槽数量、单位状态、地面对象及 UnitGotZoneItemEvent、UnitSyncInventoryItemEvent、UnitUseItemEvent。

`UseInventoryItem` 检查槽号和数量。UseInProgressTimeMS 为正时，返回的是允许提交读条的数量，完成回调才调用同一槽的 Use；期间换槽或清空会改变结果。立即使用或读条完成后，InventorySlot.Use 先检查 IsInventoryUseable 和可用性，然后逐件调用 Owner.UseItem 并扣数量。循环不按每次效果的返回值决定是否扣件，有冷却时一次请求两件可能扣两件而只生效一次。直接按模板调用 UseItem 没有这段扣库存逻辑。InventorySlot.Drop 只减少槽数量；要在地上出现新物品还需另有 AddItem 调用。
