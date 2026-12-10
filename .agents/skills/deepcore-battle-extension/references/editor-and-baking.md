# 编辑器插件、词缀与数据烘焙

## 把项目接入编辑器

用项目的编辑器启动程序集引用当前发行版的编辑器 DLL、共享战斗数据和 Host／Slave 装配。通过 `GameEditorLauncher.Main(args, plugin)` 启动。在项目的 `GamePlugin` 派生类构造函数中依次传入五个实现。

```csharp
public GameBattlePlugin() : base(
    new GameBattleCodec(), new GameZoneDataFactory(),
    new GameZoneHostFactory(), new GameZoneSlaveFactory(),
    new GameEditorPlugin())
{ }
```

| 想在编辑器里改变的内容 | 实施位置与验收入口 |
| --- | --- |
| 模板多一个可编辑字段，或场景可挂一个新能力 | 在共享数据程序集定义和注册类型。沿[模板属性与能力](data-and-tables.md)保存、重开，运行时取出该类型并读值。 |
| 增加表格树、资源节点、项目命令 | 在项目编辑器插件扩展对应接口。Rogue 的 `Rogue.Win32Editor/XGamePlugin3D` 通过 `CreateDB`、`CreateRes` 提供表格和资源插件。打开新增节点，核对它使用的工作簿、资源目录或项目命令。 |
| 定制保存和预览 | 项目 `GamePlugin.CreateSaveRuntime()` 可返回与命令行工具共用的保存实现。预览从所选场景、测试主角及展开后的进程参数追踪，正式游戏另查模式装配入口。同一场景的预览后端与正式模式可能不同。 |

编辑器插件构造、预览命令占位符和选中场景的验证见[编辑器接入与预览](../../deepeditor-project-integration/SKILL.md)。只拿到编辑器包时，可以核对启动目录、实际加载的 DLL、所选场景和主角。需要新增项目类型时使用对应项目的插件源码与匹配的编辑器程序集。

## 词缀怎样从编辑器绑定到单位

1. **找到两处源数据。** 在 `CardTemplate.Fields` 编辑字段名、操作和值序列，在目标技能、法术或单位模板绑定具体成员。检查 `UsedTemplates` 的类型和 ID，以及成员路径、动作帧和数组下标。若还有项目选牌表，分清表行主键、关联的战斗卡 ID、项目显示等级和战斗等级索引。持卡行为和运行时模板查找见[词缀与单位模板](../../deepcore-battle-authoring/references/cards.md)。
2. **生成并编译。** 完整保存的深度检查路径会调用 `SaveEditorRuntime.BakeCardCartridges`，继而运行 `CardRuntimeGenerator.Run`。它写入每张卡的 `card_<ID>.cs`（按等级填充、复制受影响字段）、汇总注册文件 `cards.cs` 和词缀代码工程，再调用构建。要改变效果，修改卡与目标模板绑定后重烘焙。改变项目引用时沿 `SaveEditorConfig.inputHostAssemblyName` 与生成工程模板排查。
3. **让消费方注册生成委托。** 将新程序集送到实际运行游戏、预览或编辑器所读的目的地。在使用烘焙代码的入口构造 `FillCartridges`，其构造函数按卡 ID 调用 `CardManager.RegistDelegate`。Rogue 游戏客户端可从 `RogueGateClientManager` 的静态构造函数定位。编辑器和其他宿主分别核对自己的初始化路径。已启用生成委托时，漏掉单张卡的注册会导致该卡填充失败。
4. **在持卡者上验收。** 确认目标进程加载的 `GameEditor.Code.dll` 的位置和版本（或哈希）。记录持卡前、获得、升级后单位有效模板的字段和一次实际施放结果。持卡索引从 0 开始，注意项目展示的「一级」与用于填充的索引。若同名字段在两个目标模板上都被绑定，要分别检查类型和 ID。

**可复查的两级样本。** Rogue 的选牌表 `T_Card` 行 ID **3010** 指向战斗卡 **9100021**，`MaxLevel = 2`。编辑器源为 `data/cards/9100021.xml` 及绑定的目标模板。烘焙后 `code/Cards/card_9100021.cs` 给技能 6100011 的 `Enhance_Damage` 在索引 0、1 分别加 **400、800**，给同 ID 法术的 `BodySize` 分别设为 **1、1.5**。验收时选实际使用这组模板的单位，比较单位持有的技能字段和生成法术的半径。另一项目可以用自己的两级样本执行同样的验证。

## 为项目提供烘焙工具

在项目工具程序集组合 `SaveMain<ACTIVITOR, CODEC, DATA, HOST, SLAVE, DC>`。六个参数依次是类型创建器、codec、数据工厂、Host 工厂、Slave 工厂、项目数据中心。通过 `CreateSaveEditor(editorRoot)` 构造 `SaveEditorRuntime`，用 `SaveEditorConfig` 指明工作簿目录、导出格式和目录、语言源与输出、词缀代码目录等实际使用的路径。Rogue 的 `Rogue.Tools` 让 GUI 和命令行共用 `RogueSaveEditor`，CLI 还接受 `root=<编辑器根目录>`，传给保存器的是其下的 `data` 目录。

| 工作 | 入口与产物 | 接收方核验 |
| --- | --- | --- |
| 只改表格行或列 | 公共 `SaveMain` 的 `xls` 模式调用 `BakeXLS2Json`，按配置导出。Rogue 的 `Data/Templates/Export_XLS.bat` 从 `Data/Templates/excel` 导到 `GameEditor/templates/json`。 | 从导出的对应页按键查值，核对使用散表的项目数据中心。二进制或聚合包消费者还要生成自己的加载产物。 |
| 模板、关卡、表格、跨表引用一起变更 | 默认全量流程调用 `SaveAll`。Rogue 默认深度保存加载节点、生成数据中心和词缀代码，随后用 `OnFinished` 核对 `T_Card.BattleID` 对应模板存在且 `MaxLevel` 匹配。公共工具的 `xls` 快捷入口会提前返回。 | 查具体校验日志、构建退出码及实际文件。Rogue 这项跨表校验记录错误日志，因此成功退出仍要核对错误项。 |
| 词缀代码改变 | Rogue 的 `Data/Templates/Export_All.bat` 运行完整工具、编译 `GameEditor.Code.csproj`，向 Unity 插件目录、编辑器预览 Player 的 Managed 目录和编辑器 bin 复制 DLL。 | 从每个受影响的启动入口确认加载了新 DLL、注册了该卡且效果正确。其他项目按自身部署目标配置复制。 |
| 提取或发布多语言 | 公共工具的 `xls2lang` 将工作簿语言字段抽取到 CSV，`lang2prop` 从维护的语言工作簿生成 Properties。 | 用一个已知键从目标语言的运行目录读取文字。 |

烘焙入口及参数可从 `DeepMetaGame.Tools/SaveAll/SaveMain.cs`、`SaveEditorRuntime.cs` 查到，代码生成器在 `DeepMetaGame.Tools/FuncData/CardRuntimeGenerator.cs`。新增数据类型时，沿「可编辑源 → 本次使用的配置和工具 → 生成文件 → 运行程序的加载入口」各确认一次，以消费方读到的值或观察到的行为结束验收。
