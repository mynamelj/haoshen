using Global;
using Hal;
using MES.Comm;
using MES.Manager;
using Mes.Response;

using Mes.Response;

using Settings;
using PropertyChanged;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Threading;
using static MES.Extension;
using Mes.Request;

namespace MES.VM
{
    [AddINotifyPropertyChangedInterface]
    public class MesMainViewModel : ProductChangeBase
    {
        public ICommand SelectionChangedCommand { get; }
        private DispatcherTimer timer;

        public MesMainViewModel()
        {
            SelectionChangedCommand = new RelayCommand<int>(OnSelectionChanged);
            stationNumber = SetHelper.StationNumber;
            foreach (var item in stationNumber.numberGroups)
            {
                SelectNumber.Add(item.Name);
            }

            mesSettingmodel = SetHelper.MesSetting;
            apiSettingmodel = SetHelper.ApiSetting;
            OnSelectionChanged(0);

            //timer = new DispatcherTimer();
            //timer.Interval = TimeSpan.FromSeconds(10);
            //timer.Tick += Timer_Tick;
            //timer.Start();
        }

        private object lockobj = new object();

        public override void GetParams(ProductType product)
        {
            ObservableCollection<string> Numbers = new ObservableCollection<string>();

            mesSettingmodel = SetHelper.LoadConfig<MesSettings>(SetHelper.mes, product);
            apiSettingmodel = SetHelper.LoadConfig<ApiSettings>(SetHelper.api, product);

            mesSetting = mesSettingmodel.ListGroup[selectNumber];
            apiSetting = apiSettingmodel.ListGroup[selectNumber];

            stationNumber = SetHelper.LoadConfig<StationNumber>(SetHelper.stationNumber, product);
            foreach (var item in stationNumber.numberGroups)
            {
                Numbers.Add(item.Name);
            }
            SelectNumber = Numbers;
            SelectId = 0;
            QrCodeQualityConfig = SetHelper.QrCodeQualityConfig;
        }

        private int selectNumber = 0;

        //private void Timer_Tick(object sender, EventArgs e)
        //{
        //    IsSimulate = false;
        //}
        private void OnSelectionChanged(int selectedItem)
        {
            if (selectedItem < 0) return;
            selectNumber = selectedItem;
            //将参数及接口参数更新为对应序号的

            apiSetting = apiSettingmodel.ListGroup.Count() > 0 ? apiSettingmodel.ListGroup[selectedItem] : new ApiSetting();

            mesSetting = mesSettingmodel.ListGroup.Count() > 0 ? mesSettingmodel.ListGroup[selectedItem] : new MesSetting();
        }

        //绑定到主页面的对象
        public MesSettings mesSettingmodel { get; set; } = new MesSettings();

        public MesSetting mesSetting { get; set; } = new MesSetting();
        public ApiSettings apiSettingmodel { get; set; } = new ApiSettings();
        public ApiSetting apiSetting { get; set; } = new ApiSetting();
        public StationNumber stationNumber { get; set; } = new StationNumber();
        public QrCodeQualityConfig QrCodeQualityConfig { get; set; } = SetHelper.QrCodeQualityConfig;

        //选择工站号
        public ObservableCollection<string> SelectNumber { get; set; } = new ObservableCollection<string>();

        public string SelectText { get; set; }
        public int SelectId { get; set; } = 0;
        public static bool IsSimulate { get; set; }
        public string ButtonText { get; set; } = "MES已开启";

        public ICommand ClickCommand => new RelayCommand(() =>
        {
            if (SetHelper.IsAdmin)
            {
                try
                {
                    //保存到Json中
                    var api = DataExtend.Clone(apiSetting);
                    apiSettingmodel.ListGroup[selectNumber] = api;
                    //string apijson = JSON.ToJsonFormat(SetHelper.ApiSetting);
                    //File.WriteAllText(SetHelper.realapipath, apijson);
                    SetHelper.SaveConfig(apiSettingmodel, SetHelper.api, ProductType);
                }
                catch
                {
                    MessageBox.Show("Apijson保存失败，请先选择要保存的工站");
                    return;
                }

                //SetHelper.StationNumber = stationNumber;
                //string stationJson=JSON.ToJsonFormat(stationNumber);
                //File.WriteAllText(SetHelper.stationNumberPath, stationJson);

                try
                {
                    mesSetting.PictureUploadedFilePath = CompletePath(mesSetting.PictureUploadedFilePath);
                    mesSetting.PictureFilePath = CompletePath(mesSetting.PictureFilePath);
                    mesSetting.MappingDiskPath = CompletePath(mesSetting.MappingDiskPath);
                    var mes = DataExtend.Clone(mesSetting);
                    mesSettingmodel.ListGroup[selectNumber] = mes;
                    //string mesjson = JSON.ToJsonFormat(SetHelper.MesSetting);
                    //File.WriteAllText(SetHelper.mespath, mesjson);
                    SetHelper.SaveConfig(mesSettingmodel, SetHelper.mes, ProductType);
                }
                catch
                {
                    MessageBox.Show("Mesjson保存失败，请先选择要保存的工站");
                    return;
                }

                try
                {
                    if (QrCodeQualityConfig != null)
                    {
                        SetHelper.SaveSys(QrCodeQualityConfig, SetHelper.qrcodequalitypath, "二维码质量等级");
                    }
                }
                catch
                {
                    MessageBox.Show("二维码质量等级配置保存失败");
                    return;
                }

                Constant.ListMesMessage.ShowInfoQueue("配置已应用");

                MessageBox.Show("保存成功,重启软件生效");
            }
            else
            {
                OnSelectionChanged(SelectId);//重新载入当前工站配置，界面上不暂存已修改内容
                MessageBox.Show("权限不足,已编辑内容无法保存");
            }

            string CompletePath(string path)
            {
                if (!path.EndsWith("\\"))
                {
                    path = path + "\\";
                }

                return path;
            }
        });

        /// <summary>
        /// 日志
        /// </summary>

        public ICommand GetFilePathCommand => new RelayCommand(() =>
        {
            FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog();
            folderBrowserDialog.Description = "请选择文件夹";
            folderBrowserDialog.ShowNewFolderButton = true;
            folderBrowserDialog.SelectedPath = "C:\\";

            if (folderBrowserDialog.ShowDialog() == DialogResult.OK)
            {
                mesSetting.PictureFilePath = folderBrowserDialog.SelectedPath;
            }
        });

        public ICommand GetMappingDiskPathCommand => new RelayCommand(() =>
        {
            FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog();
            folderBrowserDialog.Description = "请选择文件夹";
            folderBrowserDialog.ShowNewFolderButton = true;
            folderBrowserDialog.SelectedPath = "C:\\";

            if (folderBrowserDialog.ShowDialog() == DialogResult.OK)
            {
                mesSetting.MappingDiskPath = folderBrowserDialog.SelectedPath;
            }
        });

        public ICommand GetUploadedFilePathCommand => new RelayCommand(() =>
        {
            FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog();
            folderBrowserDialog.Description = "请选择文件夹";
            folderBrowserDialog.ShowNewFolderButton = true;
            folderBrowserDialog.SelectedPath = "C:\\";

            if (folderBrowserDialog.ShowDialog() == DialogResult.OK)
            {
                mesSetting.PictureUploadedFilePath = folderBrowserDialog.SelectedPath;
            }
        });

        #region mes接口测试

        public async Task SNCheckIn(string SN)
        {
            SNCheckINModel model = new SNCheckINModel()
            {
                Line = mesSetting.Line,
                MachineID = mesSetting.MachineID,
                StationID = mesSetting.StationID,
                FixSN = mesSetting.FixSN,
                Token = mesSetting.Token,
                OPID = mesSetting.OPID,
                SN = SN,
                CarrierID = SN,
            };

            (bool, string, string, string, string) reuslt = await SetHelper.mesManager.CheckIn(model, 0);
            Constant.ListMesMessage.ShowInfoQueue($"产品进站结果：{reuslt.Item1},消息：{reuslt.Item2}");
        }

        public async Task LinkComp(List<string> CompID, string SN)
        {
            List<CompList> compLists = new List<CompList>();
            foreach (var item in CompID)
            {
                compLists.Add(new CompList()
                {
                    CompID = item,
                    Qty = 1
                });
            }

            LinkCompModel model = new LinkCompModel()
            {
                Line = mesSetting.Line,
                MachineID = mesSetting.MachineID,
                StationID = mesSetting.StationID,
                OPID = mesSetting.OPID,
                SN = SN,
                CompList = compLists.ToArray(),
            };

            (bool, string) reuslt = await SetHelper.mesManager.LinkComp(model, 0);
            Constant.ListMesMessage.ShowInfoQueue($"产品LinkComp结果：{reuslt.Item1},消息：{reuslt.Item2}");
        }

        public async Task CheckOut(string SN)
        {
            List<CompList> compLists = new List<CompList>();
            compLists.Add(new CompList());

            List<DC_Info> dcInfo = new List<DC_Info>();
            dcInfo.Add(new DC_Info()
            {
                Item = "1111",
                Result = "PASS",
                Value = "23",
            });

            List<SNInfo> sNInfos = new List<SNInfo>();
            SNInfo info = new SNInfo()
            {
                CompList = compLists.ToArray(),
                DC_Info = dcInfo.ToArray(),
                Result = "PASS",
                SN = SN
            };

            SNCheckoutModel model = new SNCheckoutModel()
            {
                Line = mesSetting.Line,
                MachineID = mesSetting.MachineID,
                StationID = mesSetting.StationID,
                OPID = mesSetting.OPID,
                CarrierID = "",
                FixSN = mesSetting.FixSN,
                Mold = mesSetting.Mold,
                Token = mesSetting.Token,
                SNInfo = sNInfos.ToArray()
            };

            (bool, string, SN_InfoItem[], string) reuslt = await SetHelper.mesManager.CheckOut(model, 0);
            Constant.ListMesMessage.ShowInfoQueue($"产品出站结果：{reuslt.Item1},消息：{reuslt.Item2}");
        }

        public async Task Alarm()
        {
            EQAlarmModel model = new EQAlarmModel()
            {
                Line = mesSetting.Line,
                MachineID = mesSetting.MachineID,
                StationID = mesSetting.StationID,
                OPID = mesSetting.OPID,
                // ResetTime = DateTime.Now.ToString(),
            };

            //(bool, string) reuslt = await SetHelper.mesManager.EQAlarm(model);
            //Constant.ListMesMessage.ShowInfoQueue($"设备报警结果：{reuslt.Item1},消息：{reuslt.Item2}");
        }

        public async Task Status()
        {
            EQStatusModel model = new EQStatusModel()
            {
                Line = mesSetting.Line,
                MachineID = mesSetting.MachineID,
                StationID = mesSetting.StationID,
                OPID = mesSetting.OPID,
                FixSN = mesSetting.FixSN,
                Token = mesSetting.Token,
                STATUS = "",
            };

            //(bool, string) reuslt = await SetHelper.mesManager.EQStatus(model);
            //Constant.ListMesMessage.ShowInfoQueue($"
            //结果：{reuslt.Item1},消息：{reuslt.Item2}");
        }

        #endregion mes接口测试

        #region 接口测试 20250402增加模拟SN码功能

        //public ICommand IsMesOpenCommand => new RelayCommand(() =>
        //{
        //    if()
        //});
        public System.Windows.Media.Brush ButtonColor { get; set; }

        public ICommand Command0 => new RelayCommand(async () =>
        {
            _ = Task.Run(() =>
            {
                if (IsSimulate)
                {
                    IsSimulate = false;
                    ButtonText = "MES已开启";
                    ButtonColor = System.Windows.Media.Brushes.Green;
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, "MES屏蔽_1", false);
                }
                else
                {
                    if (SetHelper.IsAdmin)
                    {
                        IsSimulate = true;
                        ButtonText = "MES已屏蔽";
                        ButtonColor = System.Windows.Media.Brushes.Red;
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, "MES屏蔽_1", true);
                    }
                    else
                    {
                        MessageBox.Show("权限不足");
                    }
                }
            });
        });

        public ICommand Command1 => new RelayCommand(async () =>
        {
            if (IsSimulate)
            {
                _ = Task.Run(() =>
                 {
                     SetHelper.dataManager.Siemens_OnDataChange("产品进站启动" + "_" + (SelectId + 1).ToString(), -1, 0, true);//模拟触发
                     MessageBox.Show(SelectText + "产品进站启动" + "_" + (SelectId + 1).ToString() + "\r\n" + "模拟触发成功");
                 });
            }
        });

        public ICommand Command8 => new RelayCommand(async () =>
        {
            if (IsSimulate)
            {
                _ = Task.Run(() =>
                {
                    SetHelper.dataManager.Siemens_OnDataChange("扫描材料码启动" + "_" + (SelectId + 1).ToString(), -1, 0, true);//模拟触发
                    MessageBox.Show(SelectText + "扫描材料码启动" + "_" + (SelectId + 1).ToString() + "\r\n" + "模拟触发成功");
                });
            }
        });

        public ICommand Command2 => new RelayCommand(async () =>
        {
            if (IsSimulate)
            {
                _ = Task.Run(() =>
                {
                    SetHelper.dataManager.Siemens_OnDataChange("产品出站启动" + "_" + (SelectId + 1).ToString(), -1, 0, true);//模拟触发
                    MessageBox.Show(SelectText + "产品出站启动" + "_" + (SelectId + 1).ToString() + "\r\n" + "模拟触发成功");
                });
            }
        });

        public ICommand Command3 => new RelayCommand(async () =>
        {
            if (IsSimulate)
            {
                _ = Task.Run(() =>
                  {
                      SetHelper.dataManager.Siemens_OnDataChange("扫描材料码启动" + "_" + (SelectId + 1).ToString(), -1, 0, true);//模拟触发
                      MessageBox.Show(SelectText + "扫描材料码启动" + "_" + (SelectId + 1).ToString() + "\r\n" + "模拟触发成功");
                  });
            }
        });

        public ICommand Command4 => new RelayCommand(async () =>
        {
            if (IsSimulate)
            {
                _ = Task.Run(() =>
                {
                    SetHelper.dataManager.Siemens_OnDataChange("扫描材料码启动" + "_" + (SelectId + 1).ToString(), -1, 0, false);//模拟触发
                    MessageBox.Show(SelectText + "扫描材料码关闭" + "_" + (SelectId + 1).ToString() + "\r\n" + "模拟触发成功");
                });
            }
        });

        public ICommand Command5 => new RelayCommand(async () =>
        {
            if (IsSimulate)
            {
                _ = Task.Run(() =>
                {
                    SetHelper.dataManager.Siemens_OnDataChange("核对载具码启动" + "_" + (SelectId + 1).ToString(), -1, 0, true);//模拟触发
                    MessageBox.Show(SelectText + "核对载具码启动" + "_" + (SelectId + 1).ToString() + "\r\n" + "模拟触发成功");
                });
            }
        });

        public ICommand Command6 => new RelayCommand(async () =>
        {
            if (IsSimulate)
            {
                _ = Task.Run(() =>
                 {
                     SetHelper.dataManager.Siemens_OnDataChange("设定参数上报启动" + "_" + (SelectId + 1).ToString(), -1, 0, true);//模拟触发
                     MessageBox.Show(SelectText + "设定参数上报启动" + "_" + (SelectId + 1).ToString() + "\r\n" + "模拟触发成功");
                 });
            }
        });

        public ICommand Command7 => new RelayCommand(async () =>
        {
            if (IsSimulate)
            {
                _ = Task.Run(() =>
                {
                    SetHelper.dataManager.Siemens_OnDataChange("OEE上报启动" + "_" + (SelectId + 1).ToString(), -1, 0, true);//模拟触发
                    MessageBox.Show(SelectText + "OEE上报启动" + "_" + (SelectId + 1).ToString() + "\r\n" + "模拟触发成功");
                });
            }
        });

        //public ICommand Command8 => new RelayCommand(async () =>
        //{
        //    SetHelper.dataManager.Siemens_OnDataChange(PLCTagItem.产品出站启动.ToString(), 2020, true);
        //});
        public ICommand Command9 => new RelayCommand(async () =>
        {
            SetHelper.dataManager.Siemens_OnDataChange("设备运行状态_1", 2020, 1, 1);//模拟触发
        });

        public ICommand Command10 => new RelayCommand(async () =>
        {
            SetHelper.dataManager.GetWeight("1");
        });

        public ICommand Command11 => new RelayCommand(async () =>
        {
            try
            {
                double time = (SetHelper.DateEnd - SetHelper.DateStart).TotalSeconds;
                object data = new object();
                List<OeeInfo> dcInfoList = new List<OeeInfo>();
                dcInfoList.Add(new OeeInfo() { Item = "Cycle_Time", Value = 100.Obj2String() });
                dcInfoList.Add(new OeeInfo() { Item = "Eq_Active_Rate", Value = "100%" });
                dcInfoList.Add(new OeeInfo() { Item = "Takt_Time", Value = 100.Obj2String() });
                dcInfoList.Add(new OeeInfo() { Item = "TossingCOLLECTION", Value = "0" });
                //(bool, string) reuslt = await SetHelper.mesManager.EQOEE(dcInfoList.GetOEEModel("CSF-E29-1-DZRT-008"));
                //Constant.ListMesMessage.ShowInfoQueue($"OEE上传结果：{reuslt.Item1},消息：{reuslt.Item2}");
            }
            catch (Exception ex)
            {
                Constant.ListMesMessage.ShowInfoQueue(ex.ToString());
            }
        });

        #endregion 接口测试 20250402增加模拟SN码功能
    }
}