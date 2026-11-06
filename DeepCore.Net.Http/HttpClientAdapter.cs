using DeepCore.IO;
using DeepCore.NetClient;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace DeepCore.Net.Http
{
    public class HttpClientAdapter : Disposable, IClientAdapter
    {
        public bool IsConnected => true;
        public bool IsHandshake => true;
        public long TotalRecvBytes => 0;
        public long TotalSentBytes => 0;
        public int Ping => 0;
        public DateTime ConnectTime => DateTime.Now;

        public event Action<IRecvMessage> OnReceivedMessage;
        public event Action<ISendMessage> OnSentMessage;
        public event Action<Exception> OnError;
        public event Action<CloseReason, string> OnDisconnected;
        public event Action<SystemHandshakeAck, object> OnConnected;

        public HttpClientAdapter(INetClient client)
        {

        }
        public bool Connect(string address, int timeout, object user, Action<Exception, object> callback)
        {
            return false;
        }

        public Task<object> ConnectAsync(string address, int timeout, object user)
        {
            return Task.FromResult((object)null);
        }

        public bool Disconnect(Action callback)
        {
            return false;
        }

        public bool Send(object msg, MessageType msgType, uint send_id)
        {
            return false;
        }

        public bool Send(BinaryMessage msg, MessageType msgType, uint send_id)
        {
            return false;
        }

        public void Update()
        {
        }

        protected override void Disposing()
        {
        }
    }
}
