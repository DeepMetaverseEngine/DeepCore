# DeepCore 全栈开发、战斗与编辑器

第一次接触框架、需要讲解调用路径或对照旧课件时，从「引擎框架教程」进入。已有具体开发任务时，直接使用对应技能。

| 任务 | 入口 |
| --- | --- |
| 理解模块分工与同步模式，追踪登录、RPC、存储、战斗成长和 Unity 预览 | [引擎框架教程](.agents/skills/deepcore-framework-guide/SKILL.md) |
| 只用 DeepCore 初始化新游戏，编译解决方案、打包 GameEditor 并运行战斗和签到示例 | [初始化新工程](.agents/skills/deepcore-init/SKILL.md) |
| 实现客户端操作、服务端处理与持久化、状态回显，或用纯 C# 客户端联调 | [C/S 全栈开发](.agents/skills/deepcore-fullstack/SKILL.md) |
| 基于 DeepCore 开发战斗玩法，从首个可玩场景到新增规则、模式、协议和烘焙工具 | [战斗玩法开发](.agents/skills/deepcore-battle-extension/SKILL.md) |
| 用模板、关键帧、法术和事件制作战斗 | [战斗制作](.agents/skills/deepcore-battle-authoring/SKILL.md) |
| 编辑场景与资源，保存、导出并验证加载结果 | [编辑器内容流程](.agents/skills/deepeditor-content-workflow/SKILL.md) |
| 接入游戏插件，运行并核对指定场景和主角 | [编辑器接入与预览](.agents/skills/deepeditor-project-integration/SKILL.md) |

公共技能源文件统一维护在 DeepCore 的 `.agents/skills/`。C/S 业务开发与战斗库的运行行为归 `deepcore-*`，各游戏共用的编辑器操作与插件契约归 `deepeditor-*`。游戏自己选择的工厂、模板、资源和预览命令由该游戏的技能说明。

发布编辑器时，在 DeepCore 检出目录运行 `.\Export-GameEditorSkills.ps1 -EditorRoot <成品根目录>`。成品内的 `.agents/deepcore-revision` 记录公共技能所用的 DeepCore 提交。只拿到成品时，可直接从上表进入。
