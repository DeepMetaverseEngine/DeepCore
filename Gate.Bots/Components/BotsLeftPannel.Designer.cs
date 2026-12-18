using System.Windows.Forms;

namespace Common.Bots
{
    partial class BotsLeftPannel
    {
        /// <summary>
        /// 必需的设计器变量。
        /// </summary>
        private System.ComponentModel.IContainer components = null;
        //private TableLayoutPanel tableLayout;
        private BotsLoginPannel botsLoginPannel;
        private Panel panelContainer;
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
            //tableLayout = new TableLayoutPanel();
            panelContainer = new Panel();
            botsLoginPannel = new BotsLoginPannel();
            //tableLayout.SuspendLayout();
            panelContainer.SuspendLayout();
            SuspendLayout();
            //
            // tableLayout
            //
            //tableLayout.ColumnCount = 1;
            //tableLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            //tableLayout.Controls.Add(panelContainer, 0, 1);
            //tableLayout.Dock = DockStyle.Fill;
            //tableLayout.Location = new Point(0, 0);
            //tableLayout.Name = "tableLayout";
            //tableLayout.RowCount = 1;
            //tableLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            //tableLayout.Size = new Size(274, 600);
            //tableLayout.TabIndex = 0;
            //
            // panelContainer
            //
            panelContainer.AutoScroll = true;
            panelContainer.BackColor = Color.Transparent;
            panelContainer.Controls.Add(botsLoginPannel);
            panelContainer.Dock = DockStyle.Fill;
            panelContainer.Location = new Point(0, 0);
            panelContainer.Name = "panelContainer";
            panelContainer.Size = new Size(268, 600);
            panelContainer.TabIndex = 1;
            //
            // botsLoginPannel
            //
            botsLoginPannel.Dock = DockStyle.Fill;
            botsLoginPannel.Location = new Point(0, 0);
            botsLoginPannel.Name = "botsLoginPannel";
            botsLoginPannel.Size = new Size(268, 600);
            botsLoginPannel.TabIndex = 0;
            //
            // BotsLeftPannel
            //
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(panelContainer);
            MaximumSize = new Size(269, 600);
            MinimumSize = new Size(269, 400);
            Name = "BotsLeftPannel";
            Size = new Size(270, 600);
            //tableLayout.ResumeLayout(false);
            panelContainer.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion
    }
}
