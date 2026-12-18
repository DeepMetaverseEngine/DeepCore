using System.Drawing;
using System.Windows.Forms;

namespace Common.Bots
{
    partial class BotsInfoShowPannel
    {

        /// <summary>
        /// 必需的设计器变量。
        /// </summary>
        private System.ComponentModel.IContainer components = null;
        /// <summary>
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region 组件设计器生成的代码

        /// <summary>
        /// 设计器支持所需的方法 - 不要修改
        /// 使用代码编辑器修改此方法的内容。
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            tableLayout = new TableLayoutPanel();
            lblUsername = new Label();
            valUsername = new Label();
            lblUserCount = new Label();
            valUserCount = new Label();
            lblOnline = new Label();
            valOnline = new Label();
            lblOffline = new Label();
            valOffline = new Label();
            lblQps = new Label();
            valQps = new Label();
            lblSuccess = new Label();
            valSuccess = new Label();
            lblFail = new Label();
            valFail = new Label();
            btnClear = new Button();
            panelTest = new TableLayoutPanel();
            cbGroup = new ComboBox();
            numInterval = new NumericUpDown();
            numLoop = new NumericUpDown();
            btnExec = new Button();
            lblGroup = new Label();
            lblAction = new Label();
            lblInverval = new Label();
            lblLoopNum = new Label();
            cbAction = new ComboBox();
            uitimer = new System.Windows.Forms.Timer(components);
            tableLayout.SuspendLayout();
            panelTest.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numInterval).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numLoop).BeginInit();
            SuspendLayout();
            //
            // tableLayout
            //
            tableLayout.ColumnCount = 2;
            tableLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            tableLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            tableLayout.Controls.Add(lblUsername, 0, 0);
            tableLayout.Controls.Add(valUsername, 1, 0);
            tableLayout.Controls.Add(lblUserCount, 0, 1);
            tableLayout.Controls.Add(valUserCount, 1, 1);
            tableLayout.Controls.Add(lblOnline, 0, 2);
            tableLayout.Controls.Add(valOnline, 1, 2);
            tableLayout.Controls.Add(lblOffline, 0, 3);
            tableLayout.Controls.Add(valOffline, 1, 3);
            tableLayout.Controls.Add(lblQps, 0, 4);
            tableLayout.Controls.Add(valQps, 1, 4);
            tableLayout.Controls.Add(lblSuccess, 0, 5);
            tableLayout.Controls.Add(valSuccess, 1, 5);
            tableLayout.Controls.Add(lblFail, 0, 6);
            tableLayout.Controls.Add(valFail, 1, 6);
            tableLayout.Controls.Add(btnClear, 0, 7);
            tableLayout.Controls.Add(panelTest, 0, 8);
            tableLayout.Dock = DockStyle.Fill;
            tableLayout.Location = new Point(0, 0);
            tableLayout.Name = "tableLayout";
            tableLayout.RowCount = 9;
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
            tableLayout.Size = new Size(300, 530);
            tableLayout.TabIndex = 0;
            //
            // lblUsername
            //
            lblUsername.Dock = DockStyle.Fill;
            lblUsername.Location = new Point(3, 0);
            lblUsername.Name = "lblUsername";
            lblUsername.Size = new Size(114, 32);
            lblUsername.TabIndex = 0;
            lblUsername.Text = "用户名前缀";
            lblUsername.TextAlign = ContentAlignment.MiddleRight;
            //
            // valUsername
            //
            valUsername.Dock = DockStyle.Fill;
            valUsername.Location = new Point(123, 0);
            valUsername.Name = "valUsername";
            valUsername.Size = new Size(174, 32);
            valUsername.TabIndex = 1;
            valUsername.Text = "-";
            valUsername.TextAlign = ContentAlignment.MiddleLeft;
            //
            // lblUserCount
            //
            lblUserCount.Dock = DockStyle.Fill;
            lblUserCount.Location = new Point(3, 32);
            lblUserCount.Name = "lblUserCount";
            lblUserCount.Size = new Size(114, 32);
            lblUserCount.TabIndex = 2;
            lblUserCount.Text = "用户数量";
            lblUserCount.TextAlign = ContentAlignment.MiddleRight;
            //
            // valUserCount
            //
            valUserCount.Dock = DockStyle.Fill;
            valUserCount.Location = new Point(123, 32);
            valUserCount.Name = "valUserCount";
            valUserCount.Size = new Size(174, 32);
            valUserCount.TabIndex = 3;
            valUserCount.Text = "-";
            valUserCount.TextAlign = ContentAlignment.MiddleLeft;
            //
            // lblOnline
            //
            lblOnline.Dock = DockStyle.Fill;
            lblOnline.Location = new Point(3, 64);
            lblOnline.Name = "lblOnline";
            lblOnline.Size = new Size(114, 32);
            lblOnline.TabIndex = 4;
            lblOnline.Text = "在线人数";
            lblOnline.TextAlign = ContentAlignment.MiddleRight;
            //
            // valOnline
            //
            valOnline.Dock = DockStyle.Fill;
            valOnline.Location = new Point(123, 64);
            valOnline.Name = "valOnline";
            valOnline.Size = new Size(174, 32);
            valOnline.TabIndex = 5;
            valOnline.Text = "-";
            valOnline.TextAlign = ContentAlignment.MiddleLeft;
            //
            // lblOffline
            //
            lblOffline.Dock = DockStyle.Fill;
            lblOffline.Location = new Point(3, 96);
            lblOffline.Name = "lblOffline";
            lblOffline.Size = new Size(114, 32);
            lblOffline.TabIndex = 6;
            lblOffline.Text = "离线人数";
            lblOffline.TextAlign = ContentAlignment.MiddleRight;
            //
            // valOffline
            //
            valOffline.Dock = DockStyle.Fill;
            valOffline.Location = new Point(123, 96);
            valOffline.Name = "valOffline";
            valOffline.Size = new Size(174, 32);
            valOffline.TabIndex = 7;
            valOffline.Text = "-";
            valOffline.TextAlign = ContentAlignment.MiddleLeft;
            //
            // lblQps
            //
            lblQps.Dock = DockStyle.Fill;
            lblQps.Location = new Point(3, 128);
            lblQps.Name = "lblQps";
            lblQps.Size = new Size(114, 32);
            lblQps.TabIndex = 8;
            lblQps.Text = "登录QPS";
            lblQps.TextAlign = ContentAlignment.MiddleRight;
            //
            // valQps
            //
            valQps.Dock = DockStyle.Fill;
            valQps.Location = new Point(123, 128);
            valQps.Name = "valQps";
            valQps.Size = new Size(174, 32);
            valQps.TabIndex = 9;
            valQps.Text = "-";
            valQps.TextAlign = ContentAlignment.MiddleLeft;
            //
            // lblSuccess
            //
            lblSuccess.Dock = DockStyle.Fill;
            lblSuccess.Location = new Point(3, 160);
            lblSuccess.Name = "lblSuccess";
            lblSuccess.Size = new Size(114, 32);
            lblSuccess.TabIndex = 10;
            lblSuccess.Text = "成功次数";
            lblSuccess.TextAlign = ContentAlignment.MiddleRight;
            //
            // valSuccess
            //
            valSuccess.Dock = DockStyle.Fill;
            valSuccess.Location = new Point(123, 160);
            valSuccess.Name = "valSuccess";
            valSuccess.Size = new Size(174, 32);
            valSuccess.TabIndex = 11;
            valSuccess.Text = "-";
            valSuccess.TextAlign = ContentAlignment.MiddleLeft;
            //
            // lblFail
            //
            lblFail.Dock = DockStyle.Fill;
            lblFail.Location = new Point(3, 192);
            lblFail.Name = "lblFail";
            lblFail.Size = new Size(114, 32);
            lblFail.TabIndex = 12;
            lblFail.Text = "失败次数";
            lblFail.TextAlign = ContentAlignment.MiddleRight;
            //
            // valFail
            //
            valFail.Dock = DockStyle.Fill;
            valFail.Location = new Point(123, 192);
            valFail.Name = "valFail";
            valFail.Size = new Size(174, 32);
            valFail.TabIndex = 13;
            valFail.Text = "-";
            valFail.TextAlign = ContentAlignment.MiddleLeft;
            //
            // btnClear
            //
            btnClear.Anchor = AnchorStyles.None;
            tableLayout.SetColumnSpan(btnClear, 2);
            btnClear.Location = new Point(90, 232);
            btnClear.Name = "btnClear";
            btnClear.Size = new Size(120, 23);
            btnClear.TabIndex = 14;
            btnClear.Text = "清除测试数据";
            //
            // panelTest
            //
            panelTest.ColumnCount = 2;
            tableLayout.SetColumnSpan(panelTest, 2);
            panelTest.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            panelTest.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            panelTest.Controls.Add(cbGroup, 1, 0);
            panelTest.Controls.Add(numInterval, 1, 2);
            panelTest.Controls.Add(numLoop, 1, 3);
            panelTest.Controls.Add(btnExec, 1, 5);
            panelTest.Controls.Add(lblGroup, 0, 0);
            panelTest.Controls.Add(lblAction, 0, 1);
            panelTest.Controls.Add(lblInverval, 0, 2);
            panelTest.Controls.Add(lblLoopNum, 0, 3);
            panelTest.Controls.Add(cbAction, 1, 1);
            panelTest.Dock = DockStyle.Fill;
            panelTest.Location = new Point(3, 267);
            panelTest.Name = "panelTest";
            panelTest.RowCount = 7;
            panelTest.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            panelTest.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            panelTest.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            panelTest.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            panelTest.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            panelTest.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            panelTest.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            panelTest.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F));
            panelTest.Size = new Size(294, 260);
            panelTest.TabIndex = 15;
            //
            // cbGroup
            //
            cbGroup.DropDownStyle = ComboBoxStyle.DropDownList;
            cbGroup.Location = new Point(120, 3);
            cbGroup.Name = "cbGroup";
            cbGroup.Size = new Size(118, 25);
            cbGroup.TabIndex = 0;
            //
            // numInterval
            //
            numInterval.Increment = new decimal(new int[] { 100, 0, 0, 0 });
            numInterval.Location = new Point(117, 68);
            numInterval.Margin = new Padding(0, 4, 0, 4);
            numInterval.Maximum = new decimal(new int[] { 10000000, 0, 0, 0 });
            numInterval.Minimum = new decimal(new int[] { 200, 0, 0, 0 });
            numInterval.Name = "numInterval";
            numInterval.Size = new Size(84, 23);
            numInterval.TabIndex = 2;
            numInterval.Value = new decimal(new int[] { 200, 0, 0, 0 });
            //
            // numLoop
            //
            numLoop.Location = new Point(117, 100);
            numLoop.Margin = new Padding(0, 4, 0, 4);
            numLoop.Maximum = new decimal(new int[] { 10000000, 0, 0, 0 });
            numLoop.Minimum = new decimal(new int[] { 1, 0, 0, int.MinValue });
            numLoop.Name = "numLoop";
            numLoop.Size = new Size(84, 23);
            numLoop.TabIndex = 3;
            numLoop.Value = new decimal(new int[] { 1, 0, 0, 0 });
            //
            // btnExec
            //
            btnExec.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnExec.Location = new Point(117, 164);
            btnExec.Margin = new Padding(0, 4, 0, 0);
            btnExec.Name = "btnExec";
            btnExec.Size = new Size(84, 28);
            btnExec.TabIndex = 5;
            btnExec.Text = "执行";
            btnExec.MouseClick += btnExec_MouseClick;
            //
            // lblGroup
            //
            lblGroup.Location = new Point(0, 4);
            lblGroup.Margin = new Padding(0, 4, 0, 4);
            lblGroup.Name = "lblGroup";
            lblGroup.Size = new Size(117, 16);
            lblGroup.TabIndex = 6;
            lblGroup.Text = "测试分组";
            lblGroup.TextAlign = ContentAlignment.MiddleRight;
            //
            // lblAction
            //
            lblAction.Location = new Point(0, 36);
            lblAction.Margin = new Padding(0, 4, 0, 4);
            lblAction.Name = "lblAction";
            lblAction.Size = new Size(100, 16);
            lblAction.TabIndex = 7;
            lblAction.Text = "行为";
            lblAction.TextAlign = ContentAlignment.MiddleRight;
            //
            // lblInverval
            //
            lblInverval.Location = new Point(0, 68);
            lblInverval.Margin = new Padding(0, 4, 0, 4);
            lblInverval.Name = "lblInverval";
            lblInverval.Size = new Size(100, 16);
            lblInverval.TabIndex = 8;
            lblInverval.Text = "用例间隔";
            lblInverval.TextAlign = ContentAlignment.MiddleRight;
            //
            // lblLoopNum
            //
            lblLoopNum.Location = new Point(0, 100);
            lblLoopNum.Margin = new Padding(0, 4, 0, 4);
            lblLoopNum.Name = "lblLoopNum";
            lblLoopNum.Size = new Size(100, 16);
            lblLoopNum.TabIndex = 9;
            lblLoopNum.Text = "执行次数";
            lblLoopNum.TextAlign = ContentAlignment.MiddleRight;
            //
            // cbAction
            //
            cbAction.DropDownStyle = ComboBoxStyle.DropDownList;
            cbAction.Location = new Point(120, 35);
            cbAction.Name = "cbAction";
            cbAction.Size = new Size(118, 25);
            cbAction.TabIndex = 1;
            //
            // uitimer
            //
            uitimer.Interval = 1000;
            uitimer.Tick += uitimer_Tick;
            //
            // BotsInfoShowPannel
            //
            Controls.Add(tableLayout);
            Name = "BotsInfoShowPannel";
            Size = new Size(300, 530);
            tableLayout.ResumeLayout(false);
            panelTest.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)numInterval).EndInit();
            ((System.ComponentModel.ISupportInitialize)numLoop).EndInit();
            ResumeLayout(false);
        }

        #endregion
        private TableLayoutPanel tableLayout;
        private Label lblUsername;
        private Label valUsername;
        private Label lblUserCount;
        private Label valUserCount;
        private Label lblOnline;
        private Label valOnline;
        private Label lblOffline;
        private Label valOffline;
        private Label lblQps;
        private Label valQps;
        private Label lblSuccess;
        private Label valSuccess;
        private Label lblFail;
        private Label valFail;
        private Button btnClear;
        private ComboBox cbGroup;
        private ComboBox cbAction;

        private NumericUpDown numInterval;
        private NumericUpDown numLoop;
        private Button btnExec;
        private Label lblGroup;
        private Label lblAction;
        private Label lblInverval;
        private Label lblLoopNum;


        private TableLayoutPanel panelTest;
        private System.Windows.Forms.Timer uitimer;
    }
}
