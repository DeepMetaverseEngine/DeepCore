using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Common.Bots.BotLogic;
using DeepCore;
using DeepCore.IO;
using DeepCore.Log;
using DeepCore.Protocol;

namespace Common.Bots.Components
{
    public partial class ProtocolTestPanel : UserControl
    {
        private static readonly Logger log = new LazyLogger(nameof(ProtocolTestPanel));
        private GroupBotsManager? currentBotsManager;
        private int lastGeneratedProtocolId = 0; // 记录上次自动生成的协议号

        // 协议历史记录管理
        private readonly Dictionary<int, ProtocolHistory> protocolHistoryDict = new Dictionary<int, ProtocolHistory>();
        private const int MaxHistoryCount = 5; // 每个协议保留最近5条记录

        // 最近使用的协议ID列表（用于优先排序）
        private readonly List<int> recentlyUsedProtocols = new List<int>();
        private const int MaxRecentProtocols = 10; // 保留最近10个使用过的协议

        // 持久化文件路径
        private static readonly string DataFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "CommonBots",
            "ProtocolHistory.json"
        );

        // 可序列化的持久化数据类
        [Serializable]
        private class PersistentData
        {
            public List<int> RecentlyUsedProtocols { get; set; } = new List<int>();
            public Dictionary<int, ProtocolHistoryData> ProtocolHistories { get; set; } = new Dictionary<int, ProtocolHistoryData>();
        }

        [Serializable]
        private class ProtocolHistoryData
        {
            public int ProtocolId { get; set; }
            public string StructureHash { get; set; } = "";
            public List<HistoryRecordData> Records { get; set; } = new List<HistoryRecordData>();
        }

        [Serializable]
        private class HistoryRecordData
        {
            public string Json { get; set; } = "";
            public DateTime Timestamp { get; set; }
        }

        // 协议历史记录项
        private class ProtocolHistoryItem
        {
            public string Json { get; set; }
            public DateTime Timestamp { get; set; }
            public string DisplayText { get; set; }

            public ProtocolHistoryItem(string json, DateTime timestamp)
            {
                Json = json;
                Timestamp = timestamp;
                DisplayText = $"{timestamp:HH:mm:ss} - {GetJsonPreview(json)}";
            }

            private string GetJsonPreview(string json)
            {
                try
                {
                    // 移除空白字符，创建简短预览
                    var compact = System.Text.RegularExpressions.Regex.Replace(json, @"\s+", " ").Trim();
                    if (compact.Length > 50)
                    {
                        return compact.Substring(0, 47) + "...";
                    }
                    return compact;
                }
                catch
                {
                    return "记录";
                }
            }

            public override string ToString()
            {
                return DisplayText;
            }
        }

        // 协议历史记录类
        private class ProtocolHistory
        {
            public int ProtocolId { get; set; }
            public string StructureHash { get; set; } // 协议结构的哈希值，用于检测结构变化
            public Queue<ProtocolHistoryItem> JsonHistory { get; set; } // 最近的JSON记录，FIFO队列

            public ProtocolHistory(int protocolId, string structureHash)
            {
                ProtocolId = protocolId;
                StructureHash = structureHash;
                JsonHistory = new Queue<ProtocolHistoryItem>();
            }

            public void AddRecord(string json)
            {
                var item = new ProtocolHistoryItem(json, DateTime.Now);
                JsonHistory.Enqueue(item);
                while (JsonHistory.Count > MaxHistoryCount)
                {
                    JsonHistory.Dequeue(); // 保持最多5条记录
                }
            }

            public string? GetLatestRecord()
            {
                return JsonHistory.Count > 0 ? JsonHistory.Last().Json : null;
            }

            public List<ProtocolHistoryItem> GetAllRecords()
            {
                return JsonHistory.Reverse().ToList(); // 最新的在前面
            }
        }

        // 协议项类
        private class ProtocolItem
        {
            public int ProtocolId { get; set; }
            public string ProtocolName { get; set; }
            public Type ProtocolType { get; set; }

            public ProtocolItem(int id, string name, Type type)
            {
                ProtocolId = id;
                ProtocolName = name;
                ProtocolType = type;
            }

            public override string ToString()
            {
                return $"{ProtocolId} - {ProtocolName}";
            }
        }

        public ProtocolTestPanel()
        {
            InitializeComponent();
            InitializeControls();
            LoadPersistentData(); // 加载持久化数据
        }

        private void InitializeControls()
        {
            // 设置协议号组合框
            cbProtocolId.DropDownStyle = ComboBoxStyle.DropDown;
            cbProtocolId.SelectedIndexChanged += CbProtocolId_SelectedIndexChanged;
            cbProtocolId.TextChanged += CbProtocolId_TextChanged;

            // 设置历史记录组合框
            cbHistory.DropDownStyle = ComboBoxStyle.DropDownList;
            cbHistory.SelectedIndexChanged += CbHistory_SelectedIndexChanged;

            // 绑定发送按钮点击事件
            btnSend.Click += BtnSend_Click;

            // 绑定刷新按钮点击事件
            btnRefresh.Click += BtnRefresh_Click;

            // 绑定清空按钮点击事件
            btnClear.Click += (s, e) => tbResponse.Clear();
        }

        private void CbProtocolId_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (cbProtocolId.SelectedItem is ProtocolItem item)
            {
                // 从下拉框选择时，直接生成模板
                if (item.ProtocolId != lastGeneratedProtocolId && item.ProtocolId != 0) // 忽略分隔线
                {
                    // 更新最近使用列表
                    UpdateRecentlyUsedProtocol(item.ProtocolId);
                    GenerateJsonTemplate(item.ProtocolId);
                }
            }
        }

        private void CbProtocolId_TextChanged(object? sender, EventArgs e)
        {
            // 手动输入时，尝试解析协议号
            if (cbProtocolId.SelectedItem != null)
            {
                // 如果是选择项，不处理（由 SelectedIndexChanged 处理）
                return;
            }

            var text = cbProtocolId.Text.Trim();

            // 如果为空，清空协议内容
            if (string.IsNullOrWhiteSpace(text))
            {
                tbProtocolContent.Clear();
                lastGeneratedProtocolId = 0;
                return;
            }

            // 尝试解析协议号（支持 "552" 或 "552 - ClientXXXRequest" 格式）
            int protocolId = 0;
            var dashIndex = text.IndexOf(" - ");
            if (dashIndex > 0)
            {
                // 格式：552 - ClientXXXRequest
                if (int.TryParse(text.Substring(0, dashIndex).Trim(), out protocolId))
                {
                    if (protocolId != lastGeneratedProtocolId && protocolId != 0)
                    {
                        // 更新最近使用列表
                        UpdateRecentlyUsedProtocol(protocolId);
                        GenerateJsonTemplate(protocolId);
                    }
                }
            }
            else if (int.TryParse(text, out protocolId))
            {
                // 纯数字格式
                if (protocolId != lastGeneratedProtocolId && protocolId != 0)
                {
                    // 更新最近使用列表
                    UpdateRecentlyUsedProtocol(protocolId);
                    GenerateJsonTemplate(protocolId);
                }
            }
        }

        /// <summary>
        /// 加载指定协议的历史记录列表
        /// </summary>
        /// <param name="protocolId">协议ID</param>
        /// <param name="protocolType">协议类型</param>
        /// <param name="autoSelectFirst">是否自动选择第一条记录</param>
        private void LoadHistoryList(int protocolId, Type protocolType, bool autoSelectFirst = true)
        {
            cbHistory.Items.Clear();

            try
            {
                var history = GetOrCreateHistory(protocolId, protocolType);
                var records = history.GetAllRecords();

                if (records.Count > 0)
                {
                    foreach (var record in records)
                    {
                        cbHistory.Items.Add(record);
                    }

                    // 根据参数决定是否自动选择最新的记录（第一条）
                    if (autoSelectFirst)
                    {
                        cbHistory.SelectedIndex = 0;
                    }
                }
            }
            catch (Exception ex)
            {
                log.Warn($"加载历史记录列表失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 历史记录选择改变事件
        /// </summary>
        private void CbHistory_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (cbHistory.SelectedItem is ProtocolHistoryItem item)
            {
                tbProtocolContent.Text = item.Json;
                log.Info($"已加载历史记录: {item.Timestamp:yyyy-MM-dd HH:mm:ss}");
            }
        }

        /// <summary>
        /// 更新最近使用的协议列表
        /// </summary>
        private void UpdateRecentlyUsedProtocol(int protocolId)
        {
            // 如果已存在，先移除
            recentlyUsedProtocols.Remove(protocolId);

            // 添加到列表开头
            recentlyUsedProtocols.Insert(0, protocolId);

            // 保持最多10个
            while (recentlyUsedProtocols.Count > MaxRecentProtocols)
            {
                recentlyUsedProtocols.RemoveAt(recentlyUsedProtocols.Count - 1);
            }

            // 保存到本地
            SavePersistentData();
        }

        /// <summary>
        /// 保存持久化数据到本地文件
        /// </summary>
        private void SavePersistentData()
        {
            try
            {
                var data = new PersistentData
                {
                    RecentlyUsedProtocols = new List<int>(recentlyUsedProtocols)
                };

                // 转换历史记录
                foreach (var kvp in protocolHistoryDict)
                {
                    var historyData = new ProtocolHistoryData
                    {
                        ProtocolId = kvp.Value.ProtocolId,
                        StructureHash = kvp.Value.StructureHash,
                        Records = kvp.Value.JsonHistory
                            .Select(item => new HistoryRecordData
                            {
                                Json = item.Json,
                                Timestamp = item.Timestamp
                            })
                            .ToList()
                    };
                    data.ProtocolHistories[kvp.Key] = historyData;
                }

                // 确保目录存在
                var directory = Path.GetDirectoryName(DataFilePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // 序列化并保存
                var json = Newtonsoft.Json.JsonConvert.SerializeObject(data, Newtonsoft.Json.Formatting.Indented);
                File.WriteAllText(DataFilePath, json);
                log.Debug($"协议历史数据已保存到: {DataFilePath}");
            }
            catch (Exception ex)
            {
                log.Warn($"保存持久化数据失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 加载持久化数据到本地文件
        /// </summary>
        private void LoadPersistentData()
        {
            try
            {
                if (!File.Exists(DataFilePath))
                {
                    log.Debug("持久化数据文件不存在，跳过加载");
                    return;
                }

                var json = File.ReadAllText(DataFilePath);
                var data = Newtonsoft.Json.JsonConvert.DeserializeObject<PersistentData>(json);

                if (data == null)
                {
                    log.Warn("持久化数据反序列化失败");
                    return;
                }

                // 恢复最近使用的协议
                recentlyUsedProtocols.Clear();
                recentlyUsedProtocols.AddRange(data.RecentlyUsedProtocols);

                // 恢复历史记录
                protocolHistoryDict.Clear();
                foreach (var kvp in data.ProtocolHistories)
                {
                    var history = new ProtocolHistory(kvp.Value.ProtocolId, kvp.Value.StructureHash);

                    // 恢复历史记录项
                    foreach (var record in kvp.Value.Records)
                    {
                        var item = new ProtocolHistoryItem(record.Json, record.Timestamp);
                        history.JsonHistory.Enqueue(item);
                    }

                    protocolHistoryDict[kvp.Key] = history;
                }

                log.Info($"已加载 {recentlyUsedProtocols.Count} 个最近使用的协议，{protocolHistoryDict.Count} 个协议的历史记录");
            }
            catch (Exception ex)
            {
                log.Warn($"加载持久化数据失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 刷新协议列表的排序（不重新扫描协议，只重新排序）
        /// </summary>
        private void RefreshProtocolListOrder()
        {
            try
            {
                // 保存当前选中的协议
                var currentProtocolId = 0;
                if (cbProtocolId.SelectedItem is ProtocolItem currentItem)
                {
                    currentProtocolId = currentItem.ProtocolId;
                }

                // 获取所有协议项（排除分隔线）
                var allItems = cbProtocolId.Items.Cast<ProtocolItem>()
                    .Where(p => p.ProtocolId != 0)
                    .ToList();

                if (allItems.Count == 0)
                {
                    return;
                }

                // 清空并重新排序添加
                cbProtocolId.Items.Clear();

                // 分为两组：最近使用的协议和其他协议
                var recentItems = new List<ProtocolItem>();
                var otherItems = new List<ProtocolItem>();

                foreach (var item in allItems)
                {
                    if (recentlyUsedProtocols.Contains(item.ProtocolId))
                    {
                        recentItems.Add(item);
                    }
                    else
                    {
                        otherItems.Add(item);
                    }
                }

                // 最近使用的按使用顺序排序
                recentItems = recentItems
                    .OrderBy(p => recentlyUsedProtocols.IndexOf(p.ProtocolId))
                    .ToList();

                // 其他协议按协议号排序
                otherItems = otherItems.OrderBy(p => p.ProtocolId).ToList();

                // 先添加最近使用的协议
                foreach (var item in recentItems)
                {
                    cbProtocolId.Items.Add(item);
                }

                // 如果有最近使用的协议，添加分隔线
                if (recentItems.Count > 0 && otherItems.Count > 0)
                {
                    cbProtocolId.Items.Add(new ProtocolItem(0, "───────────────────", typeof(object)));
                }

                // 再添加其他协议
                foreach (var item in otherItems)
                {
                    cbProtocolId.Items.Add(item);
                }

                // 恢复之前选中的协议
                if (currentProtocolId != 0)
                {
                    var itemToSelect = cbProtocolId.Items.Cast<ProtocolItem>()
                        .FirstOrDefault(p => p.ProtocolId == currentProtocolId);
                    if (itemToSelect != null)
                    {
                        cbProtocolId.SelectedItem = itemToSelect;
                    }
                }

                log.Debug($"协议列表已刷新，最近使用: {recentItems.Count} 个");
            }
            catch (Exception ex)
            {
                log.Warn($"刷新协议列表排序失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 计算协议类型的结构哈希值（用于检测结构变化）
        /// </summary>
        private string CalculateStructureHash(Type protocolType)
        {
            try
            {
                // 获取所有公开字段和属性的名称和类型
                var fields = protocolType.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    .Select(f => $"{f.Name}:{f.FieldType.FullName}")
                    .OrderBy(s => s);

                var properties = protocolType.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    .Select(p => $"{p.Name}:{p.PropertyType.FullName}")
                    .OrderBy(s => s);

                var structure = string.Join("|", fields.Concat(properties));

                // 计算哈希值
                using (var sha256 = System.Security.Cryptography.SHA256.Create())
                {
                    var bytes = Encoding.UTF8.GetBytes(structure);
                    var hashBytes = sha256.ComputeHash(bytes);
                    return BitConverter.ToString(hashBytes).Replace("-", "");
                }
            }
            catch (Exception ex)
            {
                log.Warn($"计算结构哈希失败: {ex.Message}");
                return Guid.NewGuid().ToString(); // 失败时返回随机值，触发清除历史
            }
        }

        /// <summary>
        /// 获取或创建协议历史记录
        /// </summary>
        private ProtocolHistory GetOrCreateHistory(int protocolId, Type protocolType)
        {
            var structureHash = CalculateStructureHash(protocolType);

            if (protocolHistoryDict.TryGetValue(protocolId, out var history))
            {
                // 检查结构是否改变
                if (history.StructureHash != structureHash)
                {
                    log.Info($"协议 {protocolId} 结构已改变，清除历史记录");
                    history = new ProtocolHistory(protocolId, structureHash);
                    protocolHistoryDict[protocolId] = history;
                }
            }
            else
            {
                history = new ProtocolHistory(protocolId, structureHash);
                protocolHistoryDict[protocolId] = history;
            }

            return history;
        }

        /// <summary>
        /// 保存协议发送记录
        /// </summary>
        private void SaveProtocolHistory(int protocolId, Type protocolType, string json)
        {
            try
            {
                var history = GetOrCreateHistory(protocolId, protocolType);
                history.AddRecord(json);
                log.Info($"协议 {protocolId} 历史记录已保存，当前共 {history.JsonHistory.Count} 条");

                // 保存到本地文件
                SavePersistentData();
            }
            catch (Exception ex)
            {
                log.Warn($"保存历史记录失败: {ex.Message}");
            }
        }

        private void GenerateJsonTemplate(int protocolId)
        {
            try
            {
                var factory = currentBotsManager?.bots?.AllItems
                    .FirstOrDefault(b => b.Client != null)?
                    .Client?.NetCodec;

                if (factory == null)
                {
                    return;
                }

                var protocolType = factory.GetType(protocolId);
                if (protocolType == null)
                {
                    return;
                }

                // 加载历史记录列表
                LoadHistoryList(protocolId, protocolType);

                // 获取历史记录
                var history = GetOrCreateHistory(protocolId, protocolType);
                var latestJson = history.GetLatestRecord();

                string formattedJson;

                if (!string.IsNullOrEmpty(latestJson))
                {
                    // 优先使用最近的历史记录
                    formattedJson = latestJson;
                    log.Info($"使用协议 {protocolId} 的历史记录");
                }
                else
                {
                    // 没有历史记录，生成新的 JSON 模板
                    var instance = Activator.CreateInstance(protocolType);
                    if (instance == null)
                    {
                        return;
                    }

                    // 序列化为 JSON
                    var json = DeepCrystal.JSON.Serialize(instance);

                    // 格式化 JSON（添加换行和缩进）
                    formattedJson = Newtonsoft.Json.JsonConvert.SerializeObject(
                        Newtonsoft.Json.JsonConvert.DeserializeObject(json),
                        Newtonsoft.Json.Formatting.Indented
                    );

                    log.Info($"为协议 {protocolId} 生成新的 JSON 模板");
                }

                tbProtocolContent.Text = formattedJson;
                lastGeneratedProtocolId = protocolId; // 记录已生成的协议号
            }
            catch (Exception ex)
            {
                log.Warn($"生成 JSON 模板失败: {ex.Message}");
                lastGeneratedProtocolId = 0;
            }
        }

        public void SetBotsManager(GroupBotsManager? botsManager)
        {
            // 移除旧的事件监听
            if (currentBotsManager != null)
            {
                UnsubscribeBotsEvents();
            }

            currentBotsManager = botsManager;

            // 添加新的事件监听
            if (currentBotsManager != null)
            {
                SubscribeBotsEvents();
            }

            RefreshBotList();
            LoadProtocolList();  // 加载协议列表
        }

        private void LoadProtocolList()
        {
            cbProtocolId.Items.Clear();

            try
            {
                var factory = currentBotsManager?.bots?.AllItems
                    .FirstOrDefault(b => b.Client != null)?
                    .Client?.NetCodec;

                if (factory == null)
                {
                    log.Info("无法加载协议列表：没有可用的消息工厂");
                    return;
                }

                log.Info("开始加载协议列表...");

                // 获取所有已注册的协议类型
                var protocolItems = new List<ProtocolItem>();

                // 通过反射获取工厂中所有 Request 类型的协议
                var factoryType = factory.GetType();

                // 尝试使用 ListAll 方法获取所有协议
                var listAllMethod = factoryType.GetMethod("ListAll", new[] { typeof(string) });
                if (listAllMethod != null)
                {
                    try
                    {
                        var allProtocols = (string?)listAllMethod.Invoke(factory, new object[] { "" });
                        if (!string.IsNullOrEmpty(allProtocols))
                        {
                            // 解析 ListAll 的输出
                            var lines = allProtocols.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                            foreach (var line in lines)
                            {
                                // 格式: 0x00730001 - Gate.Data.Protocol.ClientEnterGateRequest
                                var match = System.Text.RegularExpressions.Regex.Match(line, @"0x([0-9A-Fa-f]+)\s+-\s+(.+)");
                                if (match.Success)
                                {
                                    var protocolIdHex = match.Groups[1].Value;
                                    var fullTypeName = match.Groups[2].Value;

                                    if (int.TryParse(protocolIdHex, System.Globalization.NumberStyles.HexNumber, null, out int protocolId))
                                    {
                                        var type = factory.GetType(protocolId);
                                        if (type != null && typeof(Request).IsAssignableFrom(type))
                                        {
                                            var typeName = type.Name;
                                            protocolItems.Add(new ProtocolItem(protocolId, typeName, type));
                                        }
                                    }
                                }
                            }

                            log.Info($"通过 ListAll 方法找到 {protocolItems.Count} 个 Request 协议");
                        }
                    }
                    catch (Exception ex)
                    {
                        log.Warn($"使用 ListAll 方法失败: {ex.Message}");
                    }
                }

                // 如果 ListAll 方法没有找到协议，使用遍历范围的方式
                if (protocolItems.Count == 0)
                {
                    log.Info("ListAll 方法未找到协议，尝试遍历协议号范围...");

                    var getTypeMethod = factoryType.GetMethod("GetType", new[] { typeof(int) });
                    if (getTypeMethod != null)
                    {
                        // 遍历可能的协议号范围（根据项目的协议号分配规则）
                        var protocolRanges = new[]
                        {
                            (0x730000, 0x731000), // Gate 协议 (扩大范围)
                            (0x610000, 0x611000), // World 协议
                            (0x320000, 0x321000), // Mail 协议
                            (0x720000, 0x721000), // Data 协议
                            (0x620000, 0x621000), // World Data 协议
                        };

                        int scannedCount = 0;
                        foreach (var (start, end) in protocolRanges)
                        {
                            for (int i = start; i < end; i++)
                            {
                                try
                                {
                                    var type = (Type?)getTypeMethod.Invoke(factory, new object[] { i });
                                    if (type != null && typeof(Request).IsAssignableFrom(type))
                                    {
                                        var typeName = type.Name;
                                        protocolItems.Add(new ProtocolItem(i, typeName, type));
                                    }
                                    scannedCount++;
                                }
                                catch
                                {
                                    // 忽略无效的协议号
                                }
                            }
                        }

                        log.Info($"扫描了 {scannedCount} 个协议号，找到 {protocolItems.Count} 个 Request 协议");
                    }
                }

                // 按最近使用和协议号排序并添加到下拉框
                // 分为两组：最近使用的协议和其他协议
                var recentItems = new List<ProtocolItem>();
                var otherItems = new List<ProtocolItem>();

                foreach (var item in protocolItems)
                {
                    if (recentlyUsedProtocols.Contains(item.ProtocolId))
                    {
                        recentItems.Add(item);
                    }
                    else
                    {
                        otherItems.Add(item);
                    }
                }

                // 最近使用的按使用顺序排序
                recentItems = recentItems
                    .OrderBy(p => recentlyUsedProtocols.IndexOf(p.ProtocolId))
                    .ToList();

                // 其他协议按协议号排序
                otherItems = otherItems.OrderBy(p => p.ProtocolId).ToList();

                // 先添加最近使用的协议
                foreach (var item in recentItems)
                {
                    cbProtocolId.Items.Add(item);
                }

                // 如果有最近使用的协议，添加分隔线（用特殊项表示）
                if (recentItems.Count > 0 && otherItems.Count > 0)
                {
                    cbProtocolId.Items.Add(new ProtocolItem(0, "───────────────────", typeof(object)));
                }

                // 再添加其他协议
                foreach (var item in otherItems)
                {
                    cbProtocolId.Items.Add(item);
                }

                if (cbProtocolId.Items.Count > 0)
                {
                    log.Info($"✓ 成功加载 {cbProtocolId.Items.Count} 个 Request 协议到下拉框");
                }
                else
                {
                    log.Warn("⚠ 未找到任何 Request 协议");
                }
            }
            catch (Exception ex)
            {
                log.Error($"加载协议列表失败: {ex.Message}\n{ex.StackTrace}");
            }
        }

        private void SubscribeBotsEvents()
        {
            if (currentBotsManager?.bots == null)
            {
                return;
            }

            // 订阅现有 bot 的事件
            foreach (var bot in currentBotsManager.bots.AllItems)
            {
                bot.EnterGameEvent += OnBotEnterGame;
                bot.LeaveGameEvent += OnBotLeaveGame;
            }

            // 监听 AllItems 列表变化事件，当新 bot 添加时自动订阅
            currentBotsManager.bots.AllItems.ListChanged += Bots_ListChanged;
        }

        private void UnsubscribeBotsEvents()
        {
            if (currentBotsManager?.bots == null)
            {
                return;
            }

            // 取消订阅所有 bot 的事件
            foreach (var bot in currentBotsManager.bots.AllItems)
            {
                bot.EnterGameEvent -= OnBotEnterGame;
                bot.LeaveGameEvent -= OnBotLeaveGame;
            }

            // 取消监听列表变化
            currentBotsManager.bots.AllItems.ListChanged -= Bots_ListChanged;
        }

        private void Bots_ListChanged(object? sender, System.ComponentModel.ListChangedEventArgs e)
        {
            // 当列表发生变化时（添加新 bot），订阅新 bot 的事件
            if (e.ListChangedType == System.ComponentModel.ListChangedType.ItemAdded)
            {
                if (currentBotsManager?.bots?.AllItems != null && e.NewIndex >= 0 && e.NewIndex < currentBotsManager.bots.AllItems.Count)
                {
                    var newBot = currentBotsManager.bots.AllItems[e.NewIndex];
                    newBot.EnterGameEvent += OnBotEnterGame;
                    newBot.LeaveGameEvent += OnBotLeaveGame;

                    // 如果新 bot 已经在游戏中，立即刷新列表
                    if (newBot.Status == Bot.BotStatus.InGame)
                    {
                        RefreshBotList();
                    }
                }
            }
        }

        private void OnBotEnterGame(object? sender, EventArgs e)
        {
            // 在 UI 线程中更新
            if (InvokeRequired)
            {
                Invoke(new Action(() => OnBotEnterGame(sender, e)));
                return;
            }

            RefreshBotList();

            // 如果协议列表为空，尝试加载
            if (cbProtocolId.Items.Count == 0)
            {
                LoadProtocolList();
            }
        }

        private void OnBotLeaveGame(object? sender, EventArgs e)
        {
            // 在 UI 线程中更新
            if (InvokeRequired)
            {
                Invoke(new Action(() => OnBotLeaveGame(sender, e)));
                return;
            }

            RefreshBotList();
        }

        private void BtnRefresh_Click(object? sender, EventArgs e)
        {
            RefreshBotList();
            LoadProtocolList();  // 同时刷新协议列表
        }

        private void RefreshBotList()
        {
            cbAccount.Items.Clear();

            if (currentBotsManager?.bots?.AllItems != null)
            {
                var onlineBots = currentBotsManager.bots.AllItems
                    .Where(b => b.Status == Bot.BotStatus.InGame)
                    .ToList();

                if (onlineBots.Count > 0)
                {
                    foreach (var bot in onlineBots)
                    {
                        cbAccount.Items.Add($"{bot.Account} ({bot.RoleID})");
                    }
                    cbAccount.SelectedIndex = 0;
                    lblStatus.Text = $"找到 {onlineBots.Count} 个在线机器人";
                    lblStatus.ForeColor = Color.Green;
                }
                else
                {
                    lblStatus.Text = "没有在线的机器人";
                    lblStatus.ForeColor = Color.Red;
                }
            }
            else
            {
                lblStatus.Text = "请先选择一个机器人组";
                lblStatus.ForeColor = Color.Orange;
            }
        }

        private async void BtnSend_Click(object? sender, EventArgs e)
        {
            if (currentBotsManager?.bots == null)
            {
                MessageBox.Show("请先选择一个机器人组", "错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (cbAccount.SelectedIndex < 0)
            {
                MessageBox.Show("请选择一个账号", "错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(cbProtocolId.Text))
            {
                MessageBox.Show("请输入协议号", "错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(tbProtocolContent.Text))
            {
                MessageBox.Show("请输入协议内容", "错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 解析协议号
            int protocolId = 0;
            var text = cbProtocolId.Text.Trim();
            var dashIndex = text.IndexOf(" - ");
            if (dashIndex > 0)
            {
                // 格式：552 - ClientXXXRequest
                if (!int.TryParse(text.Substring(0, dashIndex).Trim(), out protocolId))
                {
                    MessageBox.Show("协议号格式不正确", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }
            else if (!int.TryParse(text, out protocolId))
            {
                MessageBox.Show("协议号格式不正确", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // 获取选中的账号
            var accountText = cbAccount.SelectedItem?.ToString() ?? "";
            var accountName = accountText.Split('(')[0].Trim();

            // 查找对应的 Bot
            var bot = currentBotsManager.bots.AllItems.FirstOrDefault(b => b.Account == accountName);
            if (bot == null || bot.Status != Bot.BotStatus.InGame)
            {
                MessageBox.Show("选中的机器人不在线", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            // 禁用发送按钮
            btnSend.Enabled = false;
            lblStatus.Text = "正在发送协议...";
            lblStatus.ForeColor = Color.Blue;

            try
            {
                await SendProtocolAsync(bot, protocolId, tbProtocolContent.Text);
            }
            catch (Exception ex)
            {
                lblStatus.Text = $"发送失败: {ex.Message}";
                lblStatus.ForeColor = Color.Red;
                log.Error($"发送协议失败: {ex}");
            }
            finally
            {
                btnSend.Enabled = true;
            }
        }

        private async Task SendProtocolAsync(Bot bot, int protocolId, string jsonContent)
        {
            try
            {
                // 获取消息工厂
                var factory = bot.Client?.NetCodec;
                if (factory == null)
                {
                    lblStatus.Text = "Bot 未连接，无法获取消息工厂";
                    lblStatus.ForeColor = Color.Red;
                    return;
                }

                // 根据协议号获取协议类型
                var protocolType = factory.GetType(protocolId);
                if (protocolType == null)
                {
                    lblStatus.Text = $"未找到协议号: {protocolId} (0x{protocolId:X})";
                    lblStatus.ForeColor = Color.Red;
                    return;
                }

                // 检查是否是请求类型
                if (!typeof(Request).IsAssignableFrom(protocolType))
                {
                    lblStatus.Text = $"协议 {protocolType.Name} 不是 Request 类型";
                    lblStatus.ForeColor = Color.Red;
                    return;
                }

                // 反序列化 JSON 为协议对象
                object? protocolObj;
                try
                {
                    protocolObj = DeepCrystal.JSON.Deserialize(jsonContent, protocolType);
                }
                catch (Exception ex)
                {
                    lblStatus.Text = $"JSON 解析失败: {ex.Message}";
                    lblStatus.ForeColor = Color.Red;
                    tbResponse.Text = $"JSON 解析错误:\r\n{ex.Message}\r\n\r\n期望的协议类型: {protocolType.FullName}";
                    return;
                }

                if (protocolObj == null)
                {
                    lblStatus.Text = "协议对象反序列化失败";
                    lblStatus.ForeColor = Color.Red;
                    return;
                }

                // 收集 Notify 消息（存储为 JSON 字符串以避免对象池复用问题）
                var notifyMessages = new System.Collections.Concurrent.ConcurrentBag<(string TypeName, string JsonData)>();
                DeepCore.NetClient.HandleNoListeningPush? notifyHandler = null;

                try
                {
                    // 订阅未监听的推送消息（Notify）
                    notifyHandler = (msg) =>
                    {
                        try
                        {
                            var notifyObj = msg.ReadBody();
                            if (notifyObj != null)
                            {
                                // 立即序列化为 JSON，避免对象被池复用导致数据丢失
                                var typeName = notifyObj.GetType().Name;
                                var jsonData = DeepCrystal.JSON.Serialize(notifyObj);
                                if (jsonData != null)
                                {
                                    notifyMessages.Add((typeName, jsonData));
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            log.Warn($"读取 Notify 消息失败: {ex.Message}");
                        }
                    };

                    bot.Client.GameSession.NetHandleNoListeningPush += notifyHandler;

                    // 发送协议并等待响应
                    lblStatus.Text = "等待响应...";
                    lblStatus.ForeColor = Color.Blue;

                    var sendMethod = typeof(IProtocolSender).GetMethod(nameof(IProtocolSender.Send));
                    if (sendMethod == null)
                    {
                        throw new Exception("未找到 IProtocolSender.Send 方法");
                    }

                    // 获取响应类型（协议号 + 1 通常是响应类型）
                    var responseType = factory.GetType(protocolId + 1);
                    if (responseType == null || !typeof(Response).IsAssignableFrom(responseType))
                    {
                        // 尝试根据命名约定查找响应类型
                        var requestTypeName = protocolType.Name;
                        if (requestTypeName.EndsWith("Request"))
                        {
                            var responseTypeName = requestTypeName.Replace("Request", "Response");
                            responseType = protocolType.Assembly.GetType(protocolType.Namespace + "." + responseTypeName);
                        }
                    }

                    if (responseType == null)
                    {
                        lblStatus.Text = $"未找到响应类型 (协议号: {protocolId + 1})";
                        lblStatus.ForeColor = Color.Orange;
                        tbResponse.Text = $"警告: 未找到响应类型\r\n请求已发送，但无法接收响应";
                        return;
                    }

                    // 调用泛型方法 Send<TResponse>(request)
                    var genericMethod = sendMethod.MakeGenericMethod(responseType);
                    var task = (Task)genericMethod.Invoke(bot, new[] { protocolObj })!;

                    // 等待响应（同时收集 Notify）
                    await task;

                    // 额外等待一小段时间，确保收到所有 Notify
                    await Task.Delay(500);

                    // 获取响应结果
                    var responseProperty = task.GetType().GetProperty("Result");
                    var response = responseProperty?.GetValue(task);

                    // 构建显示内容
                    var displayText = new System.Text.StringBuilder();

                    // 显示请求
                    displayText.AppendLine("═══════════════════════════════════════════");
                    displayText.AppendLine("【请求】");
                    displayText.AppendLine("═══════════════════════════════════════════");
                    displayText.AppendLine(DeepCrystal.JSON.Serialize(protocolObj));
                    displayText.AppendLine();

                    // 显示响应
                    if (response != null)
                    {
                        displayText.AppendLine("═══════════════════════════════════════════");
                        displayText.AppendLine("【响应】");
                        displayText.AppendLine("═══════════════════════════════════════════");
                        var responseJson = DeepCrystal.JSON.Serialize(response);
                        var formattedResponseJson = Newtonsoft.Json.JsonConvert.SerializeObject(
                            Newtonsoft.Json.JsonConvert.DeserializeObject(responseJson),
                            Newtonsoft.Json.Formatting.Indented
                        );
                        displayText.AppendLine(formattedResponseJson);

                        bool isSuccess = false;
                        if (response is Response rsp)
                        {
                            if (rsp.IsSuccess)
                            {
                                lblStatus.Text = $"发送成功 (Code: {rsp.s2c_code})";
                                lblStatus.ForeColor = Color.Green;
                                isSuccess = true;
                            }
                            else
                            {
                                lblStatus.Text = $"服务器返回错误: {rsp.s2c_code} - {rsp.s2c_msg}";
                                lblStatus.ForeColor = Color.Orange;
                            }
                        }
                        else
                        {
                            lblStatus.Text = "发送成功";
                            lblStatus.ForeColor = Color.Green;
                            isSuccess = true;
                        }

                        // 如果发送成功，保存历史记录
                        if (isSuccess)
                        {
                            SaveProtocolHistory(protocolId, protocolType, jsonContent);
                            // 更新最近使用列表
                            UpdateRecentlyUsedProtocol(protocolId);
                            // 刷新协议列表以更新排序
                            RefreshProtocolListOrder();
                            // 刷新历史记录下拉框（不自动选择，避免改变用户当前内容）
                            LoadHistoryList(protocolId, protocolType, autoSelectFirst: false);
                        }
                    }
                    else
                    {
                        lblStatus.Text = "未收到响应";
                        lblStatus.ForeColor = Color.Orange;
                        displayText.AppendLine("═══════════════════════════════════════════");
                        displayText.AppendLine("【响应】");
                        displayText.AppendLine("═══════════════════════════════════════════");
                        displayText.AppendLine("未收到响应");
                    }

                    // 显示 Notify 消息
                    if (notifyMessages.Count > 0)
                    {
                        displayText.AppendLine();
                        displayText.AppendLine("═══════════════════════════════════════════");
                        displayText.AppendLine($"【服务器推送 Notify】共 {notifyMessages.Count} 条");
                        displayText.AppendLine("═══════════════════════════════════════════");

                        int notifyIndex = 1;
                        foreach (var (typeName, jsonData) in notifyMessages)
                        {
                            displayText.AppendLine();
                            displayText.AppendLine($"--- Notify #{notifyIndex} ({typeName}) ---");
                            try
                            {
                                // JSON 数据已经在网络线程中序列化，直接格式化显示
                                var formattedNotifyJson = Newtonsoft.Json.JsonConvert.SerializeObject(
                                    Newtonsoft.Json.JsonConvert.DeserializeObject(jsonData),
                                    Newtonsoft.Json.Formatting.Indented
                                );
                                displayText.AppendLine(formattedNotifyJson);
                            }
                            catch (Exception ex)
                            {
                                // 如果格式化失败，直接显示原始 JSON
                                displayText.AppendLine(jsonData);
                                log.Warn($"格式化 Notify JSON 失败: {ex.Message}");
                            }
                            notifyIndex++;
                        }

                        // 更新状态显示
                        lblStatus.Text += $" + {notifyMessages.Count} 条 Notify";
                    }

                    tbResponse.Text = displayText.ToString();
                }
                finally
                {
                    // 取消订阅
                    if (notifyHandler != null)
                    {
                        bot.Client.GameSession.NetHandleNoListeningPush -= notifyHandler;
                    }
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = $"发送失败: {ex.Message}";
                lblStatus.ForeColor = Color.Red;
                tbResponse.Text = $"错误:\r\n{ex}";
                log.Error($"发送协议异常: {ex}");
            }
        }
    }
}
