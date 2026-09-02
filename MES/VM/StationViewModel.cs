using Global;
using MES.Comm;
using MES.Manager;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PropertyChanged;
using Settings;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;

namespace MES.VM
{
    [AddINotifyPropertyChangedInterface]
    public class StationViewModel : ProductChangeBase
    {
        public string basePath = AppDomain.CurrentDomain.BaseDirectory;

        public StationViewModel()
        {
            try
            {
                StationList = new ObservableCollection<NumberGroup>(SetHelper.StationNumber.numberGroups);
            }
            catch (Exception ex)
            {
                Constant.ListPLCMessage.ShowInfoQueue(ex.ToString(), false, "ex");
            }
        }


        public override void GetParams(ProductType product)
        {
            stationNumberModel = SetHelper.LoadConfig<StationNumber>(SetHelper.stationNumber, product);
            StationList = stationNumberModel.numberGroups;
        }
        public int Number { get; set; }
        public string Name { get; set; }
        public NumberGroup SelectUser { get; set; } = new NumberGroup();

        public ObservableCollection<NumberGroup> StationList { get; set; } = new ObservableCollection<NumberGroup>();
        public StationNumber stationNumberModel { get; set; } = new StationNumber();

        //public ICommand PasswordChangeCommand => new RelayCommand<PasswordBox>((p) =>
        //{
        //    Number = p.Password;

        //});

        public ICommand SelectionChange => new RelayCommand(() =>
        {
            try
            {
                if (SelectUser != null)
                {
                    Name = SelectUser.Name;
                    Number = SelectUser.Number;
                }
            }
            catch (Exception ex)
            {
                Constant.ListPLCMessage.ShowInfoQueue(ex.ToString(), false, "ex");
            }
        });


        public ICommand AddCommand => new RelayCommand(() =>
        {
            try
            {
                if (SetHelper.IsAdmin)
                {
                    if (StationList.Any(x => x.Name == Name))
                    {
                        MessageBox.Show($"工位{Name}已存在");
                        return;
                    }
                    StationList.Add(new NumberGroup() { Name = Name, Number = Number });

                    // 调用 Utils 类，保持 ViewModel 代码整洁
                    string productType = SetHelper.NowProduct?.ProductName;
                    Utils.AddStationConfig(basePath, productType, Number, Name);

                    SaveSys(StationList);
                }
                else
                {
                    MessageBox.Show("权限不足");
                }
            }
            catch (Exception ex)
            {
                Constant.ListPLCMessage.ShowInfoQueue(ex.ToString(), false, "ex");
            }
        });

        public ICommand EditCommand => new RelayCommand<NumberGroup>((user) =>
        {
            try
            {
                if (SetHelper.IsAdmin)
                {
                    // 记录修改前的 Number 和 Name
                    int oldNumber = user.Number;
                    string oldName = user.Name;

                    user.Number = Number;
                    user.Name = Name;
                    StationList = StationList; // 触发UI更新

                    // 同步修改 API 和 SYS json配置文件
                    string productType = SetHelper.NowProduct?.ProductName;
                    Utils.EditStationConfig(basePath, productType, oldNumber, oldName, Number, Name);

                    SaveSys(StationList);
                }
                else
                {
                    MessageBox.Show("权限不足");
                }
            }
            catch (Exception ex)
            {
                Constant.ListPLCMessage.ShowInfoQueue(ex.ToString(), false, "ex");
            }
        });

        public ICommand DeleteCommand => new RelayCommand<NumberGroup>((user) =>
        {
            try
            {
                if (SetHelper.IsAdmin)
                {
                    // 记录删除前的 Number 和 Name
                    int oldNumber = user.Number;
                    string oldName = user.Name;

                    StationList.Remove(user);

                    // 同步删除 API 和 SYS json配置文件中对应的项
                    string productType = SetHelper.NowProduct?.ProductName;
                    Utils.DeleteStationConfig(basePath, productType, oldNumber, oldName);

                    SaveSys(StationList);
                }
                else
                {
                    MessageBox.Show("权限不足");
                }
            }
            catch (Exception ex)
            {
                Constant.ListPLCMessage.ShowInfoQueue(ex.ToString(), false, "ex");
            }

        });

        private void SaveSys(ObservableCollection<NumberGroup> GlueOnLineList)
        {
            StationNumber model = new StationNumber();
            model.numberGroups = GlueOnLineList;
            //string materialjson = JSON.ToJsonFormat(model);
            //File.WriteAllText(SetHelper.stationNumberPath, materialjson);
            SetHelper.SaveConfig(model, SetHelper.stationNumber, ProductType);
            SetHelper.StationNumber.numberGroups = GlueOnLineList;

        }
    }
}
