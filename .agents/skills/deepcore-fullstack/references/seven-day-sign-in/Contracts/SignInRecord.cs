using DeepCore.ORM;

namespace SevenDays.Contracts;

[PersistType]
public class SignInRecord : IObjectMapping
{
    [PersistField] public int LastLoginDay;
    [PersistField] public int UnlockedDays;
    [PersistField] public int ClaimedDays;
    [PersistField] public int ActivityCoins;
    [PersistField] public int Revision;
}
