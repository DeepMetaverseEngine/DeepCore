using System.Drawing;
using System.Windows.Forms;

namespace Common.Bots
{
    partial class TinyBotsMain
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;
        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                components?.Dispose();
                _uiRefreshTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            tabControl1 = new TabControl();
            tabPage1 = new TabPage();
            dataGridView1 = new DataGridView();
            panelPaging = new Panel();
            btnFirstPage = new Button();
            btnPrevPage = new Button();
            btnNextPage = new Button();
            btnLastPage = new Button();
            labelPageInfo = new Label();
            tabPage2 = new TabPage();
            splitContainer1 = new SplitContainer();
            tabPage3 = new TabPage();
            tabPage4 = new TabPage();
            protocolTestPanel = new Components.ProtocolTestPanel();
            playerDataPanel = new Components.PlayerDataPanel();
            treeviewCase = new TreeView();
            splitContainer2 = new SplitContainer();
            listboxCase = new ListBox();
            panelAddCase = new Panel();
            btnAddCase = new Button();
            btnClearAdd = new Button();
            tbAddCase = new TextBox();
            cbAddGroup = new ComboBox();
            lblAddCase = new Label();
            lbAddGroup = new Label();
            panelEditeCase = new Panel();
            cbEditeCase = new ComboBox();
            cbEditeGroup = new ComboBox();
            lblCaseName = new Label();
            lblCaseGroup = new Label();
            btnDelEdite = new Button();
            btnSaveCase = new Button();
            rbEditCase = new RadioButton();
            rbAddCase = new RadioButton();
            mainSplitContainer = new SplitContainer();
            collapse1 = new AntdUI.Collapse();
            btnAddBotGroup = new AntdUI.Button();
            tabControl1.SuspendLayout();
            tabPage1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dataGridView1).BeginInit();
            panelPaging.SuspendLayout();
            tabPage2.SuspendLayout();
            tabPage4.SuspendLayout();
            tabPage3.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainer1).BeginInit();
            splitContainer1.Panel1.SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();
            splitContainer1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainer2).BeginInit();
            splitContainer2.Panel1.SuspendLayout();
            splitContainer2.Panel2.SuspendLayout();
            splitContainer2.SuspendLayout();
            panelAddCase.SuspendLayout();
            panelEditeCase.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)mainSplitContainer).BeginInit();
            mainSplitContainer.Panel1.SuspendLayout();
            mainSplitContainer.Panel2.SuspendLayout();
            mainSplitContainer.SuspendLayout();
            SuspendLayout();
            //
            // tabControl1
            //
            tabControl1.Controls.Add(tabPage1);
            tabControl1.Controls.Add(tabPage2);
            tabControl1.Controls.Add(tabPage3);
            tabControl1.Controls.Add(tabPage4);
            tabControl1.Dock = DockStyle.Right;
            tabControl1.Location = new Point(0, 0);
            tabControl1.Name = "tabControl1";
            tabControl1.SelectedIndex = 0;
            tabControl1.Size = new Size(922, 800);
            tabControl1.TabIndex = 3;
            //
            // tabPage1
            //
            tabPage1.Controls.Add(dataGridView1);
            tabPage1.Controls.Add(panelPaging);
            tabPage1.Location = new Point(4, 26);
            tabPage1.Name = "tabPage1";
            tabPage1.Padding = new Padding(3);
            tabPage1.Size = new Size(914, 770);
            tabPage1.TabIndex = 0;
            tabPage1.Text = "机器人列表";
            tabPage1.UseVisualStyleBackColor = true;
            //
            // dataGridView1
            //
            dataGridView1.BackgroundColor = Color.WhiteSmoke;
            dataGridView1.ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;
            dataGridView1.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridView1.Dock = DockStyle.Fill;
            dataGridView1.Location = new Point(3, 3);
            dataGridView1.Name = "dataGridView1";
            dataGridView1.RowHeadersVisible = false;
            dataGridView1.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dataGridView1.Size = new Size(908, 734);
            dataGridView1.TabIndex = 0;
            dataGridView1.CellDoubleClick += dataGridView1_CellDoubleClick;
            //
            // panelPaging
            //
            panelPaging.Controls.Add(btnFirstPage);
            panelPaging.Controls.Add(btnPrevPage);
            panelPaging.Controls.Add(btnNextPage);
            panelPaging.Controls.Add(btnLastPage);
            panelPaging.Controls.Add(labelPageInfo);
            panelPaging.Dock = DockStyle.Bottom;
            panelPaging.Location = new Point(3, 737);
            panelPaging.Name = "panelPaging";
            panelPaging.Size = new Size(908, 30);
            panelPaging.TabIndex = 1;
            //
            // btnFirstPage
            //
            btnFirstPage.Location = new Point(10, 3);
            btnFirstPage.Name = "btnFirstPage";
            btnFirstPage.Size = new Size(60, 23);
            btnFirstPage.TabIndex = 0;
            btnFirstPage.Text = "首页";
            //
            // btnPrevPage
            //
            btnPrevPage.Location = new Point(80, 3);
            btnPrevPage.Name = "btnPrevPage";
            btnPrevPage.Size = new Size(60, 23);
            btnPrevPage.TabIndex = 1;
            btnPrevPage.Text = "上一页";
            //
            // btnNextPage
            //
            btnNextPage.Location = new Point(150, 3);
            btnNextPage.Name = "btnNextPage";
            btnNextPage.Size = new Size(60, 23);
            btnNextPage.TabIndex = 2;
            btnNextPage.Text = "下一页";
            //
            // btnLastPage
            //
            btnLastPage.Location = new Point(220, 3);
            btnLastPage.Name = "btnLastPage";
            btnLastPage.Size = new Size(60, 23);
            btnLastPage.TabIndex = 3;
            btnLastPage.Text = "尾页";
            //
            // labelPageInfo
            //
            labelPageInfo.AutoSize = true;
            labelPageInfo.Location = new Point(300, 8);
            labelPageInfo.Name = "labelPageInfo";
            labelPageInfo.Size = new Size(67, 17);
            labelPageInfo.TabIndex = 4;
            labelPageInfo.Text = "第 1 / 1 页";
            //
            // tabPage2
            //
            tabPage2.Controls.Add(splitContainer1);
            tabPage2.Location = new Point(4, 26);
            tabPage2.Name = "tabPage2";
            tabPage2.Padding = new Padding(3);
            tabPage2.Size = new Size(914, 770);
            tabPage2.TabIndex = 1;
            tabPage2.Text = "用例编辑";
            tabPage2.UseVisualStyleBackColor = true;
            //
            // splitContainer1
            //
            splitContainer1.Dock = DockStyle.Fill;
            splitContainer1.Location = new Point(3, 3);
            splitContainer1.Name = "splitContainer1";
            //
            // splitContainer1.Panel1
            //
            splitContainer1.Panel1.Controls.Add(treeviewCase);
            //
            // splitContainer1.Panel2
            //
            splitContainer1.Panel2.Controls.Add(splitContainer2);
            splitContainer1.Size = new Size(908, 764);
            splitContainer1.SplitterDistance = 302;
            splitContainer1.TabIndex = 0;
            //
            // treeviewCase
            //
            treeviewCase.Dock = DockStyle.Fill;
            treeviewCase.Font = new Font("Microsoft YaHei UI", 15F);
            treeviewCase.ItemHeight = 30;
            treeviewCase.Location = new Point(0, 0);
            treeviewCase.Name = "treeviewCase";
            treeviewCase.Size = new Size(302, 764);
            treeviewCase.TabIndex = 0;
            treeviewCase.ItemDrag += treeviewCase_ItemDrag;
            //
            // splitContainer2
            //
            splitContainer2.Dock = DockStyle.Fill;
            splitContainer2.Location = new Point(0, 0);
            splitContainer2.Name = "splitContainer2";
            //
            // splitContainer2.Panel1
            //
            splitContainer2.Panel1.Controls.Add(listboxCase);
            //
            // splitContainer2.Panel2
            //
            splitContainer2.Panel2.Controls.Add(panelAddCase);
            splitContainer2.Panel2.Controls.Add(panelEditeCase);
            splitContainer2.Panel2.Controls.Add(rbEditCase);
            splitContainer2.Panel2.Controls.Add(rbAddCase);
            splitContainer2.Size = new Size(602, 764);
            splitContainer2.SplitterDistance = 314;
            splitContainer2.TabIndex = 0;
            //
            // listboxCase
            //
            listboxCase.Dock = DockStyle.Fill;
            listboxCase.DrawMode = DrawMode.OwnerDrawFixed;
            listboxCase.Font = new Font("Microsoft YaHei UI", 15F);
            listboxCase.FormattingEnabled = true;
            listboxCase.ItemHeight = 30;
            listboxCase.Location = new Point(0, 0);
            listboxCase.Name = "listboxCase";
            listboxCase.Size = new Size(314, 764);
            listboxCase.TabIndex = 0;
            listboxCase.DrawItem += listboxCase_DrawItem;
            listboxCase.DragDrop += listboxCase_DragDrop;
            listboxCase.DragEnter += listboxCase_DragEnter;
            listboxCase.DragOver += listboxCase_DragOver;
            listboxCase.DragLeave += listboxCase_DragLeave;
            listboxCase.MouseDown += listboxCase_MouseDown;
            listboxCase.MouseMove += listboxCase_MouseMove;
            //
            // panelAddCase
            //
            panelAddCase.Controls.Add(btnAddCase);
            panelAddCase.Controls.Add(btnClearAdd);
            panelAddCase.Controls.Add(tbAddCase);
            panelAddCase.Controls.Add(cbAddGroup);
            panelAddCase.Controls.Add(lblAddCase);
            panelAddCase.Controls.Add(lbAddGroup);
            panelAddCase.Location = new Point(3, 152);
            panelAddCase.Name = "panelAddCase";
            panelAddCase.Size = new Size(276, 250);
            panelAddCase.TabIndex = 4;
            //
            // btnAddCase
            //
            btnAddCase.Location = new Point(157, 201);
            btnAddCase.Name = "btnAddCase";
            btnAddCase.Size = new Size(75, 28);
            btnAddCase.TabIndex = 9;
            btnAddCase.Text = "保存用例";
            btnAddCase.UseVisualStyleBackColor = true;
            btnAddCase.Click += btnAddCase_Click;
            //
            // btnClearAdd
            //
            btnClearAdd.Location = new Point(31, 198);
            btnClearAdd.Name = "btnClearAdd";
            btnClearAdd.Size = new Size(97, 31);
            btnClearAdd.TabIndex = 8;
            btnClearAdd.Text = "清空选项";
            btnClearAdd.UseVisualStyleBackColor = true;
            btnClearAdd.Click += btnClearAdd_Click;
            //
            // tbAddCase
            //
            tbAddCase.Location = new Point(94, 104);
            tbAddCase.Name = "tbAddCase";
            tbAddCase.Size = new Size(121, 23);
            tbAddCase.TabIndex = 7;
            //
            // cbAddGroup
            //
            cbAddGroup.FormattingEnabled = true;
            cbAddGroup.Location = new Point(94, 33);
            cbAddGroup.Name = "cbAddGroup";
            cbAddGroup.Size = new Size(121, 25);
            cbAddGroup.TabIndex = 6;
            //
            // lblAddCase
            //
            lblAddCase.AutoSize = true;
            lblAddCase.Location = new Point(30, 107);
            lblAddCase.Name = "lblAddCase";
            lblAddCase.Size = new Size(32, 17);
            lblAddCase.TabIndex = 5;
            lblAddCase.Text = "用例";
            //
            // lbAddGroup
            //
            lbAddGroup.AutoSize = true;
            lbAddGroup.Location = new Point(31, 35);
            lbAddGroup.Name = "lbAddGroup";
            lbAddGroup.Size = new Size(44, 17);
            lbAddGroup.TabIndex = 4;
            lbAddGroup.Text = "用例组";
            //
            // panelEditeCase
            //
            panelEditeCase.Controls.Add(cbEditeCase);
            panelEditeCase.Controls.Add(cbEditeGroup);
            panelEditeCase.Controls.Add(lblCaseName);
            panelEditeCase.Controls.Add(lblCaseGroup);
            panelEditeCase.Controls.Add(btnDelEdite);
            panelEditeCase.Controls.Add(btnSaveCase);
            panelEditeCase.Location = new Point(3, 152);
            panelEditeCase.Name = "panelEditeCase";
            panelEditeCase.Size = new Size(276, 250);
            panelEditeCase.TabIndex = 5;
            panelEditeCase.Visible = false;
            //
            // cbEditeCase
            //
            cbEditeCase.DropDownStyle = ComboBoxStyle.DropDownList;
            cbEditeCase.FormattingEnabled = true;
            cbEditeCase.Location = new Point(94, 104);
            cbEditeCase.Name = "cbEditeCase";
            cbEditeCase.Size = new Size(121, 25);
            cbEditeCase.TabIndex = 3;
            //
            // cbEditeGroup
            //
            cbEditeGroup.DropDownStyle = ComboBoxStyle.DropDownList;
            cbEditeGroup.FormattingEnabled = true;
            cbEditeGroup.Location = new Point(94, 34);
            cbEditeGroup.Name = "cbEditeGroup";
            cbEditeGroup.Size = new Size(121, 25);
            cbEditeGroup.TabIndex = 2;
            //
            // lblCaseName
            //
            lblCaseName.AutoSize = true;
            lblCaseName.Location = new Point(30, 107);
            lblCaseName.Name = "lblCaseName";
            lblCaseName.Size = new Size(32, 17);
            lblCaseName.TabIndex = 1;
            lblCaseName.Text = "用例";
            //
            // lblCaseGroup
            //
            lblCaseGroup.AutoSize = true;
            lblCaseGroup.Location = new Point(30, 37);
            lblCaseGroup.Name = "lblCaseGroup";
            lblCaseGroup.Size = new Size(44, 17);
            lblCaseGroup.TabIndex = 0;
            lblCaseGroup.Text = "用例组";
            //
            // btnDelEdite
            //
            btnDelEdite.Location = new Point(30, 200);
            btnDelEdite.Name = "btnDelEdite";
            btnDelEdite.Size = new Size(98, 29);
            btnDelEdite.TabIndex = 0;
            btnDelEdite.Text = "删除用例";
            btnDelEdite.UseVisualStyleBackColor = true;
            btnDelEdite.Click += btnDelEdite_Click;
            //
            // btnSaveCase
            //
            btnSaveCase.Location = new Point(156, 200);
            btnSaveCase.Name = "btnSaveCase";
            btnSaveCase.Size = new Size(74, 29);
            btnSaveCase.TabIndex = 1;
            btnSaveCase.Text = "保存用例";
            btnSaveCase.UseVisualStyleBackColor = true;
            btnSaveCase.Click += btnSaveCase_Click;
            //
            // rbEditCase
            //
            rbEditCase.AutoSize = true;
            rbEditCase.Location = new Point(159, 44);
            rbEditCase.Name = "rbEditCase";
            rbEditCase.Size = new Size(74, 21);
            rbEditCase.TabIndex = 3;
            rbEditCase.Text = "编辑用例";
            rbEditCase.UseVisualStyleBackColor = true;
            rbEditCase.CheckedChanged += rbEditCase_CheckedChanged;
            //
            // rbAddCase
            //
            rbAddCase.AutoSize = true;
            rbAddCase.Checked = true;
            rbAddCase.Location = new Point(25, 44);
            rbAddCase.Name = "rbAddCase";
            rbAddCase.Size = new Size(86, 21);
            rbAddCase.TabIndex = 2;
            rbAddCase.TabStop = true;
            rbAddCase.Text = "自定义用例";
            rbAddCase.UseVisualStyleBackColor = true;
            rbAddCase.CheckedChanged += rbAddCase_CheckedChanged;
            //
            // tabPage3
            //
            tabPage3.Controls.Add(protocolTestPanel);
            tabPage3.Location = new Point(4, 26);
            tabPage3.Name = "tabPage3";
            tabPage3.Padding = new Padding(3);
            tabPage3.Size = new Size(914, 770);
            tabPage3.TabIndex = 2;
            tabPage3.Text = "协议测试";
            tabPage3.UseVisualStyleBackColor = true;
            //
            // tabPage4
            //
            tabPage4.Controls.Add(playerDataPanel);
            tabPage4.Location = new Point(4, 26);
            tabPage4.Name = "tabPage4";
            tabPage4.Padding = new Padding(3);
            tabPage4.Size = new Size(914, 770);
            tabPage4.TabIndex = 3;
            tabPage4.Text = "玩家数据";
            tabPage4.UseVisualStyleBackColor = true;
            //
            // playerDataPanel
            //
            playerDataPanel.Dock = DockStyle.Fill;
            playerDataPanel.Location = new Point(3, 3);
            playerDataPanel.Name = "playerDataPanel";
            playerDataPanel.Size = new Size(908, 764);
            playerDataPanel.TabIndex = 0;
            //
            // protocolTestPanel
            //
            protocolTestPanel.Dock = DockStyle.Fill;
            protocolTestPanel.Location = new Point(3, 3);
            protocolTestPanel.Name = "protocolTestPanel";
            protocolTestPanel.Size = new Size(908, 764);
            protocolTestPanel.TabIndex = 0;
            //
            // mainSplitContainer
            //
            mainSplitContainer.Dock = DockStyle.Fill;
            mainSplitContainer.Location = new Point(0, 0);
            mainSplitContainer.Name = "mainSplitContainer";
            //
            // mainSplitContainer.Panel1
            //
            mainSplitContainer.Panel1.Controls.Add(collapse1);
            mainSplitContainer.Panel1.Controls.Add(btnAddBotGroup);
            //
            // mainSplitContainer.Panel2
            //
            mainSplitContainer.Panel2.Controls.Add(tabControl1);
            mainSplitContainer.Size = new Size(1200, 800);
            mainSplitContainer.SplitterDistance = 274;
            mainSplitContainer.TabIndex = 0;
            //
            // collapse1
            //
            collapse1.Location = new Point(1, 49);
            collapse1.Name = "collapse1";
            collapse1.Size = new Size(269, 739);
            collapse1.TabIndex = 3;
            collapse1.Text = "collapse1";
            collapse1.Unique = true;
            collapse1.ExpandChanged += collapse1_ExpandChanged;
            //
            // btnAddBotGroup
            //
            btnAddBotGroup.Location = new Point(10, 14);
            btnAddBotGroup.Name = "btnAddBotGroup";
            btnAddBotGroup.Size = new Size(120, 29);
            btnAddBotGroup.TabIndex = 2;
            btnAddBotGroup.Text = "新建机器人组";
            btnAddBotGroup.Click += btnAddBotGroup_Click;
            //
            // TinyBotsMain
            //
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1200, 800);
            Controls.Add(mainSplitContainer);
            Name = "TinyBotsMain";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "机器人";
            tabControl1.ResumeLayout(false);
            tabPage1.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dataGridView1).EndInit();
            panelPaging.ResumeLayout(false);
            panelPaging.PerformLayout();
            tabPage2.ResumeLayout(false);
            tabPage3.ResumeLayout(false);
            tabPage4.ResumeLayout(false);
            splitContainer1.Panel1.ResumeLayout(false);
            splitContainer1.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer1).EndInit();
            splitContainer1.ResumeLayout(false);
            splitContainer2.Panel1.ResumeLayout(false);
            splitContainer2.Panel2.ResumeLayout(false);
            splitContainer2.Panel2.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainer2).EndInit();
            splitContainer2.ResumeLayout(false);
            panelAddCase.ResumeLayout(false);
            panelAddCase.PerformLayout();
            panelEditeCase.ResumeLayout(false);
            panelEditeCase.PerformLayout();
            mainSplitContainer.Panel1.ResumeLayout(false);
            mainSplitContainer.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)mainSplitContainer).EndInit();
            mainSplitContainer.ResumeLayout(false);
            ResumeLayout(false);

        }

        #endregion
        private SplitContainer mainSplitContainer;
        private TabControl tabControl1;
        private TabPage tabPage1;
        private TabPage tabPage2;
        private TabPage tabPage3;
        private TabPage tabPage4;
        private Components.ProtocolTestPanel protocolTestPanel;
        private Components.PlayerDataPanel playerDataPanel;
        private DataGridView dataGridView1;
        private Panel panelPaging;
        private Button btnFirstPage;
        private Button btnPrevPage;
        private Button btnNextPage;
        private Button btnLastPage;
        private Label labelPageInfo;
        private SplitContainer splitContainer1;
        private SplitContainer splitContainer2;
        private TreeView treeviewCase;
        private ListBox listboxCase;
        private Button btnSaveCase;
        private Button btnDelEdite;
        private RadioButton rbEditCase;
        private RadioButton rbAddCase;
        private Panel panelAddCase;
        private Panel panelEditeCase;
        private Label lblCaseName;
        private Label lblCaseGroup;
        private ComboBox cbEditeCase;
        private ComboBox cbEditeGroup;
        private ComboBox cbAddGroup;
        private Label lblAddCase;
        private Label lbAddGroup;
        private Button btnAddCase;
        private Button btnClearAdd;
        private TextBox tbAddCase;
        private AntdUI.Button btnAddBotGroup;
        private AntdUI.Collapse collapse1;
    }
}
