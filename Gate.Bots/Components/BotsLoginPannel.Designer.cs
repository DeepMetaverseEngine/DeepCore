using System.Windows.Forms;

namespace Common.Bots
{
    partial class BotsLoginPannel
    {
        private TableLayoutPanel tableLayout;
        private Label lblUsername;
        private TextBox txtUsername;
        private Label lblCount;
        private NumericUpDown numCount;
        private Button btnLogin;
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
            tableLayout = new TableLayoutPanel();
            lblUsername = new Label();
            txtUsername = new TextBox();
            lblCount = new Label();
            numCount = new NumericUpDown();
            btnLogin = new Button();
            tableLayout.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numCount).BeginInit();
            SuspendLayout();
            //
            // tableLayout
            //
            tableLayout.ColumnCount = 2;
            tableLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            tableLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            tableLayout.Controls.Add(lblUsername, 0, 0);
            tableLayout.Controls.Add(txtUsername, 1, 0);
            tableLayout.Controls.Add(lblCount, 0, 1);
            tableLayout.Controls.Add(numCount, 1, 1);
            tableLayout.Controls.Add(btnLogin, 1, 2);
            tableLayout.Dock = DockStyle.Fill;
            tableLayout.Location = new Point(0, 0);
            tableLayout.Name = "tableLayout";
            tableLayout.Padding = new Padding(0, 30, 20, 30);
            tableLayout.RowCount = 4;
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
            tableLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F));
            tableLayout.Size = new Size(265, 201);
            tableLayout.TabIndex = 0;
            //
            // lblUsername
            //
            lblUsername.Dock = DockStyle.Fill;
            lblUsername.Location = new Point(3, 30);
            lblUsername.Name = "lblUsername";
            lblUsername.Size = new Size(92, 40);
            lblUsername.TabIndex = 0;
            lblUsername.Text = "用户名：";
            lblUsername.TextAlign = ContentAlignment.MiddleRight;
            //
            // txtUsername
            //
            txtUsername.Location = new Point(103, 35);
            txtUsername.Margin = new Padding(5);
            txtUsername.Name = "txtUsername";
            txtUsername.Size = new Size(125, 23);
            txtUsername.TabIndex = 1;
            //
            // lblCount
            //
            lblCount.Dock = DockStyle.Fill;
            lblCount.Location = new Point(3, 70);
            lblCount.Name = "lblCount";
            lblCount.Size = new Size(92, 40);
            lblCount.TabIndex = 2;
            lblCount.Text = "数量：";
            lblCount.TextAlign = ContentAlignment.MiddleRight;
            //
            // numCount
            //
            numCount.Location = new Point(103, 75);
            numCount.Margin = new Padding(5);
            numCount.Maximum = new decimal(new int[] { 2000, 0, 0, 0 });
            numCount.Name = "numCount";
            numCount.Size = new Size(125, 23);
            numCount.TabIndex = 3;
            numCount.Value = new decimal(new int[] { 1, 0, 0, 0 });
            //
            // btnLogin
            //
            btnLogin.Anchor = AnchorStyles.Left;
            btnLogin.Location = new Point(103, 120);
            btnLogin.Margin = new Padding(5);
            btnLogin.Name = "btnLogin";
            btnLogin.Size = new Size(107, 29);
            btnLogin.TabIndex = 4;
            btnLogin.Text = "登录";
            //
            // BotsLoginPannel
            //
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(tableLayout);
            Name = "BotsLoginPannel";
            Size = new Size(265, 201);
            tableLayout.ResumeLayout(false);
            tableLayout.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numCount).EndInit();
            ResumeLayout(false);
        }

        #endregion
    }
}
