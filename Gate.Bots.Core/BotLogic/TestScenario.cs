using System.Text.Json;

namespace Common.Bots.BotLogic
{
    public class TestScenario
    {
        public string Name { get; set; } = "";
        public string ActionName { get; set; } = "";
        public string GroupName { get; set; } = "";
        public int IntervalMs { get; set; } = 1000;
        public int LoopCount { get; set; } = 1;    // -1 = 无限循环
        public int BotCount { get; set; } = 1;
        public string AccountPrefix { get; set; } = "";
        public string GmCmd { get; set; } = "";

        public bool Validate() =>
            !string.IsNullOrEmpty(ActionName) && IntervalMs > 0;

        public static TestScenario Infinite(string actionName, int intervalMs = 1000) =>
            new() { ActionName = actionName, IntervalMs = intervalMs, LoopCount = -1 };

        public static TestScenario Once(string actionName) =>
            new() { ActionName = actionName, LoopCount = 1 };

        public string ToJson() => JsonSerializer.Serialize(this,
            new JsonSerializerOptions { WriteIndented = true });

        public static TestScenario? FromJson(string json) =>
            JsonSerializer.Deserialize<TestScenario>(json);
    }
}
