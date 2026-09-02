using Hal;
using MES.Manager;
using MES.ViewModel;
using Newtonsoft.Json;
using Settings;
using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net;
using System.Security.Permissions;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace PLCMonitor
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : UserControl
    {
        public MainWindow()
        {
            SetHelper.products = SetHelper.ReadSys<ObservableCollection<ProductType>>(SetHelper.productpath) ?? new ObservableCollection<ProductType>();
            SetHelper.NowProduct = SetHelper.GetProductType(1) ?? new ProductType();
            SetHelper.SetFilePath(SetHelper.NowProduct.ProductName);
            SetHelper.PLCSetting = SetHelper.ReadSys<PLCSetting>(SetHelper.plcpath, "PLC");
            InitializeComponent();
        }
    }
}