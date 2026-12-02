using System.Windows;

namespace MES.View
{
    public partial class RepairChoiceWindow : Window
    {
        public RepairChoiceWindow(string msg)
        {
            InitializeComponent();
            txtMsg.Text = msg;
            btnBind.Click += BtnBind_Click;
            btnCheckIn.Click += BtnCheckIn_Click;
        }

        private void BtnCheckIn_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false; // 进站 -> 返回 false
            this.Close();
        }

        private void BtnBind_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = true; // 绑定 -> 返回 true
            this.Close();
        }
    }
}
