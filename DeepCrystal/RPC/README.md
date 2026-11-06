# RPC object 消息接口

客户端、服务端及服务间 RPC 的消息入口统一接受 `object`。`IRemoteService`、`IServiceProvider`、`IRpcApplication`、通知监听、批量消息、Wormhole 和 Grid 转发不再要求消息实现 `DeepCore.IO.ISerializable`，`OnRpcReturn<T>` 的响应类型也不再有该约束。

`DeepFrozen.RPC` 的代理、服务队列和 `RpcServiceInvoker` 同步支持普通对象。注册处理函数时仍校验参数数量、请求类型、回调类型和异步返回类型；支持普通类、值类型响应以及现有的 `BinaryMessage` 处理函数。例如：

```csharp
public class LookupRequest { public int Key; }
public class LookupResponse { public string Value; }

[RpcHandler]
public void Handle(LookupRequest request, OnRpcReturn<LookupResponse> callback)
{
    callback(new LookupResponse { Value = request.Key.ToString() });
}

[RpcHandler(typeof(LookupRequest), typeof(LookupResponse))]
public Task<LookupResponse> HandleAsync(LookupRequest request)
{
    return Task.FromResult(new LookupResponse { Value = request.Key.ToString() });
}
```

以上两种注册方式是替代示例，同一服务中同一路由只能注册一次。无参数的 `[RpcHandler]` 从方法签名推断消息类型；对象兜底处理函数使用 `[RpcHandler(typeof(object), typeof(object))]` 和 `OnRpcReturn<object>`，或使用 `[RpcHandler]` 配合 `object` 请求。原来的 `typeof(ISerializable)` 兜底注册及相应方法参数应改为 `typeof(object)` / `object`。

对象仍须由所选协议编解码器支持。使用现有二进制协议时，在通信双方注册一致的类型编号和读写逻辑，例如：

```csharp
factory.RegistClass<LookupRequest>(1001,
    (input, message) => message.Key = input.GetS32(),
    (output, message) => output.PutS32(message.Key));
factory.RegistClass<LookupResponse>(1002,
    (input, message) => message.Value = input.GetUTF(),
    (output, message) => output.PutUTF(message.Value));
```

`IOStreamPool` 的 `DecodeBinary<T>`、`ToSerializable`、`ToBinary` 和 `CloneSerializable` 也接受普通对象；保留原方法名以减少调用方迁移。普通对象按已注册编解码器复制，保持本地 RPC 的消息隔离；`IRpcNoneSerializable` 的本地共享引用行为保留。未注册类型可用于直接的本地 Invoker 分发，经过复制或跨节点传输时仍需编解码支持。装箱为 `object` 的 `BinaryMessage` 保留二进制分发路径。

已有消息的编号、字段编码及生成代码不变。数据定义中的序列化接口保留，因此现有 DTO 可以继续使用。共享库 API 签名已改变，C# 调用方应重新编译，将消息参数、回调和批量集合分别迁移为 `object`、`Action<object>` / `OnRpcReturn<object>`、`ICollection<object>`。

验证已覆盖普通对象及旧 DTO、推断/显式/兜底注册、同步与异步返回、值类型回调、BinaryMessage 转换、错误及恢复、复制隔离、通知监听、两个 RpcServiceNode 的本地调用与二进制适配器调用、批量通知、广播、Wormhole、应用消息及普通对象共享字典。二进制适配器验证使用隔离的内存转发夹具；另已回归真实 TCP / WebSocket 客户端与服务端通信。
