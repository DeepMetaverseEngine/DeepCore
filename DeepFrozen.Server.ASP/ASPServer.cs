using DeepCore.IO;
using DeepCrystal.NetServer;

namespace DeepFrozen.Server.ASP
{
    public class ASPServer : DeepCrystal.NetServer.IServer
    {
        public int SessionCount => throw new NotImplementedException();

        public int ListenPort => throw new NotImplementedException();

        public event SessionHandler OnCreateSession;
        //public event SessionMessageFilter MessageFilter;
        public event ServerErrorHandler OnServerError;
        public event SessionConnectedHandler OnSessionConnected;
        public event SessionDisconnectedHandler OnSessionDisconnected;
        public event SessionValidateAsyncHandler OnSessionValidateAsync;
        public event SessionReceivedMessageHandler OnSessionReceivedMessage;
        public event SessionReceivedBinaryHandler OnSessionReceivedBinary;
        public event SessionReceivedRequestMessageHandler OnSessionRequestMessageAsync;
        public event SessionReceivedRequestBinaryHandler OnSessionRequestBinaryAsync;

        public void Broadcast(ISerializable message)
        {
            throw new NotImplementedException();
        }

        public void Dispose()
        {
            throw new NotImplementedException();
        }

        public DeepCrystal.NetServer.ISession GetSessionByID(string sessionID)
        {
            throw new NotImplementedException();
        }

        public int GetSessions(IList<DeepCrystal.NetServer.ISession> ret)
        {
            throw new NotImplementedException();
        }

        public bool HasSession(DeepCrystal.NetServer.ISession session)
        {
            throw new NotImplementedException();
        }

        public Task<bool> StartAsync()
        {
            throw new NotImplementedException();
        }

        public Task<bool> StopAsync(string reason)
        {
            throw new NotImplementedException();
        }
    }
}
