using DeepCore.IO;
using DeepMetaGame.Data.ZoneEditor;

namespace __Game__.Generated;

public sealed class GameCodec : MessageFactoryGenerator
{
    public GameCodec() : base(new Serializer())
    {
        RegistExternalizableAssembly(typeof(Serializer), typeof(EditorTemplates).Assembly);
    }
}

public sealed class PacketCodec
{
    private readonly GameCodec codec = new GameCodec();

    public byte[] Write(object message)
    {
        using var stream = IOStreamObjectPool.AllocAutoRelease(codec);
        stream.Output.PutObj(message);
        return stream.Buffer.ToArray();
    }

    public object Read(byte[] bytes)
    {
        using var stream = IOStreamObjectPool.AllocAutoRelease(codec, bytes);
        return stream.Input.GetObjAny();
    }
}
