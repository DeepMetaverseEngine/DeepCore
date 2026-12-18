using System.Drawing;
using System.Windows.Forms;

namespace Common.Bots
{
    partial class OverlayForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;
        private Panel panelMask;
        private ComboBox comboBoxServer;
        private Button btnSelectServer;
        private Label lblSelectServer;
        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            panelMask = new Panel();
            comboBoxServer = new ComboBox();
            btnSelectServer = new Button();
            lblSelectServer = new Label();
            panelMask.SuspendLayout();
            SuspendLayout();
            //
            // panelMask
            //
            panelMask.BackColor = Color.White;
            panelMask.Controls.Add(comboBoxServer);
            panelMask.Controls.Add(btnSelectServer);
            panelMask.Controls.Add(lblSelectServer);
            panelMask.Dock = DockStyle.Fill;
            panelMask.Location = new Point(0, 0);
            panelMask.Name = "panelMask";
            panelMask.Size = new Size(800, 450);
            panelMask.TabIndex = 2;
            //
            // comboBoxServer
            //
            comboBoxServer.DropDownStyle = ComboBoxStyle.DropDownList;
            comboBoxServer.Location = new Point(261, 184);
            comboBoxServer.Name = "comboBoxServer";
            comboBoxServer.Size = new Size(200, 25);
            comboBoxServer.TabIndex = 0;
            //
            // btnSelectServer
            //
            btnSelectServer.Location = new Point(261, 244);
            btnSelectServer.Name = "btnSelectServer";
            btnSelectServer.Size = new Size(75, 23);
            btnSelectServer.TabIndex = 1;
            btnSelectServer.Text = "确定";
            btnSelectServer.Click += btnSelectServer_Click;
            //
            // lblSelectServer
            //
            lblSelectServer.AutoSize = true;
            lblSelectServer.Location = new Point(261, 140);
            lblSelectServer.Name = "lblSelectServer";
            lblSelectServer.Size = new Size(92, 17);
            lblSelectServer.TabIndex = 2;
            lblSelectServer.Text = "请选择服务器：";
            //
            // OverlayForm
            //
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            ControlBox = false;
            Controls.Add(panelMask);
            //FormBorderStyle = FormBorderStyle.None;
            Name = "OverlayForm";

            //ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Form1";

            panelMask.ResumeLayout(false);
            panelMask.PerformLayout();
            ResumeLayout(false);
        }

        #endregion
    }
}
