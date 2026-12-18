using Common.Bots.BotLogic;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Bots.Core
{
    public class BotFactory
    {
        public static BotFactory Instance { get; private set; } = new BotFactory();
        public BotFactory()
        {
            Instance = this;
        }

        public virtual Bot CreateBot(string account, Gate.Data.ServerInfo? serverAddress, IBotLoginProvider loginProvider)
        {
            return new Bot(account, serverAddress, loginProvider);
        }

    }
}
