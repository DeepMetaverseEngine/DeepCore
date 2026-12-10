using DeepCore.Game3D.Host.Simple;
using DeepCore.Game3D.Slave.Simple;
using DeepCore.IO;
using DeepMetaGame.Data;

namespace __Game__.Battle;

public class GameDataFactory : SimpleDataFactory
{
    public GameDataFactory()
    {
        // The base constructor searches the concrete type; inherited nested classes are omitted.
        RegistPropertiesTypes(typeof(SimpleDataFactory).GetNestedTypes());
        RegistPropertiesType(typeof(GameGlobalConfig));
    }
}

public class GameHostFactory : SimpleZoneHostFactory { }
public class GameSlaveFactory : SimpleZoneSlaveFactory { }

[MessageType(0x410010)]
public class GameGlobalConfig : IGlobalConfig { }
