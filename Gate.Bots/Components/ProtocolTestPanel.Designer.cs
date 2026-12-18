using System.Drawing;
using System.Windows.Forms;

namespace Common.Bots.Components
{
    partial class ProtocolTestPanel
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
            if (disposing)
            {
                // 取消订阅事件
                if (currentBotsManager != null)
                {
                    UnsubscribeBotsEvents();
                    currentBotsManager = null;
                }

                if (components != null)
                {
                    components.Dispose();
                }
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
            this.lblAccount = new System.Windows.Forms.Label();
            this.cbAccount = new System.Windows.Forms.ComboBox();
            this.lblProtocolId = new System.Windows.Forms.Label();
            this.cbProtocolId = new System.Windows.Forms.ComboBox();
            this.lblHistory = new System.Windows.Forms.Label();
            this.cbHistory = new System.Windows.Forms.ComboBox();
            this.lblProtocolContent = new System.Windows.Forms.Label();
            this.tbProtocolContent = new System.Windows.Forms.TextBox();
            this.lblResponse = new System.Windows.Forms.Label();
            this.tbResponse = new System.Windows.Forms.TextBox();
            this.btnSend = new System.Windows.Forms.Button();
            this.btnClear = new System.Windows.Forms.Button();
            this.btnRefresh = new System.Windows.Forms.Button();
            this.lblStatus = new System.Windows.Forms.Label();
            this.SuspendLayout();
            //
            // lblAccount
            //
            this.lblAccount.AutoSize = true;
            this.lblAccount.Location = new System.Drawing.Point(20, 20);
            this.lblAccount.Name = "lblAccount";
            this.lblAccount.Size = new System.Drawing.Size(32, 17);
            this.lblAccount.TabIndex = 0;
            this.lblAccount.Text = "账号";
            //
            // cbAccount
            //
            this.cbAccount.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cbAccount.FormattingEnabled = true;
            this.cbAccount.Location = new System.Drawing.Point(100, 17);
            this.cbAccount.Name = "cbAccount";
            this.cbAccount.Size = new System.Drawing.Size(300, 25);
            this.cbAccount.TabIndex = 1;
            //
            // lblProtocolId
            //
            this.lblProtocolId.AutoSize = true;
            this.lblProtocolId.Location = new System.Drawing.Point(20, 60);
            this.lblProtocolId.Name = "lblProtocolId";
            this.lblProtocolId.Size = new System.Drawing.Size(44, 17);
            this.lblProtocolId.TabIndex = 2;
            this.lblProtocolId.Text = "协议号";
            //
            // cbProtocolId
            //
            this.cbProtocolId.AutoCompleteMode = System.Windows.Forms.AutoCompleteMode.SuggestAppend;
            this.cbProtocolId.AutoCompleteSource = System.Windows.Forms.AutoCompleteSource.ListItems;
            this.cbProtocolId.FormattingEnabled = true;
            this.cbProtocolId.Location = new System.Drawing.Point(100, 57);
            this.cbProtocolId.Name = "cbProtocolId";
            this.cbProtocolId.Size = new System.Drawing.Size(400, 25);
            this.cbProtocolId.TabIndex = 3;
            //
            // lblHistory
            //
            this.lblHistory.AutoSize = true;
            this.lblHistory.Location = new System.Drawing.Point(520, 60);
            this.lblHistory.Name = "lblHistory";
            this.lblHistory.Size = new System.Drawing.Size(56, 17);
            this.lblHistory.TabIndex = 12;
            this.lblHistory.Text = "历史记录";
            //
            // cbHistory
            //
            this.cbHistory.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cbHistory.FormattingEnabled = true;
            this.cbHistory.Location = new System.Drawing.Point(590, 57);
            this.cbHistory.Name = "cbHistory";
            this.cbHistory.Size = new System.Drawing.Size(260, 25);
            this.cbHistory.TabIndex = 13;
            //
            // lblProtocolContent
            //
            this.lblProtocolContent.AutoSize = true;
            this.lblProtocolContent.Location = new System.Drawing.Point(20, 100);
            this.lblProtocolContent.Name = "lblProtocolContent";
            this.lblProtocolContent.Size = new System.Drawing.Size(56, 17);
            this.lblProtocolContent.TabIndex = 4;
            this.lblProtocolContent.Text = "协议内容";
            //
            // tbProtocolContent
            //
            this.tbProtocolContent.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.tbProtocolContent.Font = new System.Drawing.Font("Consolas", 10F);
            this.tbProtocolContent.Location = new System.Drawing.Point(100, 100);
            this.tbProtocolContent.Multiline = true;
            this.tbProtocolContent.Name = "tbProtocolContent";
            this.tbProtocolContent.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.tbProtocolContent.Size = new System.Drawing.Size(750, 150);
            this.tbProtocolContent.TabIndex = 5;
            this.tbProtocolContent.PlaceholderText = "JSON 格式的协议内容，例如: {\"questtype\":\"20\"}";
            //
            // lblResponse
            //
            this.lblResponse.AutoSize = true;
            this.lblResponse.Location = new System.Drawing.Point(20, 300);
            this.lblResponse.Name = "lblResponse";
            this.lblResponse.Size = new System.Drawing.Size(68, 17);
            this.lblResponse.TabIndex = 6;
            this.lblResponse.Text = "返回数据：";
            //
            // tbResponse
            //
            this.tbResponse.Anchor = ((System.Windows.Forms.AnchorStyles)((((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom)
            | System.Windows.Forms.AnchorStyles.Left)
            | System.Windows.Forms.AnchorStyles.Right)));
            this.tbResponse.BackColor = System.Drawing.Color.WhiteSmoke;
            this.tbResponse.Font = new System.Drawing.Font("Consolas", 10F);
            this.tbResponse.Location = new System.Drawing.Point(100, 300);
            this.tbResponse.Multiline = true;
            this.tbResponse.Name = "tbResponse";
            this.tbResponse.ReadOnly = true;
            this.tbResponse.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.tbResponse.Size = new System.Drawing.Size(750, 350);
            this.tbResponse.TabIndex = 7;
            //
            // btnSend
            //
            this.btnSend.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(0)))), ((int)(((byte)(122)))), ((int)(((byte)(204)))));
            this.btnSend.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnSend.ForeColor = System.Drawing.Color.White;
            this.btnSend.Location = new System.Drawing.Point(100, 260);
            this.btnSend.Name = "btnSend";
            this.btnSend.Size = new System.Drawing.Size(80, 30);
            this.btnSend.TabIndex = 8;
            this.btnSend.Text = "发送";
            this.btnSend.UseVisualStyleBackColor = false;
            //
            // btnClear
            //
            this.btnClear.Location = new System.Drawing.Point(200, 260);
            this.btnClear.Name = "btnClear";
            this.btnClear.Size = new System.Drawing.Size(80, 30);
            this.btnClear.TabIndex = 9;
            this.btnClear.Text = "清空日志";
            this.btnClear.UseVisualStyleBackColor = true;
            //
            // btnRefresh
            //
            this.btnRefresh.Location = new System.Drawing.Point(420, 15);
            this.btnRefresh.Name = "btnRefresh";
            this.btnRefresh.Size = new System.Drawing.Size(80, 27);
            this.btnRefresh.TabIndex = 10;
            this.btnRefresh.Text = "刷新";
            this.btnRefresh.UseVisualStyleBackColor = true;
            //
            // lblStatus
            //
            this.lblStatus.AutoSize = true;
            this.lblStatus.Location = new System.Drawing.Point(300, 267);
            this.lblStatus.Name = "lblStatus";
            this.lblStatus.Size = new System.Drawing.Size(56, 17);
            this.lblStatus.TabIndex = 11;
            this.lblStatus.Text = "就绪";
            this.lblStatus.ForeColor = System.Drawing.Color.Gray;
            //
            // ProtocolTestPanel
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.Controls.Add(this.cbHistory);
            this.Controls.Add(this.lblHistory);
            this.Controls.Add(this.lblStatus);
            this.Controls.Add(this.btnRefresh);
            this.Controls.Add(this.btnClear);
            this.Controls.Add(this.btnSend);
            this.Controls.Add(this.tbResponse);
            this.Controls.Add(this.lblResponse);
            this.Controls.Add(this.tbProtocolContent);
            this.Controls.Add(this.lblProtocolContent);
            this.Controls.Add(this.cbProtocolId);
            this.Controls.Add(this.lblProtocolId);
            this.Controls.Add(this.cbAccount);
            this.Controls.Add(this.lblAccount);
            this.Name = "ProtocolTestPanel";
            this.Size = new System.Drawing.Size(870, 670);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Label lblAccount;
        private System.Windows.Forms.ComboBox cbAccount;
        private System.Windows.Forms.Label lblProtocolId;
        private System.Windows.Forms.ComboBox cbProtocolId;
        private System.Windows.Forms.Label lblHistory;
        private System.Windows.Forms.ComboBox cbHistory;
        private System.Windows.Forms.Label lblProtocolContent;
        private System.Windows.Forms.TextBox tbProtocolContent;
        private System.Windows.Forms.Label lblResponse;
        private System.Windows.Forms.TextBox tbResponse;
        private System.Windows.Forms.Button btnSend;
        private System.Windows.Forms.Button btnClear;
        private System.Windows.Forms.Button btnRefresh;
        private System.Windows.Forms.Label lblStatus;
    }
}
