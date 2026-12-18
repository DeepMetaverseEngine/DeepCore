---
name: deepcore-init
description: 从独立的 DeepCore 源码创建游戏，维护工程模板与可选模块，装配战斗、Unity、GameEditor、Gate、Session 和 Logic，并在游戏工程外验收。
---

# 从 DeepCore 创建游戏

先读 [README](../../../README.md) 的环境和目标目录约定。操作流程在本技能内完整给出。只有随编辑器分发的技能时，另取完整框架源码并传入 `--core`。脚本会交给指定框架自己的同版初始化器，模板、可选模块及验收工具一起切换。

## 创建

在 Windows 的 DeepCore 根目录执行。需要 Python 3.8+、.NET 10 SDK、Windows Desktop Runtime、NuGet 依赖和真实的 Git LFS 文件。目标必须与源码目录互不包含。可使用空目录或仅含 `.git` 且索引为空的仓库根目录。保留仓库元数据，发现其他文件时停止。安全的项目代号以英文字母开头，只含字母、数字和下划线，避开保留字及框架程序集名称。

```powershell
python -B .\.agents\skills\deepcore-init\scripts\init_project.py --name Aurora --dest D:\Games\Aurora
```

- 仅展开源码加 `--generate-only`。正常模式生成后执行 `Build.ps1 -PublishSkills -Verify` 和离线 `--check-samples`。不自动启动 Unity、数据库或 Gate。
- 可重复指定 `--feature chat --feature mail` 等选项。`--with-sign-in` 等价于 `--feature seven-day-sign-in`。默认不安装业务。每种选项的输入与安装范围见[模块说明](references/architecture.md)。
- 还原或编译中断时在已生成的游戏根继续构建。不要在非空目录重跑生成。核对 `.deepcore-init.json` 中的游戏名、清单版本、摘要、已选模块与交付路径。

## 维护入口

1. [模板规范](assets/AGENTS.md)说明四个同级目录的归属。[清单](assets/init.json)列出默认 16 个工程和逐文件输入。保留原稿。禁止批量发布 assets 或将其他游戏源码加入默认输入。
2. [源码选择](scripts/template_assets.py)负责限定路径。[渲染脚本](scripts/render_project.py)负责替换前缀、复制二进制、组合功能和建立框架快照。[初始化入口](scripts/init_project.py)处理目标目录、安装和编译。[验收入口](scripts/verify_project.py)只在临时目录展开 [SampleChecks](references/sample-checks/)。
3. 定义工程职责先读[解决方案规范](assets/_Template_SLN/Rogue/AGENTS.md.tmpl)。[战斗库](assets/_Template_SLN/Rogue/Rogue.Battle/AGENTS.md.tmpl)维护通用实体和工厂，[BattleHost](assets/_Template_SLN/Rogue/Rogue.BattleHost/AGENTS.md.tmpl)选择运行时。[数据规范](assets/_Template_Data/AGENTS.md.tmpl)维护工作簿与编辑器数据，[Unity 规范](assets/_Template_Unity/AGENTS.md.tmpl)维护启动、会话适配、UI 和表现。
4. 对照[服务端类库](assets/_Template_SLN/Rogue/Rogue.Server/AGENTS.md.tmpl)和[进程入口](assets/_Template_SLN/Rogue/Rogue.Server.Main/AGENTS.md.tmpl)维护服务端。Server.Main 和 Service.Logic 均引用 Server，Server 不反向引用。Server.Common 独立维护。启动项目位于 `Aurora.Server.Main/Aurora.ServerMain.csproj`。
5. 编辑器日常编译不调用本技能。首次安装或更新公共技能运行 `.\Build.ps1 -PublishSkills`。Git 检出目录中的框架文件按索引路径取工作区的实际内容。新增文件先按所属清单暂存。离线分发使用完整、干净的框架包。只传递选中模板，原始玩法、数据库配置、证书、缓存和生成代码留在原稿。
6. 维护交付文件时，先沿项目引用区分框架随附的编辑器 DLL 和数据库运行文件。XML、dir.list 与工作簿是源输入。禁止将 `*.xml.bin`、`*.json.bin`、bin/obj 编译产物或个人凭据写入清单。参阅[模板交付规则](assets/AGENTS.md#源文件与交付依赖)。

## 规划完成后的统一验收

在生成工程根目录执行。仅修改工作簿时执行 `.\Data\Templates\Export_XLS.bat`。

```powershell
.\Build.ps1 -PublishSkills -Verify -VerifyWindow
python -B .\AuroraSLN\DeepCore\.agents\skills\deepcore-init\scripts\init_project.py --name Aurora --dest . --check-samples
```

| 验收阶段 | 观察结果 |
| --- | --- |
| 模板可移植性 | 分别创建默认工程、带签到的工程和多模块工程。再从新工程携带的 DeepCore 创建另一个项目名，确认无原工程路径、部署凭据或未选业务。 |
| 编译与分发 | 检查 16 个工程、双端协议和反射、ORM、工具、Unity DLL 范围、编辑器插件与技能副本。独立验收项目不得进入游戏解决方案。 |
| 战斗和配置 | 离线验收经过 BattleHost 和双端编解码，并用 Unity 启动时的客户端管理器读取 `Data/GameEditor/data/data.gz.bytes`，核对场景 1001 的标题。缺包或标题不符时检查 Tools 的 `SaveToMeta()` 并重新导表。修改训练场景表标题后只导表，确认 Battle DLL 哈希不变且回读新标题，再恢复源表。编辑器列表定位 1001、修改、保存、重开，复查出生单位、GUI、行为树及资源。 |
| 真实联机 | 按生成的根指南配好本地 Redis、MySQL、开发账号和令牌。启动一个 Server.Main 后才能加 `--check-gate`。该入口可能创建开发角色。另查拒绝登录、越权选角、切角、断线重连、进出 Area、持久化与服务停止。 |
| Unity | 用指定版本打开生成的 Unity 工程，验证启动、登录、选角、查询与界面更新。可选签到另验领取、重复请求、角色隔离、跨日和重启读盘。 |
| 输出 | 分别说明已完成、失败、未执行及原因。提供工程根、解决方案、编辑器、Unity 场景和后续入口。 |

读到 LFS 指针时还原同版本文件。缺注册时从 feature.json、模块生命周期和生成输入逐层排查。训练场景按 ID 可读但列表缺失时检查 scenes/dir.list。禁止用离线通过推断真实服务、数据库、Unity 和编辑器预览有效。
