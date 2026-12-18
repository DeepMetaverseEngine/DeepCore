using System.Threading.Tasks;

namespace Common.Bots.BotLogic
{
    /// <summary>
    /// 登录流程抽象。Provider 只负责业务逻辑（发协议、等响应），
    /// 不操作 Bot.Status——状态由 Bot.LoginAsync() 包装层统一管理。
    /// </summary>
    public interface IBotLoginProvider
    {
        Task<bool> LoginAsync(Bot bot);
        Task<bool> LogoutAsync(Bot bot);
    }
}
