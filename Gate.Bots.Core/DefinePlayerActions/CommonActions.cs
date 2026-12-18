using System;
using System.Threading.Tasks;
using Common.Bots.ActionModule;
using Common.Bots.BotLogic;

namespace Common.Bots.DefinePlayerActions
{
    public class CommonActions : IActionModule
    {

        [ActionName("登录"), ActionGroup("登录")]
        public async Task<bool> Login(BotLogic.Bot bot)
        {

            var result = await bot.LoginAsync();
            return result;
        }
        [ActionName("登出"), ActionGroup("登录")]
        public async Task<bool> Logout(BotLogic.Bot bot)
        {
            // 登出逻辑
            var result = await bot.LogOutAsync();
            return result;
        }
        [ActionName("等待1秒"), ActionGroup("通用")]
        public async Task<bool> Wait1s(BotLogic.Bot bot)
        {
            await Task.Delay(1000);
            return true;
        }
        [ActionName("等待1分钟"), ActionGroup("通用")]
        public async Task<bool> Wait1m(BotLogic.Bot bot)
        {
            await Task.Delay(60000);
            return true;
        }
        [ActionName("等待30秒"), ActionGroup("通用")]
        public async Task<bool> Wait30s(BotLogic.Bot bot)
        {
            await Task.Delay(30000);
            return true;
        }
        [ActionName("等待随机时间(1s-60s)"), ActionGroup("通用")]
        public async Task<bool> WaitRandoms(BotLogic.Bot bot)
        {

            Random random = new Random();
            int delay = random.Next(1000, 60000); // 随机延迟1秒到1分钟
            await Task.Delay(delay);
            return true;
        }

    }
}
