using DeepCore.NetClient;
using System;
using System.Collections.Generic;
using System.Text;

namespace DeepCore.Net.Http
{
    public class HttpClientFactory : NetClientFactory
    {
        static public HttpClientFactory HttpInstance { get; private set; } = new HttpClientFactory();
        public HttpClientFactory()
        {
            HttpInstance = this;
        }
        public override IClientAdapter CreateAdapter(INetClient client)
        {
            return new HttpClientAdapter(client);
        }
    }
}
