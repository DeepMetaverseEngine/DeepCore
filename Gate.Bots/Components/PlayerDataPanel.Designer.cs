using System.Drawing;
using System.Windows.Forms;

namespace Common.Bots.Components
{
    partial class PlayerDataPanel
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null)) components.Dispose();
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            toolStrip = new Panel();
            lblBot = new Label();
            cboBotSelect = new ComboBox();
            btnRefresh = new Button();
            txtSearch = new TextBox();
            tabControl = new TabControl();
            lblStatus = new Label();

            toolStrip.SuspendLayout();
            SuspendLayout();

            // toolStrip
            toolStrip.Controls.Add(lblBot);
            toolStrip.Controls.Add(cboBotSelect);
            toolStrip.Controls.Add(btnRefresh);
            toolStrip.Controls.Add(txtSearch);
            toolStrip.Dock = DockStyle.Top;
            toolStrip.Height = 36;

            // lblBot
            lblBot.AutoSize = true;
            lblBot.Location = new Point(6, 10);
            lblBot.Text = "Bot：";

            // cboBotSelect
            cboBotSelect.DropDownStyle = ComboBoxStyle.DropDownList;
            cboBotSelect.Location = new Point(46, 7);
            cboBotSelect.Size = new Size(200, 25);
            cboBotSelect.SelectedIndexChanged += CboBotSelect_SelectedIndexChanged;

            // btnRefresh
            btnRefresh.Location = new Point(254, 6);
            btnRefresh.Size = new Size(60, 26);
            btnRefresh.Text = "刷新";
            btnRefresh.Click += BtnRefresh_Click;

            // txtSearch
            txtSearch.Location = new Point(322, 7);
            txtSearch.Size = new Size(160, 23);
            txtSearch.PlaceholderText = "🔍 搜索…";
            txtSearch.TextChanged += TxtSearch_TextChanged;

            // tabControl
            tabControl.Dock = DockStyle.Fill;

            // lblStatus
            lblStatus.Dock = DockStyle.Bottom;
            lblStatus.Height = 20;
            lblStatus.TextAlign = ContentAlignment.MiddleRight;
            lblStatus.ForeColor = Color.Gray;
            lblStatus.Text = "未加载";

            Controls.Add(tabControl);
            Controls.Add(toolStrip);
            Controls.Add(lblStatus);
            Dock = DockStyle.Fill;
            Name = "PlayerDataPanel";

            toolStrip.ResumeLayout(false);
            ResumeLayout(false);
        }

        private Panel toolStrip;
        private Label lblBot;
        private ComboBox cboBotSelect;
        private Button btnRefresh;
        private TextBox txtSearch;
        private TabControl tabControl;
        private Label lblStatus;
    }
}
