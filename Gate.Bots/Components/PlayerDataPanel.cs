using Common.Bots.BotLogic;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Common.Bots.Components
{
    public partial class PlayerDataPanel : UserControl
    {
        private GroupBotsManager? _manager;
        private readonly Dictionary<string, DataGridView> _grids = new();
        private readonly Dictionary<string, string[][]> _cache = new();

        public PlayerDataPanel()
        {
            InitializeComponent();
            cboBotSelect.DisplayMember = "Account";  // Bot.Account 属性作为显示文本
            VisibleChanged += (_, _) => { if (Visible) RefreshBotList(); };  // Tab 首次显示时刷新
            tabControl.SelectedIndexChanged += (_, _) => { /* 切换 Tab 不自动加载，点刷新按钮触发 */ };  // 切换子 Tab 自动加载
        }

        public void SetBotsManager(GroupBotsManager manager)
        {
            if (_manager != null)
                _manager.BotPropertyChanged -= OnBotPropertyChanged;

            _manager = manager;
            _manager.BotPropertyChanged += OnBotPropertyChanged;
            BuildTabs();
            RefreshBotList();
        }

        private void OnBotPropertyChanged(object? sender, string e)
        {
            // 只有在线状态变化时才需要重建下拉列表，Ping/CaseCount 等高频属性无需刷新
            if (e != nameof(Bot.ShowStatus)) return;
            if (IsHandleCreated)
                this.BeginInvoke(RefreshBotList);
        }

        private void BuildTabs()
        {
            tabControl.TabPages.Clear();
            _grids.Clear();
            _cache.Clear();

            foreach (var provider in PlayerDataProviderRegistry.GetAll())
            {
                var grid = new DataGridView
                {
                    Dock = DockStyle.Fill,
                    ReadOnly = true,
                    AllowUserToAddRows = false,
                    RowHeadersVisible = false,
                    AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells,
                    SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                    BackgroundColor = System.Drawing.Color.WhiteSmoke
                };
                foreach (var col in provider.Columns)
                    grid.Columns.Add(col, col);

                var tab = new TabPage(provider.Name);
                tab.Controls.Add(grid);
                tabControl.TabPages.Add(tab);
                _grids[provider.Name] = grid;
            }
        }

        private void RefreshBotList()
        {
            var selected = cboBotSelect.SelectedItem as Bot;
            cboBotSelect.Items.Clear();

            var onlineBots = _manager?.bots.AllItems
                .Where(b => b.Status == Bot.BotStatus.InGame)
                .ToList() ?? new();

            foreach (var bot in onlineBots)
                cboBotSelect.Items.Add(bot);

            if (selected != null && onlineBots.Contains(selected))
                cboBotSelect.SelectedItem = selected;
            else if (onlineBots.Count > 0)
                cboBotSelect.SelectedIndex = 0;
        }

        private async void BtnRefresh_Click(object sender, EventArgs e)
        {
            await LoadCurrentTabAsync();
        }

        private void CboBotSelect_SelectedIndexChanged(object sender, EventArgs e)
        {
            // 切换 Bot 不自动加载数据，点刷新按钮触发
        }

        private async Task LoadCurrentTabAsync()
        {
            var bot = cboBotSelect.SelectedItem as Bot;
            if (bot == null) { lblStatus.Text = "[诊断] 未选择 Bot"; return; }

            int tabIndex = tabControl.SelectedIndex;
            var providers = PlayerDataProviderRegistry.GetAll();
            if (tabIndex < 0 || tabIndex >= providers.Count)
            {
                lblStatus.Text = $"[诊断] tabIndex={tabIndex} providers={providers.Count}";
                return;
            }

            var provider = providers[tabIndex];
            btnRefresh.Enabled = false;
            lblStatus.Text = $"加载 {bot.Account} / {provider.Name} (Client={bot.Client?.GetType().Name ?? "null"})...";

            try
            {
                var rows = await provider.GetDataAsync(bot);
                _cache[provider.Name] = rows;
                ApplyFilter(provider.Name, rows);
                lblStatus.Text = $"共 {rows.Length} 条 | 最后刷新：{DateTime.Now:HH:mm:ss}";
            }
            catch (Exception ex)
            {
                lblStatus.Text = $"加载失败：{ex.Message}";
            }
            finally
            {
                btnRefresh.Enabled = true;
            }
        }

        private void TxtSearch_TextChanged(object sender, EventArgs e)
        {
            int tabIndex = tabControl.SelectedIndex;
            var providers = PlayerDataProviderRegistry.GetAll();
            if (tabIndex < 0 || tabIndex >= providers.Count) return;

            var provider = providers[tabIndex];
            if (_cache.TryGetValue(provider.Name, out var cachedRows))
                ApplyFilter(provider.Name, cachedRows);
        }

        private void ApplyFilter(string providerName, string[][] rows)
        {
            if (!_grids.TryGetValue(providerName, out var grid)) return;
            string keyword = txtSearch.Text.Trim().ToLower();

            grid.SuspendLayout();
            grid.Rows.Clear();
            try
            {
                foreach (var row in rows)
                {
                    if (string.IsNullOrEmpty(keyword) ||
                        row.Any(cell => cell?.ToLower().Contains(keyword) == true))
                        grid.Rows.Add(row);
                }
            }
            finally
            {
                grid.ResumeLayout();
            }
        }
    }
}
