using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Global;
using Hal;
using MES.Comm;
using MES.Manager;
using MES.VM;
using Settings;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.StartPanel;

namespace MES.View
{
    /// <summary>
    /// UserLoginView.xaml 的交互逻辑
    /// </summary>
    public partial class UserLoginView : Window
    {
        public UserLoginView()
        {
            InitializeComponent();
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            //if (txtUserName.Text == SetHelper.UserName && txtPassword.Password == SetHelper.Password)
            //{
            //    SetHelper.IsAdmin = true;
            //    MessageBox.Show("当前为管理员用户");
            //    SetHelper.NowUser = txtUserName.Text;
            //    Constant.ListMesMessage.ShowInfoQueue($"用户{txtUserName.Text}已登录",false,"userLogin");
            //    this.Close();
            //    return;
            //}

            var user = new User()
            {
                UserName = "admin",
                Password = "123"
            };

            if (user != null)
            {
                //发送PLC信号
                //if (user.UserName == "Admin")
                //{
                SetHelper.IsAdmin = true;
                //}

                foreach (var item in SetHelper.StationNumber.numberGroups)
                {
                    var result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, "操作权限_1", true);
                    Constant.ListPLCMessage.ShowInfoQueue($"向PLC写操作权限1_{true}_{(result ? "成功" : "失败")}");
                    result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, "操作权限_2", true);
                    Constant.ListPLCMessage.ShowInfoQueue($"向PLC写操作权限2_{true}_{(result ? "成功" : "失败")}");
                    result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, "操作权限_3", true);
                    Constant.ListPLCMessage.ShowInfoQueue($"向PLC写操作权限3_{true}_{(result ? "成功" : "失败")}");
                }
                ;

                SetHelper.NowUser = txtUserName.Text;
                MessageBox.Show("登录成功");
                Constant.ListMesMessage.ShowInfoQueue($"用户{txtUserName.Text}已登录", false, "userLogin");
                this.Close();
            }
            else
            {
                MessageBox.Show("用户名或密码错误");
            }
        }
    }
}