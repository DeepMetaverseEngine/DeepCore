using DeepCore.IO;
using DeepCore.Protocol;

namespace SevenDays.Contracts;

// IDs belong to this standalone sample. Allocate IDs from your project's own range.
[MessageType(0x701001)]
public class QueryProgress : Request { }

[MessageType(0x701002)]
public class QueryResult : Response
{
    public Progress State;
}

[MessageType(0x701003)]
public class ClaimRewards : Request { }

[MessageType(0x701004)]
public class ClaimResult : Response
{
    public bool Granted;
    public Progress State;
}

[MessageType(0x701005)]
public class ProgressChanged : Notify
{
    public Progress State;
}

[MessageType(0x701006)]
public class Progress : ISerializable
{
    public int UnlockedDays;
    public int ClaimedDays;
    public int ActivityCoins;
    public int Revision;
}
