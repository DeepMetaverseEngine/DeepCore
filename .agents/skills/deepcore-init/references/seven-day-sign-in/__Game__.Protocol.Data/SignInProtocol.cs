using DeepCore.IO;
using DeepCore.Protocol;

namespace __Game__.Protocol;

[MessageType(0x410001)]
public class QuerySignIn : Request { }

[MessageType(0x410002)]
public class ClaimSignIn : Request { }

[MessageType(0x410003)]
public class SignInSnapshot : Response
{
    public int UnlockedDays;
    public int ClaimedDays;
    public int Coins;
    public int AvailableDays => UnlockedDays - ClaimedDays;
}
