# NetServer 消息类型

`IServer`、`ISession` 和会话事件使用 `object` 传递消息、验证输入和验证结果的 Token。
`SendRequestAsync<T>` 和 `HandleMessage<T>` 不再限制 `T` 的序列化接口，消息的实际类型由具体传输实现及其编码器决定。
`BinaryMessage` 的专用重载和事件仍保留。

现有 WebSocket、NetUV 和旧 SuperSocket 实现继续使用 DeepCore 二进制协议：

- 对象消息及握手 Token 须注册所需类型编码器；NetClient 底层协议已同步使用 `object`，普通类无需实现序列化接口。
- 通过 `object` 发送或广播的 `BinaryMessage` 按原二进制消息路径编码。
- 接入其他协议时，可以实现相同的 NetServer 接口，在对应传输实现中编码和解码自己的消息对象。

此次改动不改变现有协议的网络字节格式。接口及委托签名发生变化，消费者需要重新编译；
实现这些接口或绑定会话事件的方法需将相应消息参数改为 `object`，异步消息回调需返回 `Task<object>`。
原有消息类型可以继续传入这些接口。
