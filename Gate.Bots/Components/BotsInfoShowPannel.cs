using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Common.Bots.ActionModule;
using Common.Bots.BotLogic;

namespace Common.Bots
{

    public partial class BotsInfoShowPannel : UserControl
    {
        public event EventHandler<TestScenario>? OnExecClicked;
        public event EventHandler? OnStopClicked;
        private BotsLeftShowInfo? botsLeftShowInfo;
        public BotsInfoShowPannel()
        {
            InitializeComponent();
            initComboBox();
            this.uitimer.Start();
        }
        public void SetBotsLeftShowInfo(BotsLeftShowInfo info)
        {
            botsLeftShowInfo = info;
        }
        private void BindShowLabelInfo(BotsLeftShowInfo info)
        {
            if (info == null)
            {
                valUsername.Text = string.Empty;
                valUserCount.Text = "0";
                valOnline.Text = "0";
                valOffline.Text = "0";
                valQps.Text = "0";
                valSuccess.Text = "0";
                valFail.Text = "0";
                btnExec.Text = "执行";
                return;
            }

            valUsername.Text = info.AccountPrefix;
            valUserCount.Text = info.BotCount.ToString();
            valOnline.Text = info.OnlineCount.ToString();
            valOffline.Text = info.OfflineCount.ToString();
            if (info.LastSecOnlineCount < info.BotCount && info.OnlineCount >= info.LastSecOnlineCount)
            {
                valQps.Text = (info.OnlineCount- info.LastSecOnlineCount).ToString();
            }

            valSuccess.Text = info.SuccessCount.ToString();
            valFail.Text = info.FailtCount.ToString();
            btnExec.Text = info.ExecButtonText ?? "执行";
            info.LastSecOnlineCount = info.OnlineCount;
        }
        private void initComboBox()
        {
            // 初始化下拉框
            cbGroup.DataSource = BotActionManager.Instance.BindingList.AllGroupList;

            cbGroup.SelectedIndexChanged += OnSelectedIndexChanged;

            if (cbGroup.Items.Count > 0)
            {
                cbGroup.SelectedIndex = 0;
                OnSelectedIndexChanged(cbGroup, EventArgs.Empty);
            }
        }

        private void OnSelectedIndexChanged(object? sender, EventArgs e)
        {
            var group = cbGroup.SelectedItem as string;
            if (group != null)
            {
                if (group == "GM指令")
                {
                    cbAction.DropDownStyle = ComboBoxStyle.Simple;
                    cbAction.DataSource = null;
                }
                else
                {
                    cbAction.DropDownStyle = ComboBoxStyle.DropDownList;
                    cbAction.DataSource = BotActionManager.Instance.BindingList.GetAllActions(group);
                    cbAction.SelectedIndex = 0;
                }
            }
        }

        private void btnExec_MouseClick(object sender, MouseEventArgs e)
        {
            if (btnExec.Text == "执行")
            {
                // GM指令组特殊处理：用户输入的是具体指令（如 maxresource），
                // 需要转化为 ActionName=“GM指令” + GmCmd=具体指令
                string actionName = cbAction.Text;
                string gmCmd = string.Empty;
                if (cbGroup.Text == Common.Bots.DefinePlayerActions.ActionConstants.GMCmd)
                {
                    gmCmd = cbAction.Text;
                    actionName = Common.Bots.DefinePlayerActions.ActionConstants.GMCmd;
                }

                var setting = new TestScenario
                {
                    GroupName = cbGroup.Text,
                    ActionName = actionName,
                    GmCmd = gmCmd,
                    IntervalMs = (int)numInterval.Value,
                    LoopCount = (int)numLoop.Value
                };
                if (!setting.Validate())
                {
                    MessageBox.Show("参数不对");
                    return;
                }

                //修改按钮的文字  停止
                btnExec.Text = "停止";
                OnExecClicked?.Invoke(this, setting); // 触发事件并传递信息
            }
            else
            {
                btnExec.Text = "执行";
                OnStopClicked?.Invoke(this, e);
            }

        }

        private void uitimer_Tick(object sender, EventArgs e)
        {
            if (this.botsLeftShowInfo != null)
            {
                this.BindShowLabelInfo(this.botsLeftShowInfo);
            }
        }
    }
}
