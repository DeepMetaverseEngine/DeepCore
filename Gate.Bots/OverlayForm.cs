using Gate.Client;
using System.Data;

namespace Common.Bots
{
    public partial class OverlayForm : Form
    {

        public OverlayForm( TinyBotsMain mainForm)
        {
            InitializeComponent();
            this.Load += TinyBotsMain_Load;

            this.Owner = mainForm;
        }
        private void btnSelectServer_Click(object sender, EventArgs e)
        {
            if (comboBoxServer.SelectedItem != null)
            {

                //关闭这个界面并将值传递给TinyBotsMain的Title
                if ( Owner is TinyBotsMain main)
                {
                    var servers = GateClientManager.Instance.ServerList.GetAllServers();

                    var selectedIndex = comboBoxServer.SelectedIndex;
                    if (selectedIndex >= 0 && servers != null && selectedIndex < servers.Count)
                    {
                        var selectedServerInfo = servers[selectedIndex];
                        // 现在可以使用 selectedServerInfo 了
                        main.SetServer(selectedServerInfo);
                    }

                }
                this.Close();
            }
            else
            {
                MessageBox.Show("请选择服务器！");
            }
        }
        private async void TinyBotsMain_Load(object sender, EventArgs e)
        {

            await LoadServerListAsync();
        }
        private async Task LoadServerListAsync()
        {
            try
            {
                // 假设你的服务器列表接口返回JSON数组，如 ["服务器1", "服务器2", ...]

                var servers = GateClientManager.Instance.ServerList.GetAllServers();

                comboBoxServer.Items.Clear();
                if (servers != null)
                {
                    comboBoxServer.Items.AddRange(servers.Select(s=>s.name).ToArray());
                }
                comboBoxServer.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show("获取服务器列表失败: " + ex.Message);
            }
        }
    }
}
