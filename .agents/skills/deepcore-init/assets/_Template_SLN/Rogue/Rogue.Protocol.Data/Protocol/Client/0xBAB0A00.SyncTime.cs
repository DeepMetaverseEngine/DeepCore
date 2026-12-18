using DeepCore.IO;

namespace Rogue.Protocol.Data.Client;

[MessageType(ProtocolHead.SyncServerTimeRequest)]
public class SyncServerTimeRequest : RogueRequest
{
    /// <summary>客户端发送时的本地 UTC Unix 毫秒</summary>
    public long ClientSendTime;
}

[MessageType(ProtocolHead.SyncServerTimeResponse)]
public class SyncServerTimeResponse : RogueResponse
{
    /// <summary>客户端发送时的本地时间（原样回传）</summary>
    public long ClientSendTime;
    /// <summary>服务端当前 UTC Unix 毫秒</summary>
    public long ServerTime;
}
