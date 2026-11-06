# NetClient 消息类型

客户端连接、请求、响应、通知及消息回调使用 `object`。`ConnectUser`、`ConnectedToken`、
握手数据和消息包的 `ReadBody()` 同样使用 `object`。请求、监听和 RPC 回调的泛型不再要求实现序列化接口。
`BinaryMessage` 的专用收发方法仍保留，通过 `object` 发送的 `BinaryMessage` 也按二进制消息路径编码。

默认协议通过 `IExternalizableFactory` 中注册的 `TypeCodec` 创建、读写消息对象。
普通类无需实现 `DeepCore.IO.ISerializable`，但仍须注册类型编号、创建及读写逻辑，例如：

```csharp
codec.RegistClass<MyMessage>(1001,
    (input, message) => message.Value = input.GetS32(),
    (output, message) => output.PutS32(message.Value));
```

TCP、WebSocket、HTTP 及 NetUV 客户端适配器的相应接口已同步。
自定义协议可以实现 `IClientAdapter`，使用自己的消息对象和编码逻辑。
现有消息的网络字节格式保持一致；未注册的对象仍会按原有编码器错误路径处理。

接口、委托和返回类型发生变化，消费者需要重新编译。绑定连接或消息事件的方法需接收 `object`，
无具体响应类型的异步调用返回 `Task<object>`；需要具体类型时可使用泛型调用或显式类型检查。
