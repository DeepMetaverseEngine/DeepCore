# DeepCore 全栈开发、战斗与编辑器

第一次接触框架、需要讲解调用路径或对照旧课件时，从「引擎框架教程」进入。已有具体开发任务时，直接使用对应技能。

| 任务 | 入口 |
| --- | --- |
| 理解模块分工与同步模式，追踪登录、RPC、存储、战斗成长和 Unity 预览 | [引擎框架教程](.agents/skills/deepcore-framework-guide/SKILL.md) |
| 初始化新游戏、维护生成模板与选装模块 | [初始化新工程](.agents/skills/deepcore-init/SKILL.md) |
| 实现客户端操作、服务端处理与持久化、状态回显，或用纯 C# 客户端联调 | [C/S 全栈开发](.agents/skills/deepcore-fullstack/SKILL.md) |
| 基于 DeepCore 开发战斗玩法，从首个可玩场景到新增规则、模式、协议和烘焙工具 | [战斗玩法开发](.agents/skills/deepcore-battle-extension/SKILL.md) |
| 用模板、关键帧、法术和事件制作战斗 | [战斗制作](.agents/skills/deepcore-battle-authoring/SKILL.md) |
| 编辑场景与资源，保存、导出并验证加载结果 | [编辑器内容流程](.agents/skills/deepeditor-content-workflow/SKILL.md) |
| 接入游戏插件，运行并核对指定场景和主角 | [编辑器接入与预览](.agents/skills/deepeditor-project-integration/SKILL.md) |
| 通过 MCP 连接项目、编辑内容、校验和恢复 | [编辑器 MCP](.agents/skills/deepeditor-mcp/SKILL.md) |

公共技能源文件统一维护在 DeepCore 的 `.agents/skills/`。C/S 业务开发与战斗库的运行行为归 `deepcore-*`，各游戏共用的编辑器操作与插件契约归 `deepeditor-*`。游戏自己选择的工厂、模板、资源和预览命令由该游戏的技能说明。

新游戏模板由 [deepcore-init/assets](.agents/skills/deepcore-init/assets/AGENTS.md) 维护。四个同级模板目录分别管游戏根、C#、Unity 和 Data。默认业务采用真实 Gate、Session、Logic 与 Area 的生命周期。BattleHost 为装配类库。Server 是供角色服务和启动工程共同引用的服务端类库，Server.Main 装配进程，Server.Common 承载通用组件。特定业务按[功能清单](.agents/skills/deepcore-init/references/architecture.md)选择，日常验收由游戏根的 Check.ps1 和 Checks 独立执行。原稿保留，Git 和框架快照仅收录清单、模板维护指南和逐项选定的模板文件。

新游戏默认将 DeepCore 注册到游戏仓库的 `<游戏名>SLN/DeepCore` 子模块并固定版本。仅显式选择 `--snapshot` 时交付离线副本。新工程的 Git 与 LFS 验收见[初始化技能](.agents/skills/deepcore-init/SKILL.md)。

发布编辑器时，在 DeepCore 检出目录运行 `.\Export-GameEditorSkills.ps1 -EditorRoot <成品根目录>`。Git 版本的成品记录提交号，离线框架通过快照索引发布并标识清单摘要。编辑器仅分发开发与制作技能。初始化技能只在框架源码中维护。

在 Git 工作区联调尚未提交的公共技能时，给导出命令加 `-WorkingTree`。它包含受管目录内未被忽略的新文件，用 `worktree-<基准提交>-<文件清单摘要>` 标记实际副本。旧版 HEAD 没有 MCP 时，普通构建会保留已有开发副本并警告。正式发布在已包含技能、引用文件和索引的提交上重新导出，确认 `.agents/deepcore-revision` 与该提交一致。离线框架用 `snapshot-` 标记。保留项目自己的技能和入口，独立出包后运行[只读连接样例](.agents/skills/deepeditor-mcp/scripts/inspect_editor.py)核对实际项目。

## 源码与交付文件

- 在 DeepCore 仓库提交源码、工程文件、编辑器 XML 和目录索引、原始表格及技能清单中指定的输入。模板原稿、生成的协议与 ORM 构建目录、XML 与 JSON 的二进制缓存、调试符号和本机发布文件只保留在工作区。修改规则时同步 `deepcore-init` 的 Git 模板和框架复制逻辑。
- `.outputs/net9.0-windows` 和 `.outputs/net10.0-windows` 保留外部编辑器交付的 DLL 与对应 DLL 配置。DBLauncher 的 MySQL 和 Redis 发行文件、原生插件与第三方库按真实引用交付。不要按扩展名或 bin 目录名批量清理。SLua 的三个托管工具从 lib 中的工程构建，保留预编译的原生库。
- `DeepFrozen.RPC.ICE/generated` 是随框架交付的 Slice 接口源码，现有项目直接编译这些文件，常规构建不调用 `call_slice.bat`。WinForms 的 Designer、resx 与可编辑的 BotActions.xml 同样是源输入。Solidity 的 `template/temp` 里有独立合约源码，不能按目录名删除。
- NuGetIncrement 生成的 `.md5` 指纹留在本机。首次使用全新检出发布 NuGet 前需确认版本差异，缺少上次指纹时工具会将项目视为已修改。不要把数据库数据目录、个人证书或带口令的配置加入 Git。
