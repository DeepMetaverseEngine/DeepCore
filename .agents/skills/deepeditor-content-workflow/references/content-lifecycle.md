# 覆盖清单：编辑、保存、导出、重读

摆放对象时，场景树的点、区域、装饰、单位、物品和地块分别写进 SceneData 的 Points、Regions、Decorations、Units、Items、Areas。保存后重开，核对对象的 Name、Enable、挂载能力和 NextNames，再按[场景运行规则](../../deepcore-battle-authoring/references/scenes.md)确认 Host 创建了哪类实例。

| 内容 | 编辑器生产路径 | 消费和诊断 |
| --- | --- | --- |
| 单模板及扩展对象 | 在属性面板修改并保存所选节点，按类型、ID 和生成的序列号定位单模板。 | 重开后比较多态类型、ID 和字段值；再用对应 codec 核对运行端读取的值。 |
| 场景、刷怪、事件 | 保存场景后检查 SceneData 的对应集合。项目数据工厂可通过 EditorSavingSceneData、EditorSavedSceneData 参与保存。 | 公共 EditorTemplates.LoadSceneData 在启用二进制且文件可用时先试 .xml.bin，XML 分支还可读取 .host。按实际读盘路径、client_data、缓存和场景 ID 核对。 |
| 模板集合、表数据、卡牌烘焙 | 按项目入口生成表和模板集合，再生成运行时聚合包；卡牌烘焙使用 IGamePlugin.CreateSaveRuntime 提供的实现。 | SaveToMeta 写出 data.bytes 和 XML，启用压缩后可另有压缩包。用聚合数据启动时核对其中的模板值。场景另有 LoadScene 入口；源表、烘焙代码与包路径由项目补全。 |
| 显示资源与体素 | GameEditor 保存资源映射；场景中的资源标识与 VoxelFileName 分别管理。SaveResourceMap 与 SyncSceneVoxel 可定位保存和共享体素操作。 | 数据工厂的 `ZoneDataFactory.cs::CreateVoxelWorld` 用于定位碰撞地形实现。美术包的导出器、清单和加载器依目标项目资源插件确定。验收应同时检查场景显示与角色移动阻挡。 |

**编辑事件树。** 在单位事件面板保存编辑项，再保存拥有它的模板。重开模板，核对 Events 中的节点、作用对象与条件顺序。运行端以绑定对象创建事件集合，HostEventExecutorCollection.Start 为数据节点创建并启动适配器。

**排查“改了没生效”。** 比较三份值：重开节点后的字段、运行入口实际读取的单模板或聚合包、Host 实例持有的最终值。第一步不同则查编辑和保存，第二步不同则查数据根或生成物，第三步不同则查工厂、卡牌覆写或模式分派。保留类型、ID 和一项具体字段值即可复查。

制作触发、分支和延时效果时，按[事件图的连接与保存步骤](event-editing.md)选择正确的保存对象，再从触发端口沿 GUID 核对真正会执行的动作。

## 从资源属性追到真实资源包

1. 在编辑器保存资源标识和扩展属性，在聚合数据中按 ResID 核对。资源包中的实际资产还要在对应平台的包清单中检查。
2. 采用框架可选 Unity 打包工具的项目可从 `BuildRule.cs::BuildAll` 检查按文件或子目录收集的资产、依赖、输出平台与包名。该工具调用 Unity 的 BuildPipeline.BuildAssetBundles 生产平台资源。其他项目在自己的美术工具或资源插件中找到对应的生产者。
3. 采用公共 Unity 加载实现时，可从 `LoaderBundle.cs::LoadImmediate` 检查请求 URL、ABSystemImpl.TryOpenData 的实际字节和 AssetBundle.LoadFromMemory 的结果。再追包内精确的资产名、实例化、模型或特效与场景标记的绑定。验证换模型时，保留旧、新两种可辨认的资源，核对同一 ResID 在编辑器重开、正式加载和实例显示三个位置的值。
