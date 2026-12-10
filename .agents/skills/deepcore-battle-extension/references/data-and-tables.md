# 让项目数据可以编辑，也能在战斗中读到

同一个「关卡参数」可以有不同的拥有者。随场景保存、由关卡制作者逐场调整的值放在场景属性或 Ability。按关卡 ID 被界面、Host 等多个消费者读取的值放在表里。若两者同时使用，给场景保存查表键，例如关卡 ID，具体规则由表行提供。这样能判断改哪个源文件，也能在运行时用同一个键排查。

## 扩展模板和场景

1. 在项目共享数据层找到目标模板构造时请求的接口。例如 `SkillTemplate` 请求 `ISkillProperties`，`AttackProp` 请求 `IAttackProperties`。同一项目通常已有对应的属性类，新字段加到现有实现上。单个接口注册多个类型会覆盖原映射。希望策划只给部分场景或标记附加行为时，则选 `SceneAbilityData`、`RegionAbilityData` 等对应作用域的能力类型。
2. 给字段定义类型、编辑器描述和能解释旧数据的初始值。引用模板时沿用当前项目的模板 ID 描述。需要保存或传输的新类型使用项目分配的稳定类型 ID，并加入对应 codec。属性类还要在项目的 `ZoneDataFactory` 构造时注册。以下为攻击属性的写法节选，`GameMsg.AttackProperties` 代表项目已分配的常量。

   ```csharp
   [MessageType(GameMsg.AttackProperties)]
   public class GameAttackProperties : IBaseFuncData, IAttackProperties
   {
       [Desc("按目标当前生命值计算")] public bool UseCurrentHealth;
       [Desc("伤害比例（%）")] public float DamagePercent = 100f;
   }

   // 放入项目数据工厂构造函数
   RegistPropertiesType(typeof(GameAttackProperties));
   ```

3. `CreateProperties<T>(owner)` 先查接口映射，再调用 `CreateProperties(owner, type)`。基类会按注册的具体类型创建实例。若项目已按 owner 重写该方法，也要在相应分支返回新实现。可选 Ability 通过模板或场景的 `Abilities` 集合挂载，在 Host 用 `TryGetComponentAs<T>` 等该集合提供的查找方法消费。检查编辑器能发现具体类型、能添加、重开后仍能读取。
4. 找到真正消费该字段的公式、组件或模板实例，记录它何时读取。Rogue 在 `Rogue.Battle/Data` 注册 `RogueAttackProperties`，Dragon 场景选择 `RogueZoneFormula`，其百分比分支读取攻击属性，按目标**当前生命值**乘比例并向上取整。用初始生命同为 200、当前生命分别为 200 和 80 的目标测试 10% 攻击，可区分当前生命和最大生命两种实现。

公共源码按文件名定位 `ZoneDataFactory.cs`、`AttackProp.cs`、`Template.Skill.cs`、`EditorAbilityData.cs`。选择模板、绑定字段和保存场景的操作见[编辑器内容流程](../../deepeditor-content-workflow/SKILL.md)。

## 从工作簿到能按键取数的表

| 位置 | 实施动作 | Rogue 样本 |
| --- | --- | --- |
| 策划源表 | 按导表器承认的工作表名和列头加字段，给至少两行填写可区分的值。复制同类型列的格式，检查主键类型和唯一性。 | `Data/Templates/excel/T_Stage.xlsx` 的 `T_Stage` 页第 1 行是说明，第 2 行是字段名，第 3 行是类型，第 4 行起是数据。主键为 `StageId`。 |
| 行类型 | 在项目共享数据的 Table 目录定义行模型。字段名、数值范围、枚举值、数组与导出值对应。需要二进制读写时对照相邻行类型接入项目 codec。 | `Rogue.Battle/Data/Table/T_Stage.cs` 的 `ResultType` 是关卡结算配置，`SceneId` 是战斗场景 ID。查关卡仍使用 `StageId`。 |
| 注册与读取 | 在项目 `EditorDataCenter` 派生类的无参实例方法上加 `[RegistTableAction]`，通过 `ListenSheet` 或 `ListenSheets` 指定工作簿、页签和键。用数据工厂的 `CreateDataCenter(root)` 返回该类，给它传入**实际导出目录**。 | `RogueDataCenter.LoadStage` 将三个页签合入 `StagesData`，关卡组件用 `StagesData.Get(stageId)` 读取。多页合并时也要检查跨页主键。 |
| 导出与加载 | 运行项目的导表入口。核对工作簿下对应的页文件，再从运行程序加载的那份表按主键取值。若运行程序读聚合包或二进制表，继续执行生成该产物的步骤。 | `Export_XLS.bat` 运行工具的 `xls` 模式。散表样本是 `GameEditor/templates/json/T_Stage.xlsx/T_Stage.json`。完整烘焙还会生成供二进制加载的产物。 |

单页注册片段可直接对照 `TemplateDataCenter.cs` 的泛型签名。这里假设项目定义了含 `StageId` 的 `StageRow`，并在数据中心暴露 `TableBase<int, StageRow> Stages`。

```csharp
[RegistTableAction]
public void LoadStages()
{
    ListenSheet<int, StageRow>("Stage.xlsx", "Stages", nameof(StageRow.StageId),
        table => Stages = table);
}
```

验证时用同一场景里的关卡键对照源行、导出行、Host 读到的行和最终进度。若表加载后页面显示正确、战斗仍沿用旧值，优先检查启动的数据根、二进制表和 Host 建区时缓存的值。单表导出与全量流程的区别见[数据烘焙](editor-and-baking.md)。
