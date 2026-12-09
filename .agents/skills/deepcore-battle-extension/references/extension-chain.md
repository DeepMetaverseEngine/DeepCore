# 从可编辑字段到实际行为

以“技能增加一种项目施放策略”为例。以下接口和方法属于公共层，字段名、类型 ID 和实际策略由目标项目选择。

1. **拥有者和创建者。** SkillTemplate 构造函数调用 `Template.Skill.cs::CreateProperties<ISkillProperties>`。在项目的数据工厂中注册实现该接口的具体类型。检查 `ZoneDataFactory.cs::RegistPropertiesTypes` 建立的接口映射，以及 CreateProperties 的实际重写。核对模板实例的 Properties 是预期类型，再查字段的显示及序列化描述。
2. **编辑与持久化。** 编辑器选择模板时将其描述符交给属性面板；编辑两个能区分的值，保存并重开。单节点、聚合包、客户端精简数据使用不同读写入口。若通过自定义 codec 写二进制，核对注册类型、字段顺序或项目采用的版本策略，读取一个新增字段前的样本并检查初始值。
3. **运行时消费。** 沿 `InstanceUnit.Status.EquipSkill.cs::InitSkills` 到装备技能状态，区分“加入单位时读取一次”和“每次施放读取”。项目在对应回调消费策略，测试两种字段值能否改变 Host 行为。仅注册字段即可保存数据，运行效果还依赖这个消费点。
4. **选择更深的扩展位置。** 伤害公式从 `ZoneHostFactory.cs::CreateFormula` 进入，场景从 CreateZone 调用 CreateEditorScene，单位、技能、Buff、光环各有创建方法。已有状态机应继续负责实例生命周期和回收。若需要新行为节点，沿 `ZoneEventTriggerAdapter.cs::CreateAdapter` 追到当前事件的对象作用域，核对编辑器发现的节点与 Host 所加载执行器的版本。
5. **传到客户端。** 先证实模拟结果，再从对应消息和 Slave 处理函数定位表现。LocalBattle.Start 创建区并向 Layer 排队发送 ClientEnterScene，是查本地 Host/Slave 边界的起点。若需要新增同步数据，应同时检查两端编解码、旧消息以及场景切换后的初始化。

验收用例保留旧模板、带新字段的模板和一个处于边界条件的目标。分别记录编辑器回读、运行时读取值、宿主行为和显示结果。
