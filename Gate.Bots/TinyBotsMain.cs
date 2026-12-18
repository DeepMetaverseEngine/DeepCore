using AntdUI;
using Gate.Data;
using System;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Common.Bots;
using Common.Bots.ActionModule;
using Common.Bots.BotLogic;
using Common.Bots.DefinePlayerActions;

namespace Common.Bots
{
    public partial class TinyBotsMain : Form
    {
        private int botsGroupNum = 0;

        private BotsLeftPannel? currentPannel;
        public static ServerInfo? Server;
        private BindingSource botBindingSource = new BindingSource();
        private readonly System.Windows.Forms.Timer _uiRefreshTimer = new();

        [DllImport("user32.dll")]
        private static extern int SendMessage(IntPtr hWnd, int wMsg, bool wParam, int lParam);
        private const int WM_SETREDRAW = 11;

        private int CurrentPage = 1;

        public TinyBotsMain()
        {
            InitializeComponent();
            btnFirstPage.Click += (s, e) => { UpdateCurrentPage(1); };
            btnPrevPage.Click += (s, e) => { if (CurrentPage > 1) { CurrentPage--; UpdateCurrentPage(CurrentPage); } };
            btnNextPage.Click += (s, e) => { if (CurrentPage < GetAllBots()?.TotalPages) { CurrentPage++; UpdateCurrentPage(CurrentPage); } };
            btnLastPage.Click += (s, e) => { CurrentPage = GetAllBots()?.TotalPages ?? 1; UpdateCurrentPage(CurrentPage); };
            ShowOverlay();
            addBotGroup();
            InitDataGridView();
            InitTreeViewList();
            BindCaseList();
            listboxCase.AllowDrop = true;
            _uiRefreshTimer.Interval = 200;
            _uiRefreshTimer.Tick += (s, e) =>
            {
                var bots = GetAllBots();
                if (bots == null) return;
                SendMessage(dataGridView1.Handle, WM_SETREDRAW, false, 0);
                foreach (var bot in bots)
                    bot.RaiseBotPropertyChanged(string.Empty);
                SendMessage(dataGridView1.Handle, WM_SETREDRAW, true, 0);
                dataGridView1.Refresh();
            };
            _uiRefreshTimer.Start();
        }
        private OverlayForm? overlay;

        private void ShowOverlay()
        {
            overlay = new OverlayForm(this);
            overlay.Location = this.Location;

            overlay.ShowDialog();
        }

        public void SetServer(ServerInfo serverInfo)
        {
            Server = serverInfo;
            //组合name和IP
            this.Text = $"机器人 - {serverInfo.name}({serverInfo.address})";
        }

        private void InitDataGridView()
        {
            typeof(DataGridView)
                .GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(dataGridView1, true);
            dataGridView1.Columns.Clear();
            dataGridView1.AutoGenerateColumns = false;
            dataGridView1.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "RoleID",
                HeaderText = "RoleID",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                DataPropertyName = "RoleID"
            });
            dataGridView1.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Account",
                HeaderText = "Account",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                DataPropertyName = "Account"
            });
            dataGridView1.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Ping",
                HeaderText = "ping",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                DataPropertyName = "Ping"

            });
            dataGridView1.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Status",
                HeaderText = "状态",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                DataPropertyName = "ShowStatus"
            });
            dataGridView1.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "Case",
                HeaderText = "执行用例",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                DataPropertyName = "CaseName"
            });
            dataGridView1.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "CaseCount",
                HeaderText = "用例次数",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                DataPropertyName = "CaseCount"
            });
            dataGridView1.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "CaseFailCount",
                HeaderText = "用例失败次数",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                DataPropertyName = "CaseFailCount"
            });
            dataGridView1.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "MsgSendCount",
                HeaderText = "发送协议数",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                DataPropertyName = "MsgSendCount"
            });
            dataGridView1.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "MsgFailureCount",
                HeaderText = "协议失败次数",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                DataPropertyName = "MsgFailureCount"
            });
            dataGridView1.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "CaseloopCount",
                HeaderText = "用例循环次数",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                DataPropertyName = "CaseloopCount"
            });
            dataGridView1.DataSource = botBindingSource;
        }


        private void BindData()
        {
            botBindingSource.DataSource = GetAllBots(); // 只赋值集合，不要赋值为 BindingSource 本身
            this.UpdateCurrentPage(1);
        }


        private PagedBindingList<BotLogic.Bot>? GetAllBots()
        {
            if (currentPannel == null)
            {
                return null;
            }
            return currentPannel.BotsManager.bots;
        }
        private void UpdateCurrentPage(int page)
        {

            var allBots = GetAllBots();
            if (allBots == null) return;
            allBots.LoadPage(page);
            CurrentPage = allBots.CurrentPage;
            labelPageInfo.Text = $"第 {allBots.CurrentPage} / {allBots.TotalPages} 页";
        }

        private void dataGridView1_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            //获取选中的机器人
            if (dataGridView1.CurrentRow?.DataBoundItem is BotLogic.Bot selectedBot)
            {

                //将bot属性传递到messageBox
                MessageBox.Show($"机器人名称: {selectedBot.Account}\n机器人状态: {selectedBot.ShowStatus}");

            }
        }
        private void InitTreeViewList()
        {
            //初始化数据到treeview中
            treeviewCase.Nodes.Clear();
            var groupCases = BotActionManager.Instance.BindingList.AllActionList;
            foreach (var action in groupCases)
            {
                if (action.Key == ActionConstants.GMCmd)
                {
                    continue;
                }
                var groupNode = new TreeNode(action.Key);
                foreach (var actionName in action.Value)
                {
                    groupNode.Nodes.Add(new TreeNode(actionName));
                }
                treeviewCase.Nodes.Add(groupNode);
            }
        }
        private void BindCaseList()
        {
            //自定义的行为组列表
            cbEditeGroup.Items.Clear();
            cbEditeGroup.DataSource = BotActionManager.Instance.BindingList.AutoDefineGroupList;
            cbAddGroup.Items.Clear();
            cbAddGroup.DataSource = BotActionManager.Instance.BindingList.AllGroupList;
            cbEditeGroup.SelectedIndexChanged += CbEditeGroup_SelectedIndexChanged;
            //编辑的下拉表
            cbEditeCase.SelectedIndexChanged += CbEditeCase_SelectedIndexChanged;

        }

        private void CbEditeCase_SelectedIndexChanged(object? sender, EventArgs e)
        {
            //赋值到textbox
            var action = cbEditeCase.SelectedItem as string;
            //根据action获取subaction
            if (action != null)
            {
                var subActions = BotActionManager.Instance.GetSubActions(action);
                listboxCase.Items.Clear();
                listboxCase.Items.AddRange(subActions.ToArray());
            }
        }

        private void CbEditeGroup_SelectedIndexChanged(object? sender, EventArgs e)
        {
            var group = cbEditeGroup.SelectedItem as string;
            if (group != null)
            {
                cbEditeCase.DataSource = BotActionManager.Instance.BindingList.GetAutoDefineActions(group);
            }
        }

        private void listboxCase_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.Text))
            {
                // 你可以通过 e.AllowedEffect 判断是 Copy 还是 Move
                if ((e.AllowedEffect & DragDropEffects.Move) == DragDropEffects.Move)
                    e.Effect = DragDropEffects.Move; // listbox 内部拖动
                else
                    e.Effect = DragDropEffects.Copy; // treeview 拖动
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void listboxCase_DragDrop(object sender, DragEventArgs e)
        {
            dragOverIndex = -1;
            listboxCase.Invalidate();

            string? actionName = e.Data?.GetData(DataFormats.Text) as string;
            if (!string.IsNullOrEmpty(actionName))
            {
                Point point = listboxCase.PointToClient(new Point(e.X, e.Y));
                int index = listboxCase.IndexFromPoint(point);
                if (index < 0) index = listboxCase.Items.Count; // 鼠标在空白区则插入到末尾

                if (e.Effect == DragDropEffects.Copy)
                {
                    var subActions = BotActionManager.Instance.GetSubActions(actionName);
                    if (subActions?.Count > 0)
                    {
                        // 将子行为插入到当前位置
                        for (int i = 0; i < subActions.Count; i++)
                        {
                            listboxCase.Items.Insert(index + i, subActions[i]);
                        }
                    }
                    else
                    {
                        // 来自 treeViewCase，插入到当前位置
                        listboxCase.Items.Insert(index, actionName);
                    }
                }
                else if (e.Effect == DragDropEffects.Move)
                {
                    // listBoxCase 内部拖动排序
                    int oldIndex = listboxCase.Items.IndexOf(actionName);
                    if (oldIndex >= 0)
                    {
                        listboxCase.Items.RemoveAt(oldIndex);
                        // 如果移除后插入点在原位置之后，需要修正索引
                        if (index > oldIndex) index--;
                    }
                    listboxCase.Items.Insert(index, actionName);
                    listboxCase.SelectedIndex = index;
                }
            }
        }

        private void treeviewCase_ItemDrag(object sender, ItemDragEventArgs e)
        {
            if (e.Item is TreeNode node && node.Level == 1) // 只允许叶子节点（用例）拖拽
            {
                treeviewCase.DoDragDrop(node.Text, DragDropEffects.Copy);
            }
        }
        private int dragIndex = -1;
        private Point dragStartPoint;
        private void listboxCase_MouseDown(object sender, MouseEventArgs e)
        {
            dragIndex = listboxCase.IndexFromPoint(e.X, e.Y);
            dragStartPoint = e.Location;
        }


        private void listboxCase_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && dragIndex >= 0 && dragIndex < listboxCase.Items.Count)
            {
                // 判断鼠标移动距离，避免误触
                if (Math.Abs(e.X - dragStartPoint.X) > SystemInformation.DragSize.Width / 2 ||
                    Math.Abs(e.Y - dragStartPoint.Y) > SystemInformation.DragSize.Height / 2)
                {
                    listboxCase.DoDragDrop(listboxCase.Items[dragIndex].ToString(), DragDropEffects.Move);
                }
            }
        }
        private void listboxCase_DragLeave(object sender, EventArgs e)
        {
            if (dragIndex >= 0 && dragIndex < listboxCase.Items.Count)
            {
                // 可根据需要弹窗确认
                listboxCase.Items.RemoveAt(dragIndex);
                dragIndex = -1;
            }
            dragOverIndex = -1;
            listboxCase.Invalidate();
        }
        private int dragOverIndex = -1;
        private void listboxCase_DragOver(object sender, DragEventArgs e)
        {
            Point point = listboxCase.PointToClient(new Point(e.X, e.Y));
            int index = listboxCase.IndexFromPoint(point);
            if (index != dragOverIndex)
            {
                dragOverIndex = index;
                listboxCase.Invalidate();
            }
            e.Effect = e.AllowedEffect;

        }

        private void listboxCase_DrawItem(object sender, System.Windows.Forms.DrawItemEventArgs e)
        {

            e.DrawBackground();
            if (e.Index >= 0 && e.Index < listboxCase.Items.Count)
            {
                string text = listboxCase.Items[e.Index].ToString();
                using (Brush brush = new SolidBrush(e.ForeColor))
                {
                    e.Graphics.DrawString(text, e.Font, brush, e.Bounds);
                }
            }
            // 画插入线
            if (e.Index == dragOverIndex && (e.State & DrawItemState.Selected) == 0)
            {
                e.Graphics.FillRectangle(Brushes.Blue, e.Bounds.X, e.Bounds.Y, e.Bounds.Width, 2);
            }
            e.DrawFocusRectangle();
        }
        private List<string> addCaseList = new List<string>();
        private List<string> editCaseList = new List<string>();

        private void SaveCurrentListBox(List<string> target)
        {
            target.Clear();
            foreach (var item in listboxCase.Items)
            {
                var str = item?.ToString();
                if (!string.IsNullOrEmpty(str))
                {
                    target.Add(str);
                }
            }
        }

        private void LoadListBox(List<string> source)
        {
            listboxCase.Items.Clear();
            foreach (var item in source)
                listboxCase.Items.Add(item);
        }
        private void rbAddCase_CheckedChanged(object sender, EventArgs e)
        {
            if (rbAddCase.Checked)
            {
                // 保存编辑用例的内容
                SaveCurrentListBox(editCaseList);
                // 加载自定义用例内容
                LoadListBox(addCaseList);
                panelAddCase.Visible = true;
                panelEditeCase.Visible = false;
            }
        }

        private void rbEditCase_CheckedChanged(object sender, EventArgs e)
        {
            if (rbEditCase.Checked)
            {
                // 保存自定义用例的内容
                SaveCurrentListBox(addCaseList);
                // 加载编辑用例内容
                LoadListBox(editCaseList);
                panelAddCase.Visible = false;
                panelEditeCase.Visible = true;
                //手动触发一下
                CbEditeGroup_SelectedIndexChanged(cbEditeGroup, EventArgs.Empty);
                CbEditeCase_SelectedIndexChanged(cbEditeCase, EventArgs.Empty);
            }
        }

        private void btnClearAdd_Click(object sender, EventArgs e)
        {
            listboxCase.Items.Clear();
            addCaseList.Clear();
        }

        private void btnAddCase_Click(object sender, EventArgs e)
        {
            //获取新增用例的内容
            string newCaseName = tbAddCase.Text.Trim();
            string groupName = cbAddGroup.Text.Trim();
            //这个名字不能重复
            if (string.IsNullOrEmpty(newCaseName))
            {
                MessageBox.Show("用例名称不能为空");
                return;
            }
            if (BotActionManager.Instance.ContainActionName(newCaseName))
            {
                MessageBox.Show("用例名称已存在");
                return;
            }
            BotActionManager.Instance.AddAutoDefineActionList(groupName, newCaseName, listboxCase.Items.Cast<string>().ToList());
            listboxCase.Items.Clear();
            tbAddCase.Clear();

            MessageBox.Show($"用例 {newCaseName} 添加成功");

        }

        private void btnSaveCase_Click(object sender, EventArgs e)
        {
            var groupName = cbEditeGroup.Text.Trim();
            var actionName = cbEditeCase.Text.Trim();
            if (groupName == "" || actionName == "")
            {
                MessageBox.Show("请选择分组名称和用例名称");
                return;
            }
            BotActionManager.Instance.AddAutoDefineActionList(groupName, actionName, listboxCase.Items.Cast<string>().ToList());
            //treeviewCase刷新
            InitTreeViewList();
            MessageBox.Show($"用例 {actionName} 添加成功");
        }

        private void btnDelEdite_Click(object sender, EventArgs e)
        {
            var groupName = cbEditeGroup.Text.Trim();
            var actionName = cbEditeCase.Text.Trim();
            if (groupName == "" || actionName == "")
            {
                MessageBox.Show("请选择分组名称和用例名称");
                return;
            }
            BotActionManager.Instance.DelAutoDefineActionList(groupName, actionName);
            //treeviewCase刷新
            InitTreeViewList();
            MessageBox.Show($"用例 {actionName} 删除成功");
        }

        private void btnAddBotGroup_Click(object sender, EventArgs e)
        {

            addBotGroup();
            if (botsGroupNum >= 5)
            {
                btnAddBotGroup.Enabled = false;
            }
        }
        private void addBotGroup()
        {
            botsGroupNum++;
            var leftPanel = new BotsLeftPannel($"机器人组 {botsGroupNum}");
            leftPanel.Dock = DockStyle.Fill;
            var item = new CollapseItem();
            item.Text = $"机器人组 {botsGroupNum}";

            item.Size = new Size(269, 500);
            item.AutoScroll = true;
            item.Controls.Add(leftPanel);
            // 绑定事件：当leftPanel的GroupNameChanged事件触发时，修改item.Text
            leftPanel.GroupItemNameChanged += (s, newName) =>
            {
                item.Text = $"{item.Text} ( {newName} ) ";
            };
            collapse1.Items.Add(item);

            item.Expand = true;
            collapse1_ExpandChanged(item, new CollapseExpandEventArgs(item, true, new Rectangle(), new Rectangle()));
        }

        private void collapse1_ExpandChanged(object sender, CollapseExpandEventArgs e)
        {

            bool isExpanded = e.Expand;
            if (isExpanded)
            {
                if (currentPannel != null)
                {
                    this.currentPannel = null;
                    this.BindData();
                }
                AntdUI.CollapseItem item = e.Value;
                if (item.Controls.Count > 0 && item.Controls[0] is BotsLeftPannel botsPanel)
                {
                    this.SuspendLayout();
                    try
                    {
                        this.currentPannel = botsPanel;
                        this.BindData();
                        // 更新协议测试面板
                        protocolTestPanel.SetBotsManager(currentPannel.BotsManager);
                        playerDataPanel.SetBotsManager(currentPannel.BotsManager);
                    }
                    finally
                    {
                        this.ResumeLayout();
                    }
                }
            }
        }
    }
}
