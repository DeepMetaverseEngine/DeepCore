using System;
using System.IO;

namespace Common.Bots.BotLogic
{
    public interface IMetricsExporter
    {
        void Export(StressTestStats stats);
    }

    public record StressTestStats(
        int OnlineCount,
        int TotalSent,
        int TotalSuccess,
        int TotalFailed);

    public class ConsoleMetricsExporter : IMetricsExporter
    {
        public void Export(StressTestStats s) =>
            Console.WriteLine(
                $"[{DateTime.Now:HH:mm:ss}] 在线:{s.OnlineCount} " +
                $"发送:{s.TotalSent} 成功:{s.TotalSuccess} 失败:{s.TotalFailed}");
    }

    public class CsvMetricsExporter : IMetricsExporter
    {
        private readonly string _filePath;
        public CsvMetricsExporter(string filePath) => _filePath = filePath;

        public void Export(StressTestStats s) =>
            File.AppendAllText(_filePath,
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}," +
                $"{s.OnlineCount},{s.TotalSent},{s.TotalSuccess},{s.TotalFailed}\n");
    }
}
