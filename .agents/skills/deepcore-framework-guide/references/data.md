# 用同一组样例读懂三条数据路径

打开 `Gate.Data/Sample/SampleORM.cs`。这个文件把表行、网络协议和存储模型放在一起，便于辨认三个不同的使用者。

| 需求 | 定义和运行入口 | 能证明生效的结果 |
| --- | --- | --- |
| 所有人读取相同配置 | `SampleTable`、`Raw` → 工作簿导出 → `TemplateDataCenter` | 从实际数据根按 id 读到该行 |
| 玩家请求查询 | `SamplePing` → 双端 codec → 角色处理器 → `SamplePong`，推送用 `SampleNotify` | 请求和响应各自字节往返，处理器读到期望值，通知只消费一次 |
| 下次登录还记得 | `SampleORM` → 生成的映射 → 适配器与存储 | 换一个映射实例或进程，用相同业务键回读 |

## 练习一　从工作簿取出一行

`Gate.Data/Sample/SampleTable.xlsx` 的页签是 `Sample`。第 1 行为说明，第 2 行为字段名，第 3 行为类型，第 4 行起为数据。先核对当前项目导表器的格式，再照例填写。以第一条数据为准，区分三种写法。

| 第 2 行的列名 | 第 3 行类型 | 期望的 C# 数据 |
| --- | --- | --- |
| `id`、`value`、`name` | int、int、string | 主键 1，数值 1，名称是字符串 `"90"` |
| `tags[1]` 至 `tags[3]` | 各列 int | 数组 [40, 100, 100]，C# 的 `tags[1]` 是第二项 |
| `raw.number`、`raw.text` | int、string | 嵌套对象 Raw，字段值为 40 和 text |
| `numbers`、`texts` | number_array、string_array | 单格逗号分隔，分别得到 [1, 2, 3, 4] 和 ["a", "b", "c"] |

**最小读表实验**　使用空的练习数据目录作为 `root`，在其中新建目录 `SampleTable.xlsx`，将下面这行精简数据保存成其下的 `Sample.json`。这演示导出后的加载步骤，真实工作簿留在源表目录。

```json
{"Data":{"1":{"id":1,"raw":{"number":40,"text":"text"},"tags":[40,100,100],"numbers":[1,2,3,4]}}}
```

在引用 `DeepCore`、`DeepCore.Template.NewtonJson` 和 `Gate.Data` 的纯 C# 测试宿主中调用 `SampleReader.Verify(root)`。使用默认关闭二进制优先加载的独立进程。本例只读 JSON，因此可传空 codec。生产宿主沿用项目的加载器、codec 和数据中心。

```csharp
using System;
using DeepCore;
using DeepCore.Template.NewtonJson;
using Gate.Data.Sample;

public static class SampleReader
{
    public static void Verify(string root)
    {
        var loader = new NewtonJsonTemplateLoader(false);
        using var center = new TemplateDataCenter(loader, null, "Lesson", root);
        var rows = center.ListenSheet<int, SampleTable>(
            "SampleTable.xlsx", "Sample", nameof(SampleTable.id));
        center.ReloadAll();
        if (!rows.TryGetValue(1, out var row) || row.raw?.number != 40 ||
            row.tags?[1] != 100 || row.numbers?.Length != 4)
            throw new InvalidOperationException("Unexpected sample row");
        Console.WriteLine($"id={row.id} raw={row.raw.number} tags[1]={row.tags[1]}");
    }
}
```

应输出 `id=1 raw=40 tags[1]=100`。把 `raw.number` 改为 41 后重跑，应触发异常。这个反例能排除读错目录或一直使用旧数据。

**接回工程**　`DeepCore/TemplateDataCenter.cs` 构造时会调用带 `[RegistTableAction]` 的无参实例方法。课件的 `Listen` 可监听整本表，`ListenSheet` 指定一个页签，`ListenSheets` 合并多页。注册与加载分开，加载完成后再查键和跨页冲突。构造时若开启 `ENABLE_LOAD_FROM_BIN` 且已提供加载器，会先尝试二进制，成功即返回。改了 JSON 仍读到旧值时检查进程实际选择的产物。真实导表和烘焙见[工作簿与注册](../../deepcore-battle-extension/references/data-and-tables.md)和[工具链](../../deepcore-battle-extension/references/editor-and-baking.md)。

## 练习二　追踪一次编解码

1. 从 `SamplePing.rawdata` 选一段可辨认的测试值。协议的 `[MessageType]` 给出类型编号。请求、响应和通知各有自己的类型，编号和依赖类型必须在收发双方一致。角色身份取自已绑定的会话。
2. 看[生成示范](../../deepcore-fullstack/references/seven-day-sign-in/CodeGen/Program.cs)如何指定契约程序集。`GenSimple_MSG` 分别生成客户端和服务端消息代码，`GenSimple_ORM` 为服务端生成映射。核对两端实际引用和注册的类型。修改源定义后重新生成，避免下次生成覆盖手工修补。
3. 让客户端写、服务端读，再反向写回。比较类型、编号、数组长度、空值和字段内容。请求已解码但没有业务响应时查[处理器与服务路由](services.md)。例中的位置查询只回传场景信息，不能假设 Pong 会原样返回 rawdata。需要能运行的回环请求时用[签到示例](../../deepcore-fullstack/references/seven-day-sign-in/walkthrough.md)。

## 练习三　证明进度确实保存了

- 在 `SampleORM` 中找 `[PersistType]`、`[PersistField]` 与标记为 Primary 的 `uuid`。区分按账号共享、按角色独立以及按活动周期重置的键。对照 `SampleSubMapping` 的嵌套字段和 `IStructWrapper` 的整块更新语义。
- 业务允许首次创建时调用 `LoadOrCreateDataAsync`。例如设置 `mapping.subMapping.rawData`，生成访问器可以标脏。若直接改 `mapping.Data` 中的普通字段，检查是否需要对相应层显式 `SetFieldDirty`。用同一键、新映射、改前改后两个值做对照。
- 对缓存字段，按成功契约等待 `FlushAsync` 或把 `BatchFlush(trans)` 纳入由所有者提交的事务。立即写、立即读等策略看具体生成方法。课件画的 Redis 和 MySQL 是部署示例，确认当前适配器实际写到了哪里。
- 同一业务请求重复两次，再从新进程读回。一次性奖励应只增加一次，另一个业务键应保持原值。跨服务奖励还要验证失败后以同一操作标识重试。可沿 `DeepCrystal/ORM/MappingObject.Generic.cs` 和 `MappingObject.cs` 检查加载和提交。

需要完整练习时，选清样例。[全栈签到](../../deepcore-fullstack/references/seven-day-sign-in/walkthrough.md)用回环会话、真实 codec 和测试 Redis，适合验证跨进程回读。[新工程签到](../../deepcore-init/SKILL.md)用本机演示服务和角色文件；它与正式 Gate 登录、生产数据库各有独立的验收范围。
