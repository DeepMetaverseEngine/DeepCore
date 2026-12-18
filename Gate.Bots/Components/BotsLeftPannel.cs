using Common.Bots.BotLogic;
using System.ComponentModel;

namespace Common.Bots
{
    public partial class BotsLeftPannel : UserControl, IDisposable
    {
        // BotsLeftPannel.cs
        public event EventHandler<string>? GroupItemNameChanged;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public GroupBotsManager BotsManager { get; set; } = new GroupBotsManager();
        public BotsLeftPannel(string title)
        {
            InitializeComponent();

            this.botsLoginPannel.BtnLogin.Click += BtnLogin_Click;
        }
        private void OnGroupItemNameChanged(string newName)
        {
            GroupItemNameChanged?.Invoke(this, newName);
        }

        public void BtnLogin_Click(object? sender, EventArgs e)
        {
            // 登录逻辑校验
            var accountPrefix = this.botsLoginPannel.TbAccount.Text.Trim();
            var botCount = (int)this.botsLoginPannel.TbNum.Value;
            if (string.IsNullOrEmpty(accountPrefix) || botCount < 0)
            {
                MessageBox.Show("用户名前缀不能为空");
                return;
            }
            this.Invoke(() => BotsManager.StartLogin(accountPrefix, botCount, TinyBotsMain.Server));

            // if (登录成功)
            panelContainer.Controls.Clear();

            // 创建新的信息展示控件
            var infoPanel = new BotsInfoShowPannel();
            infoPanel.Dock = DockStyle.Fill;
            if (BotsManager.LeftShowInfo != null)
            {
                infoPanel.SetBotsLeftShowInfo(BotsManager.LeftShowInfo);
            }

            panelContainer.Controls.Add(infoPanel);
            infoPanel.OnExecClicked += InfoPanel_OnExecClicked;
            infoPanel.OnStopClicked += InfoPanel_OnStopClicked;

            //触发事件
            OnGroupItemNameChanged( $"{accountPrefix}-{botCount}");
        }

        private void InfoPanel_OnStopClicked(object? sender, EventArgs e)
        {
            BotsManager.StopAllBotUpdates();
        }
        private void InfoPanel_OnExecClicked(object? sender, TestScenario setting)
        {
            BotsManager.StartAllBotUpdates(setting);
        }

    }
}
