using DeepCore;
using DeepCore.Log;
using Gate.Client;
using Gate.Data;
using Gate.Data.Protocol;
using System.Threading.Tasks;

namespace Common.Bots.BotLogic
{
    /// <summary>
    /// 默认登录实现，保留原有四步逻辑（AccountAuth→GetRoleList→CreateRole→EnterGame）。
    /// Provider 不操作 Bot.Status，状态由 Bot.LoginAsync() 包装层统一管理。
    /// </summary>
    public class DefaultBotLoginProvider : IBotLoginProvider
    {
        private static readonly Logger log = new LazyLogger(nameof(DefaultBotLoginProvider));

        public async Task<bool> LoginAsync(Bot bot)
        {
            if (!await AccountAuthAsync(bot)) return false;
            var (roleOk, needCreate) = await GetRoleListAsync(bot);
            if (!roleOk) return false;
            if (needCreate && !await CreateRoleAsync(bot)) return false;
            if (!await EnterGameAsync(bot)) return false;
            return true;
        }

        public async Task<bool> LogoutAsync(Bot bot)
        {
            var resp = await bot.Send<ClientExitGameResponse>(new ClientExitGameRequest
            {
                c2s_roleUUID = bot.roleSnap.uuid
            });
            return resp?.IsSuccess ?? false;
        }

        private async Task<bool> AccountAuthAsync(Bot bot)
        {
            log.Info($"[{bot.Account}] Connecting to gate and server...");
            var resp = await bot.Client.ConnectGateAndServerAsync(bot.ServerAddress, bot.Account, "123456");
            if (resp == null)
            {
                log.Error($"[{bot.Account}] AccountAuth failed: response is null");
                return false;
            }
            if (!resp.IsSuccess)
            {
                log.Error($"[{bot.Account}] AccountAuth failed: Code={resp.s2c_code}, Msg={resp.s2c_msg}");
                return false;
            }
            log.Info($"[{bot.Account}] Gate and server connection successful");
            return true;
        }

        private async Task<(bool success, bool needCreate)> GetRoleListAsync(Bot bot)
        {
            log.Info($"[{bot.Account}] Requesting role list...");
            var resp = await bot.Send<ClientGetRolesResponse>(new ClientGetRolesRequest());
            if (resp == null)
            {
                log.Error($"[{bot.Account}] GetRoleList failed: response is null");
                return (false, false);
            }
            if (!resp.IsSuccess)
            {
                log.Error($"[{bot.Account}] GetRoleList failed: Code={resp.s2c_code}, Msg={resp.s2c_msg}");
                return (false, false);
            }
            if (resp.s2c_snaps.IsNotEmpty() && resp.s2c_snaps[0] is RoleSnap snap)
            {
                bot.roleSnap = snap;
                log.Info($"[{bot.Account}] Found existing role: {snap.uuid}");
                return (true, false);
            }
            log.Info($"[{bot.Account}] No existing roles, will create new role");
            return (true, true);
        }

        private async Task<bool> CreateRoleAsync(Bot bot)
        {
            log.Info($"[{bot.Account}] Creating new role...");
            var r = await bot.Send<ClientCreateRoleResponse>(new ClientCreateRoleRequest
            {
                c2s_name = $"DreamSpirit_{bot.Client.AccountName}"
            });
            if (r == null || !r.IsSuccess)
            {
                log.Error($"[{bot.Account}] CreateRole failed: {r?.s2c_code} {r?.s2c_msg}");
                return false;
            }
            if (r.s2c_role is RoleSnap snap)
            {
                bot.roleSnap = snap;
                log.Info($"[{bot.Account}] Role created: {snap.uuid}");
                return true;
            }
            log.Error($"[{bot.Account}] CreateRole: s2c_role is not RoleSnap type");
            return false;
        }

        private async Task<bool> EnterGameAsync(Bot bot)
        {
            var resp = await bot.Send<ClientEnterGameResponse>(new ClientEnterGameRequest
            {
                c2s_roleUUID = bot.roleSnap.uuid
            });
            if (resp == null || !resp.IsSuccess)
            {
                log.Error($"[{bot.Account}] EnterGame failed: {resp?.s2c_code} {resp?.s2c_msg}");
                return false;
            }
            return true;
        }
    }
}
