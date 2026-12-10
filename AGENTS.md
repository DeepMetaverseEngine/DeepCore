# DeepCore 公共战斗与编辑器

开发或修改战斗玩法时，先从「战斗玩法开发」进入，按当前需求选择数据、运行时和工具的接入步骤。单独制作已有内容或操作编辑器时可直接使用对应技能。

| 任务 | 入口 |
| --- | --- |
| 基于 DeepCore 开发战斗玩法，从首个可玩场景到新增规则、模式、协议和烘焙工具 | [战斗玩法开发](.agents/skills/deepcore-battle-extension/SKILL.md) |
| 用模板、关键帧、法术和事件制作战斗 | [战斗制作](.agents/skills/deepcore-battle-authoring/SKILL.md) |
| 编辑场景与资源，保存、导出并验证加载结果 | [编辑器内容流程](.agents/skills/deepeditor-content-workflow/SKILL.md) |
| 接入游戏插件，运行并核对指定场景和主角 | [编辑器接入与预览](.agents/skills/deepeditor-project-integration/SKILL.md) |

四项技能的源文件统一维护在 DeepCore 的 `.agents/skills/`。战斗库决定的运行行为归 `deepcore-*`；各游戏共用的编辑器操作与插件契约归 `deepeditor-*`。游戏自己选择的工厂、模板、资源和预览命令由该游戏的技能说明。

发布编辑器时，在 DeepCore 检出目录运行 `.\Export-GameEditorSkills.ps1 -EditorRoot <成品根目录>`。成品内的 `.agents/deepcore-revision` 记录公共技能所用的 DeepCore 提交。只拿到成品时，可直接从上表进入。
