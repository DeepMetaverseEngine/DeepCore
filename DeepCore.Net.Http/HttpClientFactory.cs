using DeepCore.NetClient;
using System;
using System.Collections.Generic;
using System.Text;

namespace DeepCore.Net.Http
{
    public class HttpClientFactory : NetClientFactory
    {
        public override IClientAdapter CreateAdapter(INetClient client)
        {
            return new HttpClientAdapter(client);
        }
    }
}
