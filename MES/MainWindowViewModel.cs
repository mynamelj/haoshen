using Global;
using Hal;
using MES.Comm;
using MES.Manager;
using Mes.Response;
using Settings;
using MES.View;
using MES.VM;
using Newtonsoft.Json;
using Polly.Utilities;
using PropertyChanged;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Threading;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.TaskbarClock;

namespace MES
{
    [AddINotifyPropertyChangedInterface]
    public class MainWindowViewModel
    {
        public MainWindowViewModel()
        {
            Initial();
        }

        public ICommand Loaded => new RelayCommand(() =>
        {
        });

        public void Initial()
        {
            SetHelper.InitializedSetting();

            ClearUploadState();
        }

        private void ClearUploadState()
        {
            var x = Task.Run(() =>
            {
                while (true)
                {
                    if (SetHelper.IsAdmin)
                    {
                        object obj = new object();
                        bool result = SetHelper.siemens.ReadItem(PLCGroupName.WriteGroup, "操作权限_1", ref obj);
                        if (obj.ObjToBool() == false && result)
                        {
                            SetHelper.IsAdmin = false;
                            Msg = "用户未登录";
                            SetHelper.NowUser = "";
                            CheckInOrOut = false;
                        }
                    }
                    Thread.Sleep(100);
                }
            });
        }

        public WindowState WindowState { get; set; } = WindowState.Normal;
        public string Msg { get; set; } = "用户未登录";
        public static bool CheckInOrOut = false;
        private DispatcherTimer timer;

        public ICommand LoginCommand => new RelayCommand(() =>
        {
            new UserLoginView().ShowDialog();
            Msg = SetHelper.NowUser == "" ? "用户未登录" : $"当前用户：{SetHelper.NowUser}";
        });

        public ICommand QuitCommand => new RelayCommand(() =>
        {
            Constant.ListMesMessage.ShowInfoQueue($"用户{SetHelper.NowUser}已退出", false, "userLogin");

            SetHelper.IsAdmin = false;
            Msg = "用户未登录";
            SetHelper.NowUser = "";

            foreach (var item in SetHelper.StationNumber.numberGroups)
            {
                SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, "操作权限_1", false);
                SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, "操作权限_2", false);
                SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, "操作权限_3", false);
            }
            ;
            System.Windows.Forms.MessageBox.Show("用户已退出");
        });
    }
}