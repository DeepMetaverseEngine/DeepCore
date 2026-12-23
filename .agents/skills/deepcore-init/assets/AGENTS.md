# 游戏模板维护

按[初始化技能](../SKILL.md)使用[清单](init.json)。本机允许保留完整 Rogue 原稿。正式模板以清单为准，不能用文件夹遍历结果推断需要编译的工程。

| 源目录 | 展开位置 | 维护入口 |
| --- | --- | --- |
| `_Template_Root` | 游戏根 | [全局指南](_Template_Root/AGENTS.md.tmpl)、[跨模块技能](_Template_Root/Skills/)、Build、[独立验收](_Template_Root/Check.ps1.tmpl) 与 Checks、Git 和 LFS、Artist、Docs |
| `_Template_SLN` | AuroraSLN | [构建根](_Template_SLN/Directory.Build.props.tmpl)与 DeepCore 子模块。仅 `--snapshot` 复制离线框架 |
| `_Template_SLN/Rogue` | AuroraSLN/Aurora | [解决方案](_Template_SLN/Rogue/Rogue.slnx.tmpl)、[工程规范](_Template_SLN/Rogue/AGENTS.md.tmpl)、17 个业务工程及模板。框架依赖按原仓库分组列入 `0.Library`，直接引用同级 DeepCore 中的 csproj |
| `_Template_Unity` | AuroraUnity | [Unity 指南](_Template_Unity/AGENTS.md.tmpl)、Assets、Packages、ProjectSettings。脚本和场景的 .meta 同时入清单。 |
| `_Template_Data` | Data | [数据指南](_Template_Data/AGENTS.md.tmpl)、强类型表的 Excel、GameEditor、FGUIEditor 与导表入口 |

## 维护 init.json

- `version` 标记格式。`roots` 指定源和目标目录，`files` 在每个范围内按「目标路径 → 源文件」登记。`directories` 声明需要保留的空目录。解决方案和 `projects` 必须同步添加或删除工程。`outputs` 记录项目入口。
- `projects` 的工程名、文件名沿用原稿前缀 Rogue。`.tmpl` 去掉后缀，模板正文使用 `__Game__`。直接复用的 C# 文件只替换项目名称前缀。项目引用用 `$(CoreRoot)` 或相邻工程路径显式声明。遇到专属依赖，在原稿旁提供精简模板。不要改写原始 csproj、业务实现、证书或本机配置。
- `transforms` 中的二进制按原始字节复制。Excel 须为真实工作簿。`features` 指向 [references/features](../references/features/) 下的独立声明，文件与默认工程不得冲突。修改注册逻辑时参阅[模块说明](../references/architecture.md)。
- 维护端的 .agents/.gitignore 保护原始目录，仅对新增的两个 EditorWorker 模板逐文件放行。新增的入选文件按完整路径单独添加，仍受忽略规则保护时用 `git add -f -- <文件>`，核对 LFS。禁止批量添加原稿。DeepCore.slnx 中的本机参考工程仅用于阅读，正式入口是展开后的游戏解决方案。初始化不会将维护端忽略规则或框架维护解决方案复制进新游戏。

[Server](_Template_SLN/Rogue/Rogue.Server/AGENTS.md.tmpl) 是类库，[Server.Main](_Template_SLN/Rogue/Rogue.Server.Main/AGENTS.md.tmpl) 是进程目录。启动项目文件名为 `Rogue.ServerMain.csproj.tmpl`，缺少第二个点是原工程的命名约定。Server.Common 单独维护通用组件。变更项目名时同步解决方案、清单、构建与独立验收路径。

## 游戏根与跨模块技能

MCP 服务与契约来自同版本的 DeepCore。[EditorWorker](_Template_SLN/Rogue/Rogue.EditorWorker/Program.cs.tmpl) 负责每个游戏的编解码器、数据工厂和工具装配。变更工具交付时同步 [Build.ps1](_Template_Root/Build.ps1.tmpl)、[GameEditor 指南](_Template_Data/GameEditor/AGENTS.md.tmpl) 与 [stdio 检查](_Template_Root/Checks/Editor/McpCheck.cs.tmpl)。模板清单只登记源码及输出路径，发布件由生成工程构建，不进客户端或 Unity。

[游戏根](_Template_Root/AGENTS.md.tmpl)维护任务入口、目录归属和验证边界。[Checks 指南](_Template_Root/Checks/AGENTS.md.tmpl)说明独立验收与业务代码的依赖方向。预览与排查材料放在 `.output/`，由[根忽略规则](_Template_Root/gitignore.tmpl)排除。

在 `files.root` 中逐个映射 `Skills/<名称>/...tmpl` 到 `.agents/skills/<名称>/...`，包含 SKILL.md、脚本和直接引用。保留 `__Game__` 代号，不带入来源项目的绝对路径、特定玩法、自动拉起数据库的约定或专用预览参数。根指南保持简短，任务与链接写在同一条规则或模块入口行。首次还原和构建细节归 project-build，开发服配置归 local-debug。增加技能时同步根指南、[入口检查](_Template_Root/Skills/check-git-lfs/scripts/check_skills.py.tmpl)和[生成回归](../scripts/test_framework_git.py)。根技能随游戏提交，Unity 技能归 Unity，框架技能经导出脚本交付到 GameEditor。初始化器只从框架源码使用。

## Unity 技能

[技能模板](_Template_Unity/Skills/) 只保存清单选定的文件，使用 .tmpl 后缀避免在框架中注册第二套技能。展开到游戏 Unity 工程的 .agents/skills。保留 Unity 来源版本、许可、脚本和参考资料，更新通用文件时按 LF 规范化后核对 [SHA-256 清单](_Template_Unity/Skills/using-unity/references/unity-files.sha256.tmpl)。项目导航和四项工程技能跟随实际启动、接入与构建代码维护。不要引入特定游戏的预览插件和专属路径。

## YooAsset

Unity 主工程必装 YooAsset。维护包版本时同时更新 manifest.json、packages-lock.json 和[构建验收](_Template_Unity/Skills/unity-build-verification/SKILL.md.tmpl)。维护收集规则时一起核对 YooAssetSettings.asset、收集目录的 .meta、GameAssets、YooPackageBuild 及[输入检查](_Template_Unity/Skills/unity-build-verification/scripts/check_yooasset.py.tmpl)。空工程默认可用 Battlehub 字体构建 BasePackage，MPQFiles 从游戏自己的导表输出同步战斗数据。只将源文件与目录登记到 init.json，排除导出副本、Bundles、StreamingAssets/yoo 和 Player。复验 Unity 播放、Windows 两包构建及离线启动。

## Battlehub

[框架输入清单](_Template_Unity/BattleEditor/FrameworkAssets.txt.tmpl)以 DeepMetaGame.UnityAssets/Assets 为根，逐文件复用 RTEditor、RTH、工具栏脚本及资源、BattleBootstrap 和 BaseBattleRoot。框架缺少的目录和脚本 .meta、RTH 的平台程序集定义及菜单由 files.unity 交付。保持 GUID，预制体仍引用 RTEditorDemo 下的手柄脚本和图标。默认使用内置渲染管线，排除管线示例、未配套的字体和专属玩法。安装时迁移 Unity 6 API，并将缺少实体的 msyhl.ttc 引用改为随组件交付的 Open Sans。

以主工程 Assets 为预览构建输入。保持 [BuildPlayer.ps1](_Template_Unity/BattleEditor/BuildPlayer.ps1.tmpl)、[预制体检查](_Template_Unity/Assets/Editor/BattlehubCheck.cs.tmpl)、Win32Editor、Client.UnityAssets 和解决方案同步。按[战斗预览](_Template_Unity/Skills/unity-battle-preview/SKILL.md.tmpl)复验。不要入库 Library、bin_unity 或构建复制的 DLL。

## 参照数据

仅选入训练场景与单位 1001、配套索引和通用配置。保留原配置、卡牌生成源码、体素、语言文件和业务表供查阅。新场景逐项核对出生区、单位、技能、法术、状态、事件、GUI 和资源。以 [T_Scene.xlsx](_Template_Data/Templates/excel/T_Scene.xlsx) 为样例，同时维护行类型、注册、导表与运行时读取。GameEditor 原稿的 AGENTS.md 依赖原游戏，交付[通用指南](_Template_Data/GameEditor/AGENTS.md.tmpl)。

## 源文件与交付依赖

- XML 与 dir.list 成对维护。`*.xml.bin`、`*.json.bin`、Tools 烘焙的 `data.gz.bytes`、`data.bytes`、`data.bytes.xml`、表格导出目录、生成的消息和 ORM、bin、obj 及个人设置不进模板清单。数据库启动器自带的 MySQL bin 属于框架运行依赖。
- 同步维护模板根的 [Git 忽略规则](_Template_Root/gitignore.tmpl)、框架根的忽略规则和 [快照复制范围](../scripts/render_project.py)。Git 检出与离线包都应保留编辑器发行 DLL 和对应的 DLL 配置，不复制调试符号和发布工具生成的启动副本。
