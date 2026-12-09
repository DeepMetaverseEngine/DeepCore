# 战斗表单从 Host 打开到玩家选择生效

制作“三选一”、确认按钮或战斗状态面板时，先列出打开条件、接收玩家、显示所需数据、返回值的含义，以及由哪个 Host 动作修改战斗。只展示血条时无需设计选项协议；需要发卡时要能从一次点击追到目标单位的卡槽。

## 从模板创建实例

| 概念 | 源码与用途 |
| --- | --- |
| 布局与规则 | `Template.GUI.cs::BattleUITemplate` 同时保存 Forms 控件树、Events 图和 SingleInstance。Forms 可以有多个根；UEContainerMeta.Childs 保存子控件。UEComponentMeta 的 EditorName 用于 Host 寻址，Visible、Enable、尺寸等描述显示状态，DialogResult 指定用户选择的结果。 |
| 打开入口 | `InstanceZone.GUI.cs::InitGUI` 将场景 BindingGUI 中的模板排入队列，逐个 ShowForm。事件图可以按需调用 ShowForm、ShowDialog、ShowPlayerForm、ShowPlayerDialog。普通表单可以持续接收多次交互；对话框另有 OnSelectDialog 和关闭条件。 |
| 实例身份 | Host 从自己加载的模板集合取数据，克隆模板，递归创建 HostGUINode。模板 ID 用来选布局；HostGUIForm.Name 是本场景按序号生成的实例 GUID。相同模板允许多开的场合要按 GUID 跟踪每次打开和关闭。按名 GetChild 会在树中递归查找，业务要查的控件使用可区分的 EditorName。 |
| 指定玩家 | HostGUIForm.Show 先设 BindingPlayer，启动 GUIEventTriggerCollection，再发送显示消息并触发 Host 的 OnShown。玩家存在时用 ShowPlayerFormEvent，Slave 只在 Actor.ObjectID 匹配时显示；玩家为空时走场景 ShowFormEvent。使用指定玩家的动作前应核对单位选择表达式实际求得的对象。 |
| 单实例 | SingleInstance 默认开启。Host 的 single_forms **按模板 ID 在整个场景内索引**。同模板再次打开时会返回已有实例，不会为第二位玩家重新绑定，也不会再次发送显示消息。对话框入口复用已有普通表单时，转换成 HostGUIDialog 还可能为空。多人分别做选择时要验证两位玩家各自的实例、候选和结果。 |

## 显示数据与输入返回

1. Slave 在 `LayerZone.GUI.cs::ProcessGUIEvents` 根据模板 ID 读取本端数据并克隆，按 GUID 记入 activeForms。先尝试已注册的 CustomShowForm，再尝试 ZoneGUIRuntime；单实例模式下第一个成功的提供方会结束这次选择，多实例模式下两者可以同时接收同一 GUID。没有模板或显示提供方时，Host 开窗并不证明本端已显示。项目可用 `ZoneGUIRuntime.cs` 的 ShowForm / ShowDialog 和 IZoneGUIForm 对接自己的 UI。
2. 要刷新已有节点，在 Host 调用 BindData、Visible、SubVisible 或 SubControl。BindData 把原值存在 Host 控件的键下，经 HostFactory.EncodeZoneVar 发送；SlaveFactory.DecodeZoneVar 还原后按 GUID、NodeName、SubNodeURL 定位，调用 BindData / SetVisible / ControlNode。Deep 传给数据显示实现。制作技能/Buff 列表时检查绑定的是哪一个 LayerUnit，显示节点的消费者在 GUINode.Unit.cs。更新已有界面只需改相关绑定，不必反复打开窗口。
3. Slave 的 Dialog_OnNodeClick 发 GUINodeClickAction，含表单 GUID、NodeName、SubNodeURL 和 DialogResult。文本框、开关和数字输入走另一条 Dialog_OnNodeDataChanged，带文本、布尔、数值和同样的寻址信息。可从 `Messages.GUI.cs` 核对读写字段。DialogResult 是按钮携带的选择值，SubNodeURL 是复合控件内部的路径，两者可在一次点击中同时出现。
4. Host 在 `InstanceZone.Messages.cs::MainProcessAction` 分派 GUI 消息，再经 ProcessGUIMessage 按 GUID 取活动表单。HostGUIForm.Handle 按 NodeName 找子控件。点击先通知匹配的节点，再更新表单 DialogResult 并通知表单监听者；数据变更先写 HostGUINode 的 StringValue、BoolValue、NumberValue，再发节点和表单回调。未找到子控件时，表单级回调仍可能收到空节点；应按触发器实际提供的参数构建分支。
5. `GUI.Trigger.cs::BindingFormNodeClick` 填入 TriggingForm、TriggingComponent、控件名、SubURL 与 DialogResult。它没有把“被点击者”填作 TriggingUnit。要给绑定玩家发卡，显式选取正确单位，或由项目动作从自己的战斗会话选定参与者。公共 `Cards.cs::UnitPutCardAction` 对有效单位及 CardTemplate 调用 Cartridge.PutCardSlot；绑定文字或关闭窗口本身都不会发卡。[词缀与实际模板](cards.md) · [触发参数的作用域](events.md)

## 关闭、重复输入与验收

HostGUIDialog.Handle 先执行普通表单的点击逻辑。DialogResult 非空时通知 OnSelectDialog 后关闭；为空时按 Host 的 CloseOnClick 决定。若已在表单图的点击分支中发放奖励，再给打开者的 OnSelectedDialog 配同一奖励，会有两个业务入口。普通表单需要另外执行关闭动作。HostGUIForm.Close 发 CloseFormEvent，通知 OnClose 后释放表单、事件集合和节点，并从活动索引中移除。

显示消息也有 CloseOnClick 字段。当前 HostGUIForm.Show 发送时只显式填写 GUID、模板 ID、IsDialog 和适用的玩家 ID；Slave 显示端收到的 CloseOnClick 与 Host 对话框字段要分开观察。本地面板消失后，仍要检查 Host 的关闭消息和实例清理。

| 场景 | 需要记录的结果 |
| --- | --- |
| 正常点击与刷新 | 记录表单 GUID、绑定玩家、打开时的候选值、点击的结果键及最终修改的状态。刷新后重选同一按钮时对照新候选。 |
| 两个玩家打开同一布局 | 记录两个 Actor、Host 实例数、两端可见的窗口和受益单位。结合 SingleInstance 解释是否复用了首个实例。 |
| 取消、空选项、短时间重复点击 | 记录表单是否仍活跃、哪个回调进入业务动作、奖励次数及关闭时间。关闭后新的旧 GUID 点击无法再由活动表单索引找到。 |
| 普通控件树与外部界面包 | 用同一逻辑操作分别记录 NodeName、SubNodeURL、DialogResult 和 Host 最终状态。外部资源名、绑定值和当前平台渲染器要在目标项目中核实。 |
