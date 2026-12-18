using System.Threading.Tasks;

namespace Common.Bots.BotLogic
{
    public interface IPlayerDataProvider
    {
        /// <summary>Tab 标签名，如"背包"</summary>
        string Name { get; }

        /// <summary>列头定义，顺序与 GetDataAsync 返回的每行对应</summary>
        string[] Columns { get; }

        /// <summary>异步获取数据行，每行是字符串数组</summary>
        Task<string[][]> GetDataAsync(Bot bot);
    }
}
