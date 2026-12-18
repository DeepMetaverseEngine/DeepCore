namespace Common.Bots.BotLogic
{
    /// <summary>
    /// Bot 统计数据的只读快照。不持有任何状态，通过 Bot.GetMetricsSnapshot() 获取。
    /// </summary>
    public record BotMetrics(
        int MsgSendCount,
        int SuccessCount,
        int MsgFailureCount,
        int CaseCount,
        int Ping,
        int LoginDurationMs)
    {
        public int CaseFailCount => CaseCount - SuccessCount;
    }
}
