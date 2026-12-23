---
name: deepcore-init
description: 从 DeepCore 创建游戏，默认注册 Git 子模块，按需生成离线快照。维护工程模板、根目录 AGENTS.md、跨模块技能与可选模块，装配战斗、Unity、YooAsset、GameEditor、Gate、Session 和 Logic，并生成独立验收入口。
---

# 从 DeepCore 创建游戏

先读 [README](../../../README.md) 的环境和目标目录约定。操作流程在本技能内完整给出。GameEditor 不分发本技能。指定其他完整框架源码时传入 `--core`。脚本会交给指定框架自己的同版初始化器，模板、可选模块及验收工具一起切换。

## 创建

在 Windows 的 DeepCore 根目录执行。需要 Python 3.8+、Git、Git LFS、.NET 10 SDK、Windows Desktop Runtime、NuGet 依赖和真实的 Git LFS 文件。目标必须与源码目录互不包含。可用新目录、空目录或除 `.git` 外至多有 `.gitattributes` 的仓库根。保留已有属性和索引，发现其他文件时停止。安全的项目代号以英文字母开头，只含字母、数字和下划线，避开保留字及框架程序集名称。

```powershell
python -B .\.agents\skills\deepcore-init\scripts\init_project.py --name Aurora --dest D:\Games\Aurora
```

- 默认在游戏根使用或初始化 Git 仓库。先核对 DeepCore 的 `git rev-parse HEAD` 和 `git remote get-url origin`。使用团队可访问、不含凭据的远端，确保该提交可拉取。子模块固定到 HEAD，模板取当前工作区。未提交的框架实现不会进入子模块。
- 仅展开源码加 `--generate-only`，仍会校验根目录和 Unity 技能，默认注册子模块。正常模式生成后执行 `Build.ps1 -PublishSkills -Verify` 和离线 `.\Check.ps1`。不自动启动 Unity、数据库或 Gate。
- 只有明确需要离线源码交付时加 `--snapshot`，此时复制框架并写入 `.agents/deepcore-snapshot`。缺 Git、远端或 LFS 时先修复输入，不自动切换到快照。
- 可重复指定 `--feature chat --feature mail` 等选项。`--with-sign-in` 等价于 `--feature seven-day-sign-in`。默认不安装业务。每种选项的输入与安装范围见[模块说明](references/architecture.md)。
- 还原或编译中断时在已生成的游戏根继续构建。不要在非空目录重跑生成。核对 `.deepcore-init.json` 中的游戏名、清单版本、摘要、已选模块与交付路径。

## 维护入口

1. [模板规范](assets/AGENTS.md)说明四个同级目录的归属。[清单](assets/init.json)列出默认 17 个业务工程和逐文件输入。保留原稿。禁止批量发布 assets 或将其他游戏源码加入默认输入。
2. [源码选择](scripts/template_assets.py)负责限定路径。[渲染脚本](scripts/render_project.py)展开游戏和可选的离线快照。[子模块安装](scripts/framework_git.py)负责检出、LFS、注册和校验。[初始化入口](scripts/init_project.py)处理目标目录、安装和编译。[Check.ps1](assets/_Template_Root/Check.ps1.tmpl) 运行游戏内独立的 [Checks](assets/_Template_Root/Checks/)，不需要 Python 或初始化技能。
3. 定义工程职责先读[解决方案规范](assets/_Template_SLN/Rogue/AGENTS.md.tmpl)。[战斗库](assets/_Template_SLN/Rogue/Rogue.Battle/AGENTS.md.tmpl)维护通用实体和工厂，[BattleHost](assets/_Template_SLN/Rogue/Rogue.BattleHost/AGENTS.md.tmpl)选择运行时。[数据规范](assets/_Template_Data/AGENTS.md.tmpl)维护工作簿与编辑器数据，[Unity 规范](assets/_Template_Unity/AGENTS.md.tmpl)维护启动、会话适配、UI 和表现。
4. 对照[服务端类库](assets/_Template_SLN/Rogue/Rogue.Server/AGENTS.md.tmpl)和[进程入口](assets/_Template_SLN/Rogue/Rogue.Server.Main/AGENTS.md.tmpl)维护服务端。Server.Main 和 Service.Logic 均引用 Server，Server 不反向引用。Server.Common 独立维护。启动项目位于 `Aurora.Server.Main/Aurora.ServerMain.csproj`。
5. 编辑器日常编译不调用本技能。首次安装或更新公共技能运行 `.\Build.ps1 -PublishSkills`。Git 模式从子模块提交导出。离线快照从 Git 源按索引路径取工作区内容，新增文件先按所属清单暂存。离线分发使用完整、干净的框架包。只传递选中模板，原始玩法、数据库配置、证书、缓存和生成代码留在原稿。
6. 维护交付文件时，先沿项目引用区分框架随附的编辑器 DLL 和数据库运行文件。XML、dir.list 与工作簿是源输入。禁止将 `*.xml.bin`、`*.json.bin`、bin/obj 编译产物或个人凭据写入清单。参阅[模板交付规则](assets/AGENTS.md#源文件与交付依赖)。

## 根目录与 Agent 交接

[游戏根指南](assets/_Template_Root/AGENTS.md.tmpl)只保留全仓工作规则、关卡与战斗配置、原工程开发验证和模块入口。把环境准备、命令和排查步骤留在对应技能中。按任务读取所属模块的 AGENTS.md。生成的 `.deepcore-init.json` 在 outputs 中记录 rootGuide、rootSkills 和 skillCheck。根目录保留构建与验收入口。模块源码回所属目录，临时截图和排查记录放 `.output/<任务>/`，不随仓库提交。

| 新工程根技能 | 使用场景 |
| --- | --- |
| [project-build](assets/_Template_Root/Skills/project-build/SKILL.md.tmpl) | 接手、恢复依赖、构建、导表与离线回读 |
| [local-debug](assets/_Template_Root/Skills/local-debug/SKILL.md.tmpl) | 先只读核实端口归属，按需启停、联机排查。默认连接独立开发数据库 |
| [battle-integration](assets/_Template_Root/Skills/battle-integration/SKILL.md.tmpl) | 玩法从源表与编辑器到宿主、客户端和实际玩家入口的验证 |
| [check-git-lfs](assets/_Template_Root/Skills/check-git-lfs/SKILL.md.tmpl) | 只读审查、技能完整性、Git 与 LFS 交付 |

在安装到目标目录之前，生成器先准备对应版本的框架，安装 Battlehub，检查 Unity 技能和 YooAsset，再运行[根入口检查](assets/_Template_Root/Skills/check-git-lfs/scripts/check_skills.py.tmpl)。新仓库、已有空仓库、离线快照和 `--generate-only` 均执行。失败时按报错核对 files.root、模板、技能名、脚本和相对链接，修复源文件再生成。不要靠本机全局技能补缺。

在游戏根复验。只读检查不启动服务。只验证窗口、只查状态和实际联机需分别报告。日常业务验证走 [Checks](assets/_Template_Root/Checks/AGENTS.md.tmpl)，不依赖初始化器。

~~~powershell
python -B .agents/skills/check-git-lfs/scripts/check_skills.py --worktree
~~~

已有工程补齐指南时，先查工作区和暂存区，再对照当前解决方案、构建参数、数据目录与模块指南，逐项合并根入口和缺失的技能。保留项目专用流程、既有技能、忽略项与未提交内容。不要对现有工程重新运行创建命令。提交前后按交付技能检查 `--index` 和 `--ref HEAD`。

## Unity 技能交付

创建时从[清单](assets/init.json)的 files.unity 展开到游戏的 Unity 工程。普通生成、仅生成和离线快照均在安装前执行[独立检查](assets/_Template_Unity/Skills/using-unity/scripts/check_index.py.tmpl)。从 [using-unity](assets/_Template_Unity/Skills/using-unity/SKILL.md.tmpl) 进入客户端调试、DeepCore 接入、构建验收和 37 个专项技能。工具与参考资料随游戏交付，日常使用不需要初始化器。

在生成的 Unity 根运行以下命令。缺文件时查清单、Git 索引和对应模板。摘要不同先对照固定来源版本，勿直接覆盖摘要。项目技能的目录名和 name 必须一致，导航中逐项链接一次。检查不安装可选包，也不代替 Unity 播放验证。

~~~powershell
python -B .agents/skills/using-unity/scripts/check_index.py
~~~

## YooAsset 与客户端打包

YooAsset 是基础工程的必装依赖。所有生成模式都执行[输入检查](assets/_Template_Unity/Skills/unity-build-verification/scripts/check_yooasset.py.tmpl)，缺少锁定依赖、默认包、收集路径、匹配的 .meta 或加载入口时停止安装。生成时只交付源码和配置，Unity 打开后还原包。不得从原游戏复制缓存、已构建资源、账号配置或业务预制体。

先构建业务 DLL 并导表，再按[构建验收](assets/_Template_Unity/Skills/unity-build-verification/SKILL.md.tmpl)使用 **Aurora → 资源打包**。配置收集器、构建资源包和构建 Windows 客户端的入口必须随项目名变化。区分 Unity 模拟加载、Windows 内置包和 GameEditor 的独立 .ab 预览。离线启动检查不得依赖本机相邻的 Data 目录或已启动的服务器。

## Battlehub 与 Unity 预览

Battlehub 随所有生成模式安装。框架完成检出或快照复制后，[安装函数](scripts/template_assets.py)按[文件清单](assets/_Template_Unity/BattleEditor/FrameworkAssets.txt.tmpl)从 DeepMetaGame.UnityAssets/Assets 逐项复制到游戏 Unity 的 Assets。生成记录 outputs.battlehub 指向 RTHTransformHandles.prefab，outputs.unityPreview 指向 BuildPlayer.ps1。缺源文件、配套 .meta 或只有 LFS 指针时先恢复源仓，禁止拿 Library 缓存补齐。

1. 在主 Unity 工程检查 Assets/Battlehub、Plugins/DeepCore/Battle、工具栏脚本与图标。首次构建由 Client.UnityAssets 交付 DeepMetaGame.UnityPreview 及依赖。已安装对应 Unity 时 Build.ps1 会从内置包补入 TMP 基础资源。未安装时仍可完成 .NET 构建，安装后重新执行 Build.ps1。
2. 按[战斗预览](assets/_Template_Unity/Skills/unity-battle-preview/SKILL.md.tmpl)在主工程检查预制体。执行 .\Build.ps1 -PublishSkills -UnityPreview -Verify -VerifyWindow，核对窗口、预览握手、1001 相机和 F5 主角。实际从场景窗口检查点选和 Gizmo。原生窗口自检无法覆盖这些项目。
3. 升级现有项目时合并对应 .slnx、Client.UnityAssets、Win32Editor、Build.ps1、Packages 和 Unity 输入。按现有项目的 GUID 和脚本定制逐项核对，保留已有场景、材质和业务预览。升级 Unity 后按当前版本重新导出受影响的 Windows 包。

## MCP 接入与验证

- [构建脚本](assets/_Template_Root/Build.ps1.tmpl)把 .NET 10 的服务、[游戏 Worker](assets/_Template_SLN/Rogue/Rogue.EditorWorker/Program.cs.tmpl) 和导表工具分别发布到 `Data/GameEditor/tools/{mcp,worker,tables}`，通过 Win32Editor 的 `--deepeditor-mcp-catalog` 导出桌面工具描述。升级旧工程时同时合并解决方案、项目引用、构建脚本和检查入口，更新同版本的框架源码及编辑器发行 DLL。
- 用 `Build.ps1 -PublishSkills -Verify` 核对发布件与桌面目录，再用 `Check.ps1` 通过 stdio 初始化服务、列出工具、核对项目根并回读场景 1001。服务参数 `--root` 指向当前游戏的 Data/GameEditor。服务无法识别项目时检查同一目录下的 `bin/<游戏>.Win32Editor.exe` 与 `tools/worker/<游戏>.EditorWorker.exe`，不要复用其他游戏的工具目录。
- 以新游戏名称分别验证默认子模块与 `--snapshot`。两种交付都要带上 [MCP 操作技能](../deepeditor-mcp/SKILL.md) 与项目检查入口。无窗口检查只验证工具目录和离线调用，桌面、Unity 预览及项目插件另行实测。
- 复验原插件兼容性时，先正常退出本项目的编辑器。在 `Data/GameEditor/bin` 下用 `Start-Process .\Aurora.Win32Editor.exe -ArgumentList '--no-deepeditor-mcp','--check-window' -Wait -PassThru -WindowStyle Hidden` 运行窗口自检。替换为本项目名，检查退出码为 0、日志无启动异常且测试期间本项目的 UI 管道没有侦听。保留未实现 `IEditorToolProvider` 的原有游戏插件。

## 编辑器窗口验收

- [启动程序](assets/_Template_SLN/Rogue/Rogue.Win32Editor/Program.cs.tmpl)在创建任何控件前设置与 DeepEditorMain 相同的 DPI 模式与视觉样式。旧布局若有可见标签却没有活动标签，先保留原文件再恢复默认布局。保留其他个人设置和有效布局。
- `OnLoadingOver` 早于默认布局重置。窗口自检在 `OnEditorLoaded` 后等到下一次 UI 消息处理，检查工作空间、预览、属性和控制台的停靠状态。运行 `Build.ps1 -Verify -VerifyWindow` 前关闭本工程编辑器。自检会将旧日志改名留存，避免短日志末尾混入旧异常。
- 用 `Data/GameEditor/GameEditor.bat` 正常启动并确认各面板显示，正常退出使布局落盘。再次打开，从列表双击 `1001-Training Ground`，检查独立场景窗口的 `Player Spawn` 和主窗口的 `1001-Sample Hero`。只验收加载时退出不保存场景。关闭后核对本次 `bin/GameEditor.log` 有对应的 `PreviewUpdate`，没有 `Invalid Content`、`SetParentHandle`、`ResetDockingLayout` 或其他异常。记录首次启动、重开和场景加载的结果。

## 初始化验收

维护初始化器时，在 DeepCore 根目录运行 `python -B .agents/skills/deepcore-init/scripts/test_framework_git.py`。测试会在临时目录检查新建仓库、保留已有属性、失败回滚、拒绝覆盖和显式离线模式。还会模拟缺失根技能与 Unity 技能、误改只读范围、断链和 Git 漏交脚本。

在生成工程根目录执行。默认模式检查 `.gitmodules` 的路径与远端，`git ls-files --stage -- AuroraSLN/DeepCore` 应只有一条 `160000` 记录，提交号与子模块 HEAD、首次生成的 `.deepcore-init.json` 中 `framework.revision` 一致。仅暂存子模块注册所需的两项。若出现数千个普通源码文件，先停止提交，核对是否误用了快照。只对已注册的子模块使用 `git submodule update --init --recursive`，再执行 `git -C AuroraSLN/DeepCore lfs pull`。仅修改工作簿时执行 `.\Data\Templates\Export_XLS.bat`。

```powershell
.\Build.ps1 -PublishSkills -Verify -VerifyWindow
.\Check.ps1
```

| 验收阶段 | 观察结果 |
| --- | --- |
| Agent 接手 | 从根 AGENTS.md 找到四个根技能和模块指南。核对只读任务、构建、联调和交付分流，复验根入口和 Unity 技能，确认 `.output/` 被忽略。 |
| Git 与 LFS | `git submodule status` 无减号、加号或冲突标记，`git -C AuroraSLN/DeepCore lfs fsck --objects HEAD` 通过。发布后 `Data/GameEditor/.agents/deepcore-revision` 为子模块提交号。显式快照应使用 `snapshot-` 前缀。 |
| 模板可移植性 | 分别创建默认工程、带签到的工程和多模块工程。再从新工程携带的 DeepCore 创建另一个项目名，确认无原工程路径、部署凭据或未选业务。 |
| 编译与分发 | 检查 17 个业务工程与 `0.Library` 中的框架项目。默认共 67 个项目。用 `Build.ps1 -Verify` 对照 NuGet 还原图，确保解决方案包含所有直接和传递引用。用 Visual Studio 验证解决方案加载和生成。另查双端协议和反射、ORM、工具、Unity DLL 范围、编辑器插件与技能副本。独立验收项目不得进入游戏解决方案。 |
| 战斗和配置 | 离线验收经过 BattleHost 和双端编解码，并用 Unity 启动时的客户端管理器读取 `Data/GameEditor/data/data.gz.bytes`，核对场景 1001 的标题。缺包或标题不符时检查 Tools 的 `SaveToMeta()` 并重新导表。修改训练场景表标题后只导表，确认 Battle DLL 哈希不变且回读新标题，再恢复源表。编辑器列表定位 1001、修改、保存、重开，复查出生单位、GUI、行为树及资源。 |
| 真实联机 | 按[本地调试](assets/_Template_Root/Skills/local-debug/SKILL.md.tmpl)配好本地 Redis、MySQL、开发账号和令牌。启动一个 Server.Main 后才能执行 `.\Check.ps1 -Gate`。该入口可能创建开发角色。另查拒绝登录、越权选角、切角、断线重连、进出 Area、持久化与服务停止。 |
| YooAsset | 检查 BasePackage、MPQFiles 的报告和内置清单。实际运行 .output/Windows 下的客户端加 -yooCheck，核对两个离线包、登录字体和战斗聚合数据。 |
| Unity | 用指定版本打开生成的 Unity 工程，验证启动、登录、选角、查询与界面更新。可选签到另验领取、重复请求、角色隔离、跨日和重启读盘。 |
| 输出 | 分别说明已完成、失败、未执行及原因。提供工程根、根指南、跨模块技能、解决方案、编辑器、Unity 场景和后续入口。 |

读到 LFS 指针时还原同版本文件。缺注册时从 feature.json、模块生命周期和生成输入逐层排查。训练场景按 ID 可读但列表缺失时检查 scenes/dir.list。禁止用离线通过推断真实服务、数据库、Unity 和编辑器预览有效。
