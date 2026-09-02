using MES.Comm;
using MES.Manager;
using Settings;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Xml.Linq;

namespace MES.VM
{
    public class ScanViewModel : ProductChangeBase
    {
        public ScanViewModel()
        {
            ScanSetting = new ObservableCollection<ScanSetting>(SetHelper.ScanSetting);
        }



        public override void GetParams(ProductType product)
        {
            ScanSetting = SetHelper.LoadConfig<ObservableCollection<ScanSetting>>(SetHelper.scan, product);
        }

        public ObservableCollection<ScanSetting> ScanSetting { get; set; } = new ObservableCollection<ScanSetting>();

        public ICommand SaveCommand => new RelayCommand(() =>
        {
            SetHelper.SaveConfig(ScanSetting, SetHelper.scan, ProductType);
        });

        public ICommand AddCommand => new RelayCommand(() =>
        {
            if (SetHelper.IsAdmin)
            {
                ScanSetting.Add(new ScanSetting());
            }
            else
            {
                MessageBox.Show("权限不足");
            }
        });

        public ICommand DeleteCommand => new RelayCommand<ScanSetting>((scan) =>
        {
            if (SetHelper.IsAdmin)
            {
                ScanSetting.Remove(scan);
            }
            else
            {
                MessageBox.Show("权限不足");
            }
        });
    }
}
