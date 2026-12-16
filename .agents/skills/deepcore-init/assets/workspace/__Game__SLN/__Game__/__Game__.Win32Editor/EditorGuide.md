# __Game__ GameEditor

从本目录运行 `GameEditor.bat`。在场景列表打开 **1001 · Training Ground**，出生区域 **Player Spawn** 绑定单位 **1001 · Sample Hero**。场景和单位的源文件分别位于 `data/scenes`、`data/units`。请把编辑器目录整体交付到安装了 .NET 10 Windows Desktop Runtime 的 Windows 机器。

- [引擎框架教程](.agents/skills/deepcore-framework-guide/SKILL.md)从训练场景讲到技能、升级、预览和 C/S 分工。
- [战斗制作](.agents/skills/deepcore-battle-authoring/SKILL.md)说明如何编辑模板和场景。
- [编辑器内容流程](.agents/skills/deepeditor-content-workflow/SKILL.md)说明如何保存并验证数据。
- [编辑器项目接入](.agents/skills/deepeditor-project-integration/SKILL.md)说明如何接入项目自己的 Unity 预览 Player。

持有源码时，运行根目录的 `Build.ps1 -Verify -VerifyWindow` 可复验战斗、签到和编辑器主窗口。
