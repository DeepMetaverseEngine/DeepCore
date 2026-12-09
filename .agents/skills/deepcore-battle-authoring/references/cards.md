# 卡牌如何改变一个单位实际使用的战斗模板

设计一张词缀卡时先写清四件事：谁持卡、哪个模板的哪个字段变化、每级怎样计算、谁在什么时候读取结果。以“多发一枚”为例，必须定位到具体动作帧的 LaunchSpell.Count，且该帧的发射方式确实消费 Count。默认单发和扇形发射有独立分支，见 `InstanceZone.UnitAttack.cs::StartLaunchSpellPosType`。需要比较的是同一帧实际生成的法术实例数。

## 编辑字段与发卡

- `Template.Card.cs::CardField` 保存 ColumnName、FieldType、FieldOP、逐级的 Levels[].FieldValue，以及 UsedTemplates 中的类型和模板 ID。目标模板内还需要把具体成员绑定到卡牌字段；同一模板的两段动作可有同名 Count，检查对象路径及数组下标。SET、ADD、SUB、MUL、DIV、DEL 定义见 `FuncTable.cs::FieldOperation`，按成员类型选择。LevelsCount 实际取第一个字段的等级数，多字段的等级长度和类型都要核对。
- 单位创建时 `UnitCartridge.cs::Init` 依次处理 UnitInventoryAbility.Cards 与 TAddUnit.cards。战斗中可从单位的 PutCardSlot、成组的 PutCardSlots 或物品的 ItemUseable.UseCards 进入。创建入口和后续更新均需定位项目的发卡对象。
- 选牌时 FilterDependOnCards 按依赖卡是否持有且达到指定等级筛选；FilterUpgradeableCards 排除已持有且已经达到 LevelsCount − 1 的卡。直接写槽走 TryPutCard 和宿主公式，公共公式默认放行。若项目的发卡入口要求同样的限制，要查它是否调用筛选或覆盖公式。

| CardSlot.Op | 对持卡表的实际修改 |
| --- | --- |
| SetLevel | 创建或写入给定索引；已持有且等级相同，跳过本次刷新。 |
| Upgrade | 首次获得时等级为 0，以后每次加 1。直接写槽的逻辑没有按 LevelsCount 截断储存的等级。 |
| Degrade | 等级大于 0 时减 1，等于或小于 0 时移除，未持有时无变化。 |
| Clear | 移除指定 ID；ClearCardSlots 则清空整套持卡。 |

批量操作按输入顺序修改卡槽，之后只按最终的 ID → 等级表重建一次模板，再依次派发已记录的新增、移除或变级回调。新增会通过 UnitCardSlot.Start 把卡的自定义事件绑定到单位，移除时 Stop 解绑定。项目据此更新选择界面或存档时，要区分一次回调的原因与整次批量操作的最终结果。

## 从卡槽到生效字段

1. `UnitCartridge.cs::UpdateMetas` 清空本单位的模板索引。有持卡时由 UnitCartridgeMeta.Update 调用 `CardRuntime.cs::FillTemplates`。CollectCartridges 遍历卡字段的 UsedTemplates，按类型和 ID 找原模板，用 Codec.Clone 为每个受影响目标准备一份工作副本。OnlyForSelfTemplate 会跳过该卡的外部模板收集；持有者自己的 UnitInfo 以传入的 self 放进工作集合。改自身字段时单独检查 self 的来源和下次填充的基线。
2. 已注册生成的填充委托时，逐卡按等级调用 TryFillCardDelegate。超出上限会记错并用最后一个等级填充；这个修正只改本次填充的索引。已启用此路径而某张卡缺少委托时会记错，不能指望对这张卡自动切换。无任何生成委托时才逐模板 DeepFillData 走反射绑定。调试时同时取原字段、持卡等级、生成的赋值或反射绑定、填充后的字段值。
3. UnitCartridgeMeta 索引八类结果：单位、技能、法术、Buff、光环、物品、单位事件、卡牌。后续 GetSkill、GetSpell 等查找优先取单位的有效模板，缺少才回到共享模板。检查召唤物或其他单位时先确定哪个 Cartridge 被使用。
4. AutoLearnSkill 会收集卡字段引用的模板，Learn 的现行分支可学习 SkillTemplate 或 UnitEventTemplate。Buff 与光环可以有字段被改写，是否实际挂到单位上还需追溯施加入口。RefreshMeta 更新单位数据，为有效集合中仍有匹配 ID 的已装备技能、Buff 和光环刷新数据；已绑定的事件还有各自的刷新逻辑。

## 移除与验收

准备两个引用相同基础技能的单位，只给一个发卡。依次记录未持卡、首张、升级、降级、移除后的四项观测：持卡表的索引、Cartridge.GetSkill 等新查询的字段、已装备技能或进行中效果所持的字段、下一次施放的实际产物。最后一次 Clear 会清空本地模板索引并停止卡自身事件。RefreshMeta 只给仍在新索引中的对应对象刷新，源码没有为每个已学技能执行统一遗忘、或为每个现存实例回填原模板的步骤。需要“取下即失效”时，应分别验证旧实例和重新装配的实例，并据实选择项目撤销逻辑。

再以缺失依赖、达到最高级、直接写入越界索引及没有生成委托的测试数据检查项目入口。两张卡同时对同一字段做 SET 与 ADD 等受顺序影响的操作时，记录实际应用顺序及最终值；有固定优先级的玩法应在项目中明确规定。
