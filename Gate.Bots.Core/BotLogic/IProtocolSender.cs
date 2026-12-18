using DeepCore.IO;
using DeepCore.Protocol;
using System.Threading.Tasks;

namespace Common.Bots.BotLogic
{
    public interface IProtocolSender
    {
        Task<RSP> Send<RSP>(ISerializable req) where RSP : ISerializable;
        bool IsReady { get; }
        string Account { get; }
    }
}
