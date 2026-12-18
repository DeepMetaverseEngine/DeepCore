using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Common.Bots
{
    public partial class BotsLoginPannel : UserControl
    {
        public Button BtnLogin => this.btnLogin;
        public TextBox TbAccount => this.txtUsername;
        public NumericUpDown TbNum => this.numCount;
        public BotsLoginPannel()
        {
            InitializeComponent();
        }
    }
}
