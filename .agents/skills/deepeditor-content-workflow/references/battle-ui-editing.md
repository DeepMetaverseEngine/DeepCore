# 保存一份能显示也能响应输入的战斗 UI

1. **决定模板的根控件。** 打开模板，按 Forms 中的根在画布上检查各棵控件树。使用原生布局时，可选择容器、滚动区、图片、文本、输入框、按钮、开关等控件。引用外部 FairyGUI 包时，UEFairyGUIComponentMeta.gui_link 存储组件资源链接。需要支持两套显示端时，分别确认哪棵控件树会被创建。
2. **约定控件名、显示值、选择值。** 给运行规则要访问的控件设置独立 EditorName。标题和图标用于显示，DialogResult 可用作稳定的选择键。外部包中的刷新按钮等内部对象用 SubNodeURL 定位。编辑时保留“哪个根、哪个子控件、哪个结果键”这一对应关系，改资源层级时重查外部路径。
3. **给打开和操作分别接事件。** 在表单的 GUI 事件面板用 BindingFormShown 填初始数据，用 BindingFormNodeClick 处理选择或刷新，用 BindingFormNodeDataChanged 处理输入值。需要关窗时决定由对话框结果还是业务动作发起。布局和节点都依赖插件注册的元数据、运行平台的渲染器和宿主事件集合；从事件图先定位目标玩家和目标控件再连效果。[事件图连接步骤](event-editing.md)
4. **保存并核对两份数据。** 保存事件编辑项和表单模板，重开同一节点。在 BattleUITemplate.Forms 核对名字、嵌套、DialogResult、gui_link，在 Events 核对 Active、端口与常量。按运行入口导出或重新加载该模板。[内容保存与加载](content-lifecycle.md)
5. **分别查看预览和正式显示端。** 核对目标平台实际注册了哪一个 ZoneGUIRuntime 或 CustomShowForm。原生控件可沿 GUINode.cs 的 GUIFactory、Decode 与 OnChildNodeClick 追踪；外部包可沿 FairyGUIRuntime.cs 的组件创建、绑定与点击回送定位。看到静态布局后还要验证一次控件数据更新和玩家输入到 Host 的完整回路。[Host 与 Slave 表单生命周期](../../deepcore-battle-authoring/references/battle-ui.md)
