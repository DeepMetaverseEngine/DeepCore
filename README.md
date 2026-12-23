# DeepCore 游戏开发框架

DeepCore 提供 C# 战斗、编辑器接口、消息生成、Gate、Session、Logic、Area 与存储基础设施。拿到完整的 DeepCore 源码后，按下面的步骤就能从空目录创建独立游戏。示例项目代号为 Aurora。

## 把这段话交给 Agent

> 请从本 README 所在目录创建 Aurora，目标为 D:\Games\Aurora。先确认依赖和目标目录，再调用仓库内的 deepcore-init。保留已有文件。默认使用基础工程，按明确需求选择业务模块。生成后分开报告编译、离线验收、真实联机、Unity 与编辑器窗口的状态。返回工程根、根指南与技能目录、解决方案、GameEditor 和 Unity 场景路径。

### 1. 检查输入

- 使用 Windows、Python 3.8+、Windows PowerShell、.NET 10 SDK 和 Windows Desktop Runtime，以及可还原所需依赖的 NuGet 源或缓存。确认 `python --version`、`dotnet --list-sdks` 和 `dotnet --list-runtimes`。单独运行编辑器成品和日常编译无需 Python。
- 使用带有 [deepcore-init](.agents/skills/deepcore-init/SKILL.md)、[模板清单](.agents/skills/deepcore-init/assets/init.json)、.outputs/net10.0-windows 发行 DLL 的同一版本。Git 检出后执行 `git lfs pull`。离线包保留隐藏文件和真实工作簿。只拿到编辑器成品时另取完整源码。
- 代号用英文字母开头，后接字母、数字和下划线，避开 C# 关键字、Windows 设备名、DeepCore 及框架已有命名空间。目标可以是尚不存在的目录、空目录或除 `.git` 外至多有 `.gitattributes` 的仓库根目录。已有 Git 元数据与属性文件保留。目标不能与输入目录相互包含。
- 默认从 DeepCore 的 Git 检出创建子模块。核对 `git remote get-url origin` 为团队可访问且不含凭据的远端，并确认 `git rev-parse HEAD` 对应的提交已在远端发布。离线源码包需显式指定 `--snapshot`。

### 2. 创建并构建

从 DeepCore 源码根目录执行。将项目代号和目标路径换成自己的值。

```powershell
$Game = 'Aurora'
$Dest = 'D:\Games\Aurora'
python -B .\.agents\skills\deepcore-init\scripts\init_project.py --name $Game --dest $Dest
if ($LASTEXITCODE) { throw '创建或构建失败，请从最后一条日志定位原因' }
Set-Location -LiteralPath $Dest
```

默认使用或初始化游戏 Git 仓库，暂存 `.gitmodules` 与 `AuroraSLN/DeepCore` 子模块引用，不自动提交。生成 17 个业务工程，在解决方案的 `0.Library` 中列出 50 个框架项目，编译 Release，导出表格、交付 Unity DLL、发布编辑器技能和 MCP 工具并运行离线检查。数据库、Gate、Unity 与编辑器窗口单独启动。`--generate-only` 跳过构建和业务验收，默认仍注册子模块。所有模式都会在安装前检查根指南、跨模块技能和 Unity 技能。`--core` 选择另一份完整框架，同时切换到那份框架的脚本、模板与验收工具。

首次生成可加 `--with-sign-in` 选择[签到范例](.agents/skills/deepcore-init/references/features/seven-day-sign-in/README.md)。也可重复传 `--feature chat --feature mail`。聊天、公会、邮件、玩家名称、排行和社交只提供可选的通用源码，由游戏定义协议、授权和存储绑定。见[功能组合约定](.agents/skills/deepcore-init/references/architecture.md)。

#### 工程模板从哪里来

| [模板规范](.agents/skills/deepcore-init/assets/AGENTS.md)中的目录 | 新项目中的位置 |
| --- | --- |
| [`_Template_Root`](.agents/skills/deepcore-init/assets/_Template_Root/) | 游戏根、AGENTS.md、[跨模块技能](.agents/skills/deepcore-init/assets/_Template_Root/Skills/)、Build、Checks、Git/LFS、Artist、Docs |
| [`_Template_SLN`](.agents/skills/deepcore-init/assets/_Template_SLN/) | AuroraSLN，DeepCore 默认作为子模块，Rogue 子目录展开为 Aurora |
| [`_Template_Data`](.agents/skills/deepcore-init/assets/_Template_Data/) | Data，包含 Excel、独立导表入口、GameEditor 与 FGUIEditor |
| [`_Template_Unity`](.agents/skills/deepcore-init/assets/_Template_Unity/) | AuroraUnity，包含必装的 Battlehub 与 YooAsset、战斗预览 Player 源码、场景、启动、会话适配、UI、Packages、ProjectSettings 和 [Unity 技能导航](.agents/skills/deepcore-init/assets/_Template_Unity/Skills/using-unity/SKILL.md.tmpl) |

[初始化入口](.agents/skills/deepcore-init/scripts/init_project.py)按[文件清单](.agents/skills/deepcore-init/assets/init.json)从工作区提取模板。游戏的 `.deepcore-init.json` 记录初始化方式和入口。子模块固定到源仓库 HEAD，未提交的框架修改不会进入子模块。只有 `--snapshot` 使用离线副本，按索引选取工作区文件并过滤维护端原稿和构建缓存。

从 Git 克隆游戏后执行 `git submodule update --init --recursive`、`git lfs pull` 和 `git -C AuroraSLN/DeepCore lfs pull`。用 `git ls-files --stage -- AuroraSLN/DeepCore` 核对只有一条 `160000` 记录，并用 `git submodule status` 核对检出版本。

### 3. 核对生成结果

接手已有游戏先读游戏根 `AGENTS.md`，按任务进入构建、本地调试、战斗接入或 Git 与 LFS 检查。根入口可以用 `python -B .agents/skills/check-git-lfs/scripts/check_skills.py --worktree` 复验。临时材料按需放在被忽略的 `.output/`。日常运行 `.\Check.ps1` 无需初始化器。

以下是 `Aurora` 首次构建成功后的主要目录。`Artist/` 和 `Docs/` 初始只含各自的工作指南。换项目名时，`AuroraSLN`、`AuroraUnity` 和 `Aurora.*` 一起换前缀，`Artist`、`Data`、`Docs` 和 `DeepCore` 保持原名。

```text
Aurora/
├── AGENTS.md                           全仓规则、配置规范、原工程验证与模块入口
├── .agents/skills/                     跨模块开发与交付
│   ├── project-build/
│   ├── local-debug/
│   ├── battle-integration/
│   └── check-git-lfs/
├── Build.ps1                           构建、导表和编辑器自检
├── Check.ps1                           默认离线验收，-Gate 连接开发服
├── Checks/                             独立验收源码，不加入业务解决方案
│   └── AGENTS.md                       验收范围与排错方法
├── .deepcore-init.json                 清单版本、摘要、选装模块和交付路径
├── Artist/                             可编辑美术源稿
├── Data/
│   ├── AGENTS.md                       配表、场景和导表规范
│   ├── Templates/
│   │   ├── excel/                      策划工作簿
│   │   │   └── T_Scene.xlsx            场景表与主键示例
│   │   ├── Export_XLS.bat              使用本项目 Tools 导表
│   │   └── Export_All.bat              全量导出入口
│   ├── FGUIEditor/
│   │   ├── Aurora.fairy                FairyGUI 工程
│   │   └── assets/                     界面包源文件
│   └── GameEditor/                     构建后可整体交付
│       ├── GameEditor.bat              启动入口
│       ├── AGENTS.md                   编辑器使用说明
│       ├── .agents/skills/             随包的开发和编辑器技能，不含初始化器
│       ├── bin/                        编辑器程序、插件和依赖
│       ├── tools/                      MCP 服务、游戏 Worker、导表工具及各自依赖
│       ├── bin_unity/                  -UnityPreview 构建的 Windows Player
│       ├── data/                       全局配置和可编辑数据
│       │   ├── scenes/                 1001.xml 与场景索引 dir.list
│       │   └── units/                  1001.xml 与单位索引 dir.list
│       ├── templates/                  运行时表数据目录
│       ├── res/                        资源目录
│       └── code/                       项目扩展代码目录
├── Docs/                               策划案、技术说明和验收记录
├── AuroraSLN/
│   ├── AGENTS.md                       模块维护边界
│   ├── Directory.Build.props           框架和游戏构建配置
│   ├── DeepCore/                       公共框架源码及发行库
│   │   └── .agents/skills/deepcore-init/assets/   可复用的模板清单与入选文件
│   └── Aurora/
│       ├── Aurora.slnx                 游戏主解决方案
│       ├── AGENTS.md                   工程分工和模块开发规范
│       ├── Aurora.Battle/              战斗公共层，含单独的 AGENTS.md
│       │   ├── Constants.cs            消息号和常量
│       │   ├── Extensions.cs           强类型访问
│       │   ├── Client/                 出战快照
│       │   ├── Data/                   数据工厂与数据中心
│       │   │   ├── Battle/             模板扩展、动作与通知
│       │   │   ├── Scene/              场景能力
│       │   │   ├── Table/              行类和工作表注册
│       │   │   │   └── Require/        共享条件
│       │   │   ├── World/              领域数据聚合示例
│       │   │   └── GUI/                编辑器控件元数据与显示节点
│       │   ├── Host/                   场景、权威模拟、实体和工厂
│       │   │   ├── IBattleMode.cs      独立玩法的场景与运行时契约
│       │   │   ├── API/                行为树条件与动作
│       │   │   ├── Buff/               状态实例
│       │   │   ├── Item/               地面物品实例
│       │   │   ├── Unit/               玩家与其他实体扩展
│       │   │   └── Spell/              法术实例
│       │   └── Slave/                  客户端战斗镜像与工厂
│       ├── Aurora.BattleHost/          战斗装配类库
│       │   ├── Host/                   选择玩法，统一建区与本地运行时分派
│       │   └── Runtime/                默认本地战斗运行时
│       ├── Aurora.Protocol.Data/
│       │   ├── AuroraServerList.cs     双端共享的公开服表
│       │   ├── Data/                   共享数据类型
│       │   └── Protocol/Client/        客户端请求、回包和推送
│       ├── Aurora.Protocol.Server/
│       │   └── Service/                服务间协议
│       ├── Aurora.Gen/                 构建时的代码生成器
│       ├── Aurora.Gen.Client/          客户端编解码器与反射
│       ├── Aurora.Gen.Server/          服务端编解码器与 ORM
│       ├── Aurora.Client.Common/       通用客户端模块、会话和缓存
│       ├── Aurora.Client.UnityAssets/  Unity DLL 交付
│       ├── Aurora.Client/
│       │   ├── AuroraGateClient.cs     Gate、登录和选角
│       │   ├── Battle/                 本地开局入口
│       │   └── Modules/                客户端模块
│       ├── Aurora.Server.Common/       独立的通用服务组件及存储接口
│       ├── Aurora.Server/              宿主和角色服务共用的类库
│       │   ├── AuroraGateServerManager.cs  项目管理器与验证器工厂
│       │   ├── AuroraGateServerManager.Mapping.cs     角色主数据与快照映射
│       │   ├── AuroraGateServerManager.ServerList.cs  公开服表校验
│       │   ├── AuroraGateServerManager.Battle.cs      Area 建区
│       │   ├── AuroraServerConfig.cs   宿主传入的验证器工厂
│       │   ├── DevelopmentPassport.cs  开发身份验证
│       │   ├── BusChannel.cs           服务间发布和订阅
│       │   └── TimeUtil.cs             服务端统一时钟
│       ├── Aurora.Service.Logic/
│       │   └── Modules/                服务端角色模块
│       ├── Aurora.Server.Main/         进程与服务入口
│       │   ├── Aurora.ServerMain.csproj 启动项目
│       │   ├── Program.cs              初始化和进程退出
│       │   ├── AuroraGateMainLoop.cs   监听与服务类型映射
│       │   ├── AuroraLauncherService.cs 服务启动
│       │   ├── AuroraGateService.cs    登录入口与连接分派
│       │   ├── AuroraSessionService.cs 角色归属与数据一致性校验
│       │   └── Configuration/          开发环境配置读取
│       ├── Aurora.Tools/               独立导表和烘焙入口
│       ├── Aurora.EditorWorker/        MCP 游戏工厂与项目工具注册
│       └── Aurora.Win32Editor/         编辑器装配与打包
└── AuroraUnity/                        用 Unity Hub 打开的目录
    ├── AGENTS.md                       Unity 工程规范
    ├── Assets/
    │   ├── Battlehub/                  运行时选择、变换手柄、工具栏和 RTH 代理
    │   ├── Art/                        BasePackage 收集的项目预制体
    │   ├── Editor/                     战斗编辑器菜单、预制体检查和 YooPackageBuild
    │   ├── MPQFiles/                   客户端可交付的原始文件，自动同步战斗聚合包
    │   ├── YooAssetSettings.asset      两个默认包及其分组和收集规则
    │   ├── Plugins/DeepCore/Battle/    BattleBootstrap 与 BaseBattleRoot
    │   ├── Plugins/Library/            构建复制的客户端与预览 DLL
    │   ├── Scenes/Startup.unity        客户端启动场景
    │   └── Scripts/
    │       ├── Bootstrap/Startup.cs     初始化与逐帧更新
    │       ├── Bootstrap/GameAssets.cs  资源模拟、离线加载及 DeepCore 数据接入
    │       ├── Client/ClientSession.cs  登录、创角与进入会话
    │       └── UI/LoginPanel.cs         开发登录界面
    ├── BattleEditor/                   预览 Player 构建入口、脚本与框架资源清单
    ├── Packages/                       Unity 包依赖
    └── ProjectSettings/                Unity 版本和构建设置
```

先读[工程规范](.agents/skills/deepcore-init/assets/_Template_SLN/Rogue/AGENTS.md.tmpl)、[战斗开发规范](.agents/skills/deepcore-init/assets/_Template_SLN/Rogue/Rogue.Battle/AGENTS.md.tmpl)、[数据指南](.agents/skills/deepcore-init/assets/_Template_Data/AGENTS.md.tmpl)和[Unity 入口](.agents/skills/deepcore-init/assets/_Template_Unity/AGENTS.md.tmpl)。新工程内各级 AGENTS.md 已代入项目名。

#### 服务端项目怎样引用

```text
Aurora.ServerMain ────→ Aurora.Service.Logic ────→ Aurora.Server
        └────────────────────────────────────────→ Aurora.Server
Aurora.Server.Common ─→ DeepCrystal
```

[Server.Main](.agents/skills/deepcore-init/assets/_Template_SLN/Rogue/Rogue.Server.Main/AGENTS.md.tmpl) 是启动目录，项目文件和程序集名为 `Aurora.ServerMain`。主循环选择服务类型、配置网络并注入验证器。[Server](.agents/skills/deepcore-init/assets/_Template_SLN/Rogue/Rogue.Server/AGENTS.md.tmpl) 是 netstandard2.1 类库，供启动工程和角色服务共同使用。它负责项目级身份验证、角色映射、服务端服表、Area 建区、时钟与通道。通用组件独立放在 Server.Common。完整依赖和扩展入口见[架构说明](.agents/skills/deepcore-init/references/architecture.md)。

#### 共享数据定义，分端生成代码

按使用范围选择定义的位置。两端都要读的类型放在 `Aurora.Protocol.Data`，只有服务间需要的类型放在 `Aurora.Protocol.Server`。后者可以引用前者。**数据是否共享、哪一端能编解码、是否生成 ORM 映射，分别判断。**

```text
Aurora.Protocol.Data   ──┬─→ Aurora.Gen.Client  → Unity、GameEditor、服务端对外入口
  RoleSnapshot           │
                         └─→ Aurora.Gen.Server  → 服务间通信、ORM 映射
Aurora.Protocol.Server ────↗
  RoleSync
```

- **对外协议**　[角色快照](.agents/skills/deepcore-init/assets/_Template_SLN/Rogue/Rogue.Protocol.Data/Data/RoleSnapshot.cs.tmpl)只定义一份 `RoleSnapshot`。它实现 `ISerializable`，通过 `[MessageType]` 分配稳定编号。客户端和服务端都能编解码 `RoleResponse.State` 中的这份数据。
- **服务间协议**　[RoleSync](.agents/skills/deepcore-init/assets/_Template_SLN/Rogue/Rogue.Protocol.Server/Service/RoleSync.cs.tmpl) 复用同一份 `RoleSnapshot`。该消息只注册到 `ServerCodec`。服务端宿主可以同时引用两个生成库，对外连接用 `ClientCodec`，内部通信用 `ServerCodec`。两套消息的编号在服务端合并后仍须唯一。
- **存储**　`RoleSnapshot` 同时实现 `IObjectMapping`，用 `[PersistType]` 和 `[PersistField]` 声明持久化信息。数据类型仍在 `Aurora.Protocol.Data.dll`，生成的 `RoleSnapshotMapping` 编译进 `Aurora.Gen.Server.dll`。服务间消息也可独立选择是否映射。
- **字段范围**　[消息模板](DeepTools.CodeGen/csharp-code-define.xml)和 [ORM 模板](DeepTools.CodeGen/csharp-orm.xml)独立处理字段。以 `RoleId` 为例，`[PersistField]` 决定 ORM 自动跟踪。它在回包中的读写由消息编解码器处理。若某些数据只允许服务端读取，回包应单独选取可公开的字段。共享数据定义也不意味着客户端有权写入存档。

单独构建 `Aurora.Client` 只触发客户端生成。新增协议程序集时，在对应的生成工程加引用，并在 [Aurora.Gen 的生成入口](.agents/skills/deepcore-init/assets/_Template_SLN/Rogue/Rogue.Gen/Program.cs.tmpl)选择消息和映射输入。两个生成工程各自管理 `obj/` 下的输出，不要手改生成代码。

#### 沿业务调用链扩展

- **战斗**　[BattleHost](.agents/skills/deepcore-init/assets/_Template_SLN/Rogue/Rogue.BattleHost/AGENTS.md.tmpl) 是类库。Battle 提供公共实体、数据、Host 和 Slave。新玩法建立独立 DLL 并引用 Battle，由 BattleHost 引用玩法 DLL，统一分派编辑器、客户端与 Area 所需的工厂。训练场景的帧推进和断言归[独立验收](.agents/skills/deepcore-init/assets/_Template_Root/Checks/)。
- **角色服务**　[主循环](.agents/skills/deepcore-init/assets/_Template_SLN/Rogue/Rogue.Server.Main/RogueGateMainLoop.cs.tmpl) 复用 MMO 服务。客户端先连 Gate 和 Connect，再经 Session 选角。[Session](.agents/skills/deepcore-init/assets/_Template_SLN/Rogue/Rogue.Server.Main/RogueSessionService.cs.tmpl) 核对角色索引、快照和主数据。客户端 [ClientRoleModule](.agents/skills/deepcore-init/assets/_Template_SLN/Rogue/Rogue.Client/Modules/ClientRoleModule.cs.tmpl) 经 GameSession 请求，[RoleModule](.agents/skills/deepcore-init/assets/_Template_SLN/Rogue/Rogue.Service.Logic/Modules/RoleModule.cs.tmpl) 从 Service.RoleID 取身份并回包。新增模块分别在两端 OnInitModules 注册，保留基类装配的 AreaModule。
- **数据**　在 Excel 维护策划值，Battle/Data/Table 定义强类型行并注册。运行 `.\Data\Templates\Export_XLS.bat` 调用 Tools，生成 JSON、注册表二进制及 Unity 启动所需的 `Data/GameEditor/data/data.gz.bytes`。修改数值后重新导表，离线验收会复用原业务 DLL，核对 Host、Slave 和客户端聚合包中的场景标题。重新构建保留编辑器保存的场景与单位。

### 4. 验收与交付

**YooAsset 是必装组件。** 普通生成、`--generate-only` 和 `--snapshot` 都会交付依赖清单、锁文件、[收集配置](.agents/skills/deepcore-init/assets/_Template_Unity/Assets/YooAssetSettings.asset.tmpl)、[构建入口](.agents/skills/deepcore-init/assets/_Template_Unity/Assets/Editor/YooPackageBuild.cs.tmpl)和[运行时加载器](.agents/skills/deepcore-init/assets/_Template_Unity/Assets/Scripts/Bootstrap/GameAssets.cs.tmpl)。生成前检查输入，首次打开 Unity 时由 UPM 还原依赖。首次播放或打包前先完成游戏根目录的构建和导表。

1. 在 Unity 选择 **Aurora → 资源打包 → 配置收集器**。默认 BasePackage 收集 `Assets/Art` 下的预制体和登录字体，MPQFiles 收集 `Assets/MPQFiles` 下的原始数据。导出的 `Data/GameEditor/data/data.gz.bytes` 在播放和打包前自动同步。
2. 选择 **构建资源包** 查看两个包的报告及内置目录。选择 **构建 Windows 客户端** 会重新打包，并生成 `.output/Windows/Aurora.exe`。启动场景在 Unity 中使用模拟模式，Windows 玩家端从 StreamingAssets 离线加载，无需随包交付游戏工程或 GameEditor。
3. 按[构建验收技能](.agents/skills/deepcore-init/assets/_Template_Unity/Skills/unity-build-verification/SKILL.md.tmpl)运行 `-yooCheck`，核对两个包、字体与战斗数据的实际加载结果。战斗编辑器 F5 仍走独立的预制体导出和预览流程。

**Battlehub 是必装组件。** 初始化器从锁定的 DeepCore 按[资源清单](.agents/skills/deepcore-init/assets/_Template_Unity/BattleEditor/FrameworkAssets.txt.tmpl)把源码、预制体、图标和配套 .meta 放入 Unity 主工程。即使仅生成源码也应看到 AuroraUnity/Assets/Battlehub/RTH/RTHTransformHandles.prefab。安装工程指定的 Unity 和 Windows Mono 构建支持后，在游戏根执行以下命令。

~~~powershell
.\Build.ps1 -PublishSkills -UnityPreview -Verify -VerifyWindow
~~~

在主工程运行 **Aurora → 战斗编辑器 → 检查 Battlehub**。从 GameEditor 打开 1001 场景，检查选中与变换手柄，再按 F5。自动验收覆盖预览连接、场景相机回传和示例角色创建。只运行原生窗口无法验证这三项。发布编辑器须同时交付 bin_unity。详见[战斗预览技能](.agents/skills/deepcore-init/assets/_Template_Unity/Skills/unity-battle-preview/SKILL.md.tmpl)。

Unity 技能在生成阶段自动检查。日常从 AuroraUnity 下的 AGENTS.md 进入，在该目录运行 `python -B .agents/skills/using-unity/scripts/check_index.py` 可独立复验技能文件和导航。

以下命令在新游戏根目录执行。首次仅生成源码时先构建。日常 `.\Build.ps1` 执行构建和导表，单独 `dotnet build` 只编译和交付程序集。需要更新随包技能时加 `-PublishSkills`。有桌面时可另加 `-VerifyWindow`。

```powershell
.\Build.ps1 -PublishSkills -Verify
.\Check.ps1
```

离线检查覆盖工程边界、编解码、映射装配和训练场景。真实联机需要独立的 Redis、MySQL ORM 库与 Gate 库。在服务端进程配置 `Aurora_REDIS`、`Aurora_MYSQL_ORM`、`Aurora_MYSQL_GATE`、`Aurora_DEV_ACCOUNT` 和 `Aurora_DEV_TOKEN`。连接串和凭据通过环境注入。见[本地调试技能](.agents/skills/deepcore-init/assets/_Template_Root/Skills/local-debug/SKILL.md.tmpl)。

```powershell
dotnet run --project .\AuroraSLN\Aurora\Aurora.Server.Main\Aurora.ServerMain.csproj -c Release --no-build
```

开发配置绑定回环地址，使用 19300 至 19302。发布前接入正式身份验证和服务配置。在另一终端传入同一开发账号和令牌，将上文 `.\Check.ps1` 换成 `.\Check.ps1 -Gate` 可验收真实登录、选角、查询和校时。仅在开发库执行，首次可能创建开发角色。另用 Unity Hub 打开 AuroraUnity，从 Startup 场景输入开发账号、令牌和新角色名。单独记录编辑器保存重开、角色切换、重连、Area 入场、数据库回读和 Unity 表现。

交付时列出解决方案、编辑器、Unity 场景和各项结果。只交付编辑器时整体复制 Data/GameEditor，保留 .agents。若创建后还原或构建失败，从已经生成的项目续跑。LFS 指针或文件缺失时恢复同版本源文件。场景按 ID 可读却未列出时先检查 scenes/dir.list 和 units/dir.list。

## 源码发布与本机配置

DeepCore 自带两套 Windows 编辑器引用库。原工程的编辑器引用 `.outputs/net9.0-windows`，新项目模板引用 `.outputs/net10.0-windows`。保留对应的 DLL、DLL 配置、第三方原生依赖以及 DBLauncher 随附的 MySQL 和 Redis。编辑器按 XML 与目录索引维护数据，`*.xml.bin` 和 `*.json.bin` 是可再生成的缓存，发布成品时按项目流程重新烘焙。

新游戏运行 `.\Build.ps1 -PublishSkills -Verify` 后，按 [MCP 使用说明](.agents/skills/deepeditor-mcp/SKILL.md) 配置 stdio。命令指向 `Data/GameEditor/tools/mcp/DeepEditor.McpServer.exe`，参数为 `--root` 和该游戏 `Data/GameEditor` 的绝对路径。项目扩展从 [EditorWorker 的工具注册入口](.agents/skills/deepcore-init/assets/_Template_SLN/Rogue/Rogue.EditorWorker/Program.cs.tmpl) 接入。`.\Check.ps1` 会启动发布的服务，验证工具发现、项目标识和场景 1001 的回读。

独立游戏使用生成后的游戏解决方案。仓库的 `DeepCore.slnx` 供框架维护者使用，其中的编辑器源码项目需要同级的 DeepEditorMain。维护者本机用于阅读 Rogue 原稿的临时解决方案分组不参与分发。

可选的 WebSocket TLS 配置见 [SSocket2 样例](DeepFrozen.Server.SSocket2/appsettings.example.json)和 [SSocketProto 样例](DeepFrozen.Server.SSocketProto/appsettings.example.json)。启用 TLS 时，在对应宿主的配置目录放置本机 `appsettings.json`，指定自己的证书与口令。示例保留配置字段和相对路径，私钥及实际配置由部署环境管理。

## 框架与编辑器参考

创建工程后，从[框架指南](AGENTS.md)进入[引擎框架教程](.agents/skills/deepcore-framework-guide/SKILL.md)，或按任务查阅[全栈开发](.agents/skills/deepcore-fullstack/SKILL.md)、[战斗扩展](.agents/skills/deepcore-battle-extension/SKILL.md)、[战斗制作](.agents/skills/deepcore-battle-authoring/SKILL.md)、[编辑器内容流程](.agents/skills/deepeditor-content-workflow/SKILL.md)和[预览接入](.agents/skills/deepeditor-project-integration/SKILL.md)。

<details>
<summary>查看 DeepMeta 与 GameEditor 界面示例</summary>

<img width="1389" height="744" alt="DeepMeta 示例" src="https://github.com/user-attachments/assets/b0ec5031-1bc2-4d62-a939-a118616007ea" />

GameEditor 支持编辑场景、单位、技能、法术、状态效果、物品、光环、行为树和资源。

<img width="2670" height="1421" alt="GameEditor 战斗编辑器" src="https://github.com/user-attachments/assets/b01ca208-60ec-4ef3-a514-274ad63ffc7e" />

</details>
