using DeepCore.IO;
using DeepCore.Net;
using DeepCore.Reflection;
using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;

namespace DeepCrystal.NetServer
{
    /// <summary>
    /// 描述一个链接
    /// 消息对象及验证数据的类型由具体传输实现和编码器决定。
    /// </summary>

    [Reflectible]
    public interface ISession : INetSession
    {
        string ID { get; }
        EndPoint RemoteAddress { get; }

        DateTime LastReceivedTimeUTC { get; }
        object UserTag { get; set; }

        void Disconnect(string reason);
        void Send(object message);
        void Send(BinaryMessage message);
        void SendResponse(object response, uint sendID);
        void SendResponse(BinaryMessage response, uint sendID);

        Task<bool> DisconnectAsync(string reason);
        Task<bool> SendAsync(object message);
        Task<bool> SendAsync(BinaryMessage message);
        Task<bool> SendResponseAsync(object response, uint sendID);
        Task<bool> SendResponseAsync(BinaryMessage response, uint sendID);

        Task<T> SendRequestAsync<T>(object request);
        Task<BinaryMessage> SendRequestAsync(BinaryMessage request);

        IMessageHandler HandleMessage<T>(int route, Action<T, uint> action);
        IMessageHandler HandleBinary(int route, Action<BinaryMessage, uint> action);

        void AppendDataFilter(ISessionDataFilter filter);

        event SessionValidateAsyncHandler OnValidateAsync;
        event SessionClosedHandler OnClosed;
        event SessionErrorHandler OnError;
        event SessionReceivedMessageHandler OnReceivedMessage;
        event SessionReceivedBinaryHandler OnReceivedBinary;
        event SessionReceivedRequestMessageHandler OnRequestMessageAsync;
        event SessionReceivedRequestBinaryHandler OnRequestBinaryAsync;
        event SessionSentHandler OnSent;

    }

    public interface IMessageHandler
    {
        void Cancel();
    }
    public interface ISessionDataFilter
    {
        ArraySegment<byte> Receiving(ISession session, ref EndPoint endpoint, in ArraySegment<byte> data);
    }
    //----------------------------------------------------------------------------------------------------------------------
    public class ValidateResult
    {
        public bool IsValidate;
        public object Token;
        public ValidateResult(bool isValidate, object token)
        {
            IsValidate = isValidate;
            Token = token;
        }
        public ValidateResult() { }
    }
    /// <summary>
    /// 验证Session合法性
    /// </summary>
    public delegate Task<ValidateResult> SessionValidateAsyncHandler(ISession session, object user);
    public delegate Task<object> SessionReceivedRequestMessageHandler(ISession session, object message);
    public delegate Task<BinaryMessage> SessionReceivedRequestBinaryHandler(ISession session, BinaryMessage message);

    public delegate void SessionClosedHandler(ISession session, string reason);
    public delegate void SessionErrorHandler(ISession session, Exception err);
    public delegate void SessionReceivedMessageHandler(ISession session, object message, uint sendID);
    public delegate void SessionReceivedBinaryHandler(ISession session, BinaryMessage message, uint sendID);
    public delegate void SessionSentHandler(ISession session, object msg);


    //----------------------------------------------------------------------------------------------------------------------
}
