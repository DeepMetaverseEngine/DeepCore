---
name: deepeditor-mcp
description: 连接本机游戏编辑器 MCP，读取草稿、编辑模板、运行预览、回读和恢复。适用于发行版和源码项目。
---

# 使用游戏编辑器 MCP

## 连接成品

在 Windows 下进入编辑器根目录。确认 `data`、`bin/<项目>.Win32Editor.exe`、`tools/mcp/desktop-tools.json` 和唯一的 `tools/worker/<项目>.EditorWorker.exe` 来自同一项目和同一轮构建。配置指向自己信任的成品。表格任务另需项目提供源工作簿和导出工具。

用 Python 3.9 以上执行[只读连接样例](scripts/inspect_editor.py)。脚本仅使用标准库，按 [MCP 初始化流程](https://modelcontextprotocol.io/specification/2025-11-25/basic/lifecycle)列工具、调用 `editor.describe` 并退出。可加 `--project` 和预期项目名检查身份。

```powershell
python -B -X utf8 .agents/skills/deepeditor-mcp/scripts/inspect_editor.py --root .
```

给 [Codex](https://developers.openai.com/codex/mcp/) 配置项目级 `.codex/config.toml` 时，把下列三处目录换成同一成品的绝对路径。多个项目用不同服务名。其他 [stdio 客户端](https://modelcontextprotocol.io/specification/2025-11-25/basic/transports) 使用相同的命令、参数数组和工作目录。诊断日志走标准错误，标准输出留给协议。

```toml
[mcp_servers.deepeditor]
command = 'D:\MyGame\Data\GameEditor\tools\mcp\DeepEditor.McpServer.exe'
args = ['--root', 'D:\MyGame\Data\GameEditor']
cwd = 'D:\MyGame\Data\GameEditor'
startup_timeout_sec = 60
tool_timeout_sec = 180
```

1. 先调用 `tools/list`，按各工具的 `inputSchema` 和说明填参。调用 `editor.describe {}`，核对 `projectId`、`editorRoot`、`dataRoot`、`contractVersion`、`sessionId`。列工具和确认身份不需要打开桌面。服务换包、项目切换或实例变化后重新连接。
2. 用 `editor.capabilities {}` 区分服务操作、后台数据处理和窗口操作。独立数据由 worker 执行。已开编辑器时检查同一根目录的宿主和草稿。窗口工具自动复用或启动匹配的宿主，也可显式调用 `editor.attach {"launch":true}`。若 `desktopReady` 为假，先区分未启动、加载中和版本不匹配。查看 `editor.selection` 后再修改窗口。
3. 对每次 `tools/call` 别只看连接成功。读取 `isError` 和 `structuredContent`。确认 `status` 为 `succeeded`，再读 `mode` 与 `result`。失败保留 `errorCode`、`message`、任务编号和操作编号。操作状态查询还要检查内部保存的回执。

如需关闭桌面端连接，用 `--no-deepeditor-mcp` 启动窗口程序，或在启动窗口的进程环境设置 `DEEPEDITOR_MCP_DISABLED=1`。该设置影响新启动的桌面端。要停止客户端发起的后台任务，还要断开对应的 stdio 服务并禁用其客户端配置。已有窗口携带未保存内容时先保护草稿。重新启用时移除该参数或环境变量，再核对实际握手状态。

## 制作与恢复

1. 用 `task.begin {}` 获取本次 `taskId`。先按类型、主键读取目标、引用和对照项。记录预期变化、保持不变的字段及现有草稿。可先发 `task.plan {"tool":"template.search","arguments":{"limit":5}}` 看执行路径。该调用仅检查参数和路由。执行对应工具才能看到真实数据。
2. 每个写入步骤使用同一任务号和独立的 `operationId`。读到 `revision` 后，把对应对象和层次的版本作为 `baseRevision`，写入后刷新。场景、地形和导航写入必须传最新的场景 `baseRevision`。避免用磁盘模板的版本修改窗口草稿，或同时从两个程序写同一个目标。
3. 先查专用工具，再使用通用字段编辑。表中操作需以当前项目返回的清单为准。

| 目标 | 起点与验收 |
| --- | --- |
| 模板、战斗和卡牌 | `template.search` → `template.schema`、`template.read`、`template.references` → 字段或专用工具 → 重读、校验引用。关键帧检查动作与绑定，卡牌检查受影响模板及编译结果。 |
| 事件与界面 | `event.read`、`ui.tree` 定位节点，再编辑变量、连线、控件、布局与事件。用 `event.validate`、`ui.inspect` 和实际交互核对。 |
| 窗口与场景 | `editor.open` → `desktop.read` 或 `scene.read`。对树草稿用 `desktop.patch`，场景用对象、区域、路点、地形和导航工具。保存指定目标用 `editor.save`。重开后检查位置、连接、可达性和预览行为。 |
| Excel、配置、语言和资源 | `table.schema`、`table.query` 查源表，`table.patch` 后按项目流程导出烘焙。配置和本地化先读再改。资源先搜索再绑定、审计与预览。体素转换后检查导出路径和实际加载。 |

进行 `resource.preview` 成像验收时，保存资源键、`requestId`、内嵌进程 `pid`、清空帧和目标帧的路径与摘要。检查 `rendered=true`，再查看目标图，确认模型或特效与请求相符。对 `Object` 还要检查 `meshVerified=true`，初次加载和清空后重载的可见网格回执都须匹配本次请求。只有坐标轴、底座或面板文字时不能通过验收。遇到 `PREVIEW_UNVERIFIED`，先核对内嵌播放器的 DeepMetaGame.UnityPreview 版本、对象默认皮肤是否为空、窗口尺寸与连接状态。旧插件若只支持派发，`rendered=null` 和 `PLUGIN_DISPATCH_ONLY` 表示无法验证成像。

验收二维地形时，对照 `navigation.test` 的 `reachable` 与 `runtimeReachable`，在铺路、添加阻挡和撤销后分别核对。

4. 检查每步回执中的实际 `mode`。目标已在编辑时，`template.read`、`template.patch`、事件或界面操作可能自动转到桌面。若 `template.patch` 返回 `desktop`，先复读草稿和版本，确认变更归属后用同一任务的 `editor.save` 保存目标。若返回 `worker`，直接从磁盘复读。用 `editor.reopen` 核对持久化结果，避免把草稿当作已保存文件。
5. 按[制作流程](../deepeditor-content-workflow/SKILL.md)确认目标已保存，再按需执行 `editor.save_and_bake`。独立回读表格、聚合包和对照项。用 `preview.run` 返回的 `runId` 调用 `preview.observe`，核对宿主就绪、场景与行为。截图、点击分发和进程存在不能证明玩法生效。按[预览流程](../deepeditor-project-integration/SKILL.md)验收。最后 `preview.stop` 只结束本次预览。
6. 用 `task.evidence {"taskId":"…","includeFiles":true,"offset":0,"limit":100}` 分页记录操作与文件摘要。撤销本任务的窗口变更用 `editor.undo`。主动恢复本任务已记录的文件用 `task.revert` 并复读原值。`task.status` 显示 `interrupted` 时核对差异后用 `task.recover` 恢复。两种文件恢复均作用于整个任务，传原任务号和新的操作号。遇到 `conflict` 时保留双方内容，避免强行覆盖。预览进程、草稿和玩家存档需分别处理。

## 常见故障

- 服务启动后看似无输出时，用上面的样例发送握手。检查绝对根目录、可执行程序、运行库、工具目录和标准错误。遇到 `PROJECT_MISMATCH` 先核对同名工程、重复窗口和进程路径，避免误连其他游戏。
- `HOST_NOT_READY` 或已有草稿时，查看加载、弹窗与选择状态。保护无关窗口，避免强制关闭、整库重载或绕过宿主写盘。不要给旧启动器传 `save=false`，也不要用未知参数试探导表工具，旧入口可能直接保存。
- 响应丢失时先用 `task.status {"taskId":"…","operationId":"…"}` 查询。相同操作号只用于同一请求。出现 `OPERATION_CONFLICT` 时核对原始参数。处于 `pending` 时核对实际效果与恢复状态，不换号盲重发。取消请求后仍须复查。出现 `REVISION_CONFLICT` 时重新读取并比较差异。
- `UNSUPPORTED_TOOL` 时重新列工具并核对项目插件与桌面清单。结果过大时按分页、路径或深度缩小范围。新增项目功能在项目程序集实现 `IEditorToolProvider`，声明工具名、参数、写入标志，注册到项目宿主，更新发布清单，验证本项目可见、其他游戏不出现该工具。
