# 战斗消息、生成编解码器与服务端存储

同一条关卡规则可以由工作表定义，通过战斗通知传递本局结果，再用持久化对象保存玩家跨局进度。把数据类型写在对应生产方和消费方都能引用的程序集中。只对确实要传输的内容定义线上的字段，只对需要跨局保留的状态设计持久化键和字段。

## 指令从哪里发，结果由谁收

公共基类在 `DeepMetaGame.Data/Message/Messages._.cs`。已有同步状态无法表达本次变化时，按发送方向和作用域选择消息类型。

| 方向 | 基类与接入点 | Rogue 对照 |
| --- | --- | --- |
| 玩家请求 Host 执行动作 | `ObjectAction : BattleAction`。客户端从 actor 发 `SendAction`，Host 从对应单位的 `onAction` 检查当前状态并决定结果。`ObjectAction` 基类通过 sender 绑定玩家，上行报文不携带它的 `object_id`。 | 战斗结果界面发送 `RogueRebirthAction`，`RogueDragonPlayer.onAction` 进入复活处理。 |
| Host 向客户端发布场景结果 | `ZoneNotify : BattleNotify`。Host 在状态确定后用场景的 `PostEvent` 发布，客户端由 `LayerZone.MessageReceived` 等实际订阅点读取。 | `RogueBattleCustomDataNotify` 传递额外奖励来源。Host 写列表，`RogueBattleView` 将来源归入本地结果数据。 |
| 结果附属于某个对象 | `ObjectNotify` 或其派生类 `PlayerNotify`。由 Host 经 `PostObjectEvent` 关联目标对象。扩展读写方法时保留基类处理的对象 ID。 | `RogueGotMoneyNotify` 继承 `PlayerNotify`，对象 ID 由基类读写，金额由派生类读写。 |

给具体消息分配项目范围内唯一、稳定的 `[MessageType]`。下例是新增的场景级进度通知，`GameMsg.StageProgress` 由项目定义。其有效载荷只有一个数，按同一编码写入、读出，并在回收时清零。

```csharp
[MessageType(GameMsg.StageProgress)]
public sealed class StageProgressNotify : ZoneNotify
{
    public int Completed;
    public override void WriteExternal(IOutputStream output) => output.PutS32(Completed);
    public override void ReadExternal(IInputStream input) => Completed = input.GetS32();
    protected override void OnDisposing() => Completed = 0;
}
```

读写顺序、宽度、有无符号、可空标志与集合元素编码构成线上格式。`ObjectNotify` 等有基类数据的类型在两端相同位置调用 `base`。对象池复用的列表在初始化和释放时按所有权清理。订阅者若要在回调后保留信息，应复制所需值。现有消息变更时按目标项目支持的版本组合验证，必要时使用新消息号或项目已有的版本机制。

**用字节验证。** `LocalBattle.SendAction` 直接调用 `Zone.EnqueueAction`，`OnEventHandler` 直接把通知交给 Layer。应另用 `DeepMetaGame.Data.BattleCodec` 包装两端实际装载的 `TemplateManager`，例如发送端 `DoEncode(message, out ArraySegment<byte> wire)`，接收端 `DoDecode(wire, out object decoded)`。校验返回值、具体类型和**解码对象**上的非默认字段，再走一次实际处理。对复用集合连续发送一条有元素和一条空消息。Rogue 的金额通知就是可查的边界例子，`Position` 在 `Init` 里被赋值，但该类的字节读写只处理基类数据和 `Money`。新增需要同步的位置时，应以跨端回读为准。

## 纯数据类型怎样进入 codec

1. 手写源类型。普通行、属性或嵌套数据用项目支持的 `DeepCore.IO.ISerializable` 与字段描述，参与动态类型识别的类按项目规则声明 `MessageType`。战斗消息沿上面的 `IExternalizable` 契约自定义字节布局。类型 ID、类型构造与有效载荷读写是三个独立检查点。
2. 在项目生成工具中纳入**编译后的定义程序集**及依赖，再指定各输出项目。Rogue 的 `Rogue.Gen/Program.cs` 用客户端程序集清单调用 `TryGenSimple_REF` 和 `TryGenSimple_MSG`。服务端用扩展清单调用 `TryGenSimple_MSG` 和 `TryGenSimple_ORM`。自己的项目按运行端选择产物，新增模式程序集中需要共享的数据也要进入相应清单。
3. 生成、编译、装配。Rogue 构建 `Rogue.Gen` 后会执行生成器，之后编译 `Rogue.Gen.Client`、`Rogue.Gen.Server` 和消费程序集。普通数据在 `generated_msg` 中检查类型 ID、构造和字段读写。手写消息在类型构造表中找到 ID，再检查运行时 codec 注册及具体类的 `WriteExternal/ReadExternal`。客户端 `generated_ref` 支持类型创建。将项目 codec 装入编辑器、工具、客户端或服务端各自的真实入口。
4. 同一个项目里也有不同编码用途。`ZoneDataFactory.MessageCodec` 用于消息，`PersistCodec` 用于保存数据，两者的流选项不同。分别用真实消费者做消息往返、模板保存重开、旧数据读取。生成代码的修复源头是数据声明、手写读写、生成器输入或注册配置，修好后重新生成。

首次接入可以从下列包装开始。`Serializer` 是项目生成的 MSG 输出类型，`EditorTemplates` 位于公共数据程序集。新增自定义读写类型后，按两端实际覆盖情况补充程序集注册，并用真实消息往返验证。

```csharp
public sealed class GameBattleCodec : MessageFactoryGenerator
{
    public GameBattleCodec() : base(new Serializer())
    {
        RegistExternalizableAssembly(typeof(Serializer), typeof(EditorTemplates).Assembly);
    }
}
```

## 需要跨局保存的数据

把玩家状态定义在拥有该业务的共享模型或服务端数据层。参考公共样本 `Gate.Data/Sample/SampleORM.cs`。Rogue 的 `Team` 同时参与消息与持久化，手写类声明 `[PersistType]`、`[MessageType(...)]`，实现 `IObjectMapping` 和 `DeepCore.IO.ISerializable`，成员用 `[PersistField]` 标记。可从基础值重新计算的属性在读取时计算即可。只作服务端映射的对象按实际用途选择序列化契约。

例如已有按玩家键存储的记录，现在要保存通关次数并把该数据传给客户端。共享数据类型只需一个字段，`GameMsg.StageRecord` 由项目分配。

```csharp
[PersistType, MessageType(GameMsg.StageRecord)]
public class StageRecord : DeepCore.IO.ISerializable, DeepCore.ORM.IObjectMapping
{
    [PersistField] public int Clears;
}
```

运行服务端的 ORM 生成任务，在 `generated_orm` 查该类型对应的映射类和字段。Rogue 生成的 `TeamMapping` 通过属性 setter 更新字段映射，嵌套字典提供专用映射访问器。业务写入时走生成的 setter 或集合映射，按存储策略等待 `FlushAsync()` 等写入入口完成。以同一业务键和实际适配器重新打开映射，读回一个非默认值和一个嵌套成员。变更存量数据时，再用旧记录检查缺省值。只有配置表或瞬时通知的任务可以在其各自消费端验收。
