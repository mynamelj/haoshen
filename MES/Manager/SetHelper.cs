using Global;
using Hal;
using Mes.Request;
using Mes.Response;
using MES.Comm;
using MES.VM;
using PropertyChanged;
using S7.Net.Types;
using Settings;
using System;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using DateTime = System.DateTime;

namespace MES.Manager
{
    [AddINotifyPropertyChangedInterface]
    public static class SetHelper
    {
        public static string mainpath = Path.Combine(Environment.CurrentDirectory, "configs");
        public static string mespath = "";
        public static string apipath = "";
        public static string simapipath = "";
        public static string scanpath = "";
        public static string plcpath = "";
        public static string alarmpath = "";
        //public static string gluepath = "";
        public static string stationNumberPath = "";
        public static string opidPath = "";
        public static string openBoxCodePath = "";
        public static string lightConfigPath = "";

        public static string materialpath = Path.Combine(mainpath, "material.json");
        public static string gluepath = Path.Combine(mainpath, "glue.json");
        public static string userpath = Path.Combine(mainpath, "user.json");
        public static string productpath = Path.Combine(mainpath, "product.json");
        public static string ftppath = Path.Combine(mainpath, "ftpconfig.json");
        public static string qrcodequalitypath = Path.Combine(mainpath, "qr-code-quality_config.json");




        public static bool IsMsgWindowOpen = false;
        public static string realapipath = "";
        public static string logmainpath = Environment.CurrentDirectory + "\\log\\";

        public static MesSettings MesSetting = new MesSettings();
        public static ApiSettings ApiSetting = new ApiSettings();
        public static List<ScanSetting> ScanSetting = new List<ScanSetting>();
        public static PLCSetting PLCSetting = new PLCSetting();
        public static List<User> Users = new List<User>();
        public static StationNumber StationNumber = new StationNumber();
        public static LightConfigs LightConfig = new LightConfigs();
        public static FtpSetting FtpSetting = new FtpSetting();
        public static QrCodeQualityConfig QrCodeQualityConfig = new QrCodeQualityConfig();
        public static OPID[] Opid;

        /// <summary>
        /// 开箱匹配的码，预留8个工站，每个工站4个开箱
        /// </summary>
        public static List<List<OpenBox>> OpenBoxes;

        public static Siemens siemens = new Siemens();
        public static MesManager mesManager = new MesManager();
        public static ScanManager scanManager = new ScanManager();
        public static DataManager dataManager = new DataManager();
        public static Result[] resultModel;

        //对应2020增加扫码枪对应工站
        public static string NowScanStation = "";

        /// <summary>
        /// 报警信息
        /// </summary>
        public static List<AlarmData> alarmDatas { get; set; } = new List<AlarmData>();


        public static string CCDImagepath = "";

        public static string[] NowMaterialCode;
        public static string Password = Extension.ReadConfig("Password");
        public static string UserName = Extension.ReadConfig("UserName");
        public static string NowProductCode = "";
        public static string NowUser = "";
        //public static int MaterialCount = 0;
        public static bool[] IsOpen;
        public static bool[] IsRestart;
        private static bool isAdmin;
        public static event Action<bool> AdminChanged;
        public static bool IsAdmin
        {
            get => isAdmin;
            set
            {
                if (isAdmin == value) return;
                isAdmin = value;
                AdminChanged?.Invoke(value);
            }
        }
        public static bool IsFirstStart = true;

        public static ObservableCollection<MaterailOnOffModel> GlueOnLineList = new ObservableCollection<MaterailOnOffModel>();
        public static ObservableCollection<MaterailModel> MaterailOnLineList = new ObservableCollection<MaterailModel>();

        public static ObservableCollection<ProductType> products = new ObservableCollection<ProductType>();
        public static ProductType NowProduct = new ProductType();

        public static DateTime DateStart = new DateTime();
        public static DateTime DateEnd = new DateTime();

        public static bool StartOk = false;



        public static ProductType GetProductType(int ProductType)
        {
            ProductType productType = products.FirstOrDefault(x => x.ProductID == ProductType);
            return productType;
        }

        /// 把产品型号名称改成产品型号ID
        public static ProductType GetProductName(string ProductName)
        {
            ProductType productType = products.FirstOrDefault(x => x.ProductName == ProductName);
            return productType;
        }

        public static bool InitializedSetting(int ProductType = 1)
        {
            try
            {
                Users = ReadSys<List<User>>(userpath, "用户");
                FtpSetting = ReadSys<FtpSetting>(ftppath, "FTP");
                QrCodeQualityConfig = ReadSys<QrCodeQualityConfig>(qrcodequalitypath, "二维码质量等级");
                if (QrCodeQualityConfig == null) QrCodeQualityConfig = new QrCodeQualityConfig();
                if (QrCodeQualityConfig.GradeList == null || QrCodeQualityConfig.GradeList.Count == 0)
                {
                    QrCodeQualityConfig.GradeList = new ObservableCollection<string>() { "A", "B", "C", "D", "E", "F" };
                }
                else
                {
                    var distinctList = QrCodeQualityConfig.GradeList.Distinct().ToList();
                    if (distinctList.Count != QrCodeQualityConfig.GradeList.Count)
                    {
                        QrCodeQualityConfig.GradeList = new ObservableCollection<string>(distinctList);
                    }
                }
                if (string.IsNullOrEmpty(QrCodeQualityConfig.CurrentGrade))
                {
                    QrCodeQualityConfig.CurrentGrade = "C";
                }

                #region 根据产品型号更改配置文件路径
                products = ReadSys<ObservableCollection<ProductType>>(productpath) ?? new ObservableCollection<ProductType>();

                NowProduct = GetProductType(ProductType) ?? new ProductType();
                Constant.ListPLCMessage.ShowInfoQueue("当前产品型号" + NowProduct.ProductName);
                if (string.IsNullOrEmpty(NowProduct.ProductName))
                {
                    return false;
                }
                SetFilePath(NowProduct.ProductName);
                #endregion

                alarmDatas = ReadSys<List<AlarmData>>(alarmpath, "报警信息");

                MesSetting = ReadSys<MesSettings>(mespath, "MES");

                ApiSetting = ReadSys<ApiSettings>(apipath, "API");
                realapipath = apipath;

                StationNumber = ReadSys<StationNumber>(stationNumberPath, "工站");
                int stationCount = StationNumber?.numberGroups?.Count ?? 0;

                List<OPID> lsOpid = ReadSys<List<OPID>>(opidPath, "操作人员工号");
                if (EnsureOpidCount(ref lsOpid, stationCount))
                {
                    SaveSys(lsOpid, opidPath, "操作人员工号");
                }

                OpenBoxes = ReadSys<List<List<OpenBox>>>(openBoxCodePath, "开箱匹配码");
                if (EnsureOpenBoxCount(ref OpenBoxes, stationCount))
                {
                    SaveSys(OpenBoxes, openBoxCodePath, "开箱匹配码");
                }

                IsOpen = new bool[stationCount];
                //扫码窗口数量与工位数相同
                IsRestart = new bool[stationCount];
                NowMaterialCode = new string[stationCount];
                resultModel = new Result[stationCount];
                Opid = new OPID[stationCount];

                for (int i = 0; i < stationCount; i++)
                {
                    resultModel[i] = new Result();
                    MesSetting mesGroup = MesSetting.ListGroup.Count > i ? MesSetting.ListGroup[i] : new MesSetting();
                    resultModel[i].Line = mesGroup.Line;
                    resultModel[i].MachineID = mesGroup.MachineID;
                    resultModel[i].StationID = mesGroup.StationID;

                    if (mesGroup.ScanMaterialCount == 0 && mesGroup.IsCarryCheckStation != "1")
                    {
                        //没精追料也不是核对载具码工位
                        SetHelper.resultModel[i].LinkVis = Visibility.Collapsed;
                    }
                    else
                    {
                        SetHelper.resultModel[i].LinkVis = Visibility.Visible;
                    }
                    //优先显示LinkComp的字
                    if (mesGroup.ScanMaterialCount != 0)
                    {
                        SetHelper.resultModel[i].MiddleText = "材料Link：";
                    }
                    else if (mesGroup.IsCarryCheckStation == "1")
                    {
                        SetHelper.resultModel[i].MiddleText = "核对载具码：";
                    }
                    //resultModel[i].LinkVis = MesSetting.ListGroup[i].ScanMaterialCount == 0 ? Visibility.Collapsed : Visibility.Visible;

                    Opid[i] = new OPID();

                    Opid[i].Id = lsOpid[i] == null ? "" : lsOpid[i].Id;
                }

                GlueOnLineList = ReadSys<ObservableCollection<MaterailOnOffModel>>(gluepath, "胶水");

                MaterailOnLineList = ReadSys<ObservableCollection<MaterailModel>>(materialpath, "批追料");

                ScanSetting = ReadSys<List<ScanSetting>>(scanpath, "扫码枪");

                PLCSetting = ReadSys<PLCSetting>(plcpath, "PLC");


                bool scanResult = scanManager.InitializeScan();
                // 仅在初始化成功时显示成功信息；初始化失败不再显示任何“扫码枪初始化失败”日志，按用户要求静默处理
                if (scanResult)
                {
                    Constant.ListScanMessage.ShowInfoQueue("扫码枪初始化成功");
                }

                bool plcResult = dataManager.InitialzePLC();
                Constant.ListPLCMessage.ShowInfoQueue("PLC初始化" + (plcResult ? "成功" : "失败"));
                StartOk = true;
                return true;
            }
            catch (Exception ex)
            {
                Constant.ListMesMessage.ShowInfoQueue("软件初始化异常" + ex.ToString());
            }
            return false;

        }

        private static bool EnsureOpidCount(ref List<OPID> opids, int stationCount)
        {
            bool changed = false;
            if (opids == null)
            {
                opids = new List<OPID>();
                changed = true;
            }

            while (opids.Count < stationCount)
            {
                opids.Add(new OPID() { Id = "" });
                changed = true;
            }

            return changed;
        }

        private static bool EnsureOpenBoxCount(ref List<List<OpenBox>> openBoxes, int stationCount)
        {
            bool changed = false;
            if (openBoxes == null)
            {
                openBoxes = new List<List<OpenBox>>();
                changed = true;
            }

            while (openBoxes.Count < stationCount)
            {
                openBoxes.Add(CreateDefaultOpenBoxes());
                changed = true;
            }

            for (int i = 0; i < openBoxes.Count; i++)
            {
                if (openBoxes[i] == null)
                {
                    openBoxes[i] = CreateDefaultOpenBoxes();
                    changed = true;
                }
            }

            return changed;
        }

        private static List<OpenBox> CreateDefaultOpenBoxes()
        {
            return new List<OpenBox>
            {
                new OpenBox() { CheckCode = "" },
                new OpenBox() { CheckCode = "" },
                new OpenBox() { CheckCode = "" },
                new OpenBox() { CheckCode = "" }
            };
        }


        #region 配置相关
        public static T LoadConfig<T>(string configID, ProductType productType, string Name = "") where T : class, new()
        {
            try
            {
                string path = "";
                if (productType == null)
                {
                    path = Path.Combine(mainpath, configID);//未区分机型之前的软件配置路径
                }
                else
                {
                    SetFilePath(productType.ProductName);
                    path = Path.Combine(mainpath, productType.ProductName, configID);
                }

                T TConfig = ReadSys<T>(path, Name);

                return TConfig;
            }
            catch (Exception ex)
            {
                Constant.ListMesMessage.ShowInfoQueue(ex.ToString());
                return new T();
            }

        }

        public static void SaveConfig<T>(T config, string configID, ProductType productType, string Name = "") where T : class, new()
        {
            try
            {

                string path = "";
                if (productType == null)
                {
                    path = Path.Combine(mainpath, configID);//未区分机型之前的软件配置路径
                }
                else
                {
                    SetFilePath(productType.ProductName);
                    path = Path.Combine(mainpath, productType.ProductName, configID);
                }

                SaveSys(config, path, Name);

                Constant.ListMesMessage.ShowInfoQueue($"{Name}配置保存成功");
            }
            catch (Exception ex)
            {
                Constant.ListMesMessage.ShowInfoQueue(ex.ToString());
            }
        }




        /// <summary>
        /// 
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="path"></param>
        /// <param name="Name"></param>
        /// <param name="ProductName"></param>
        /// <returns></returns>
        public static T ReadSys<T>(string path, string Name = "") where T : class, new()
        {
            try
            {
                string json = File.ReadAllText(path);
                T strings = JSON.FromJson<T>(json);

                if (Name != "")
                {
                    if (strings == null)
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{Name}未配置");
                    }
                    else
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{Name}配置加载完成");
                    }
                }
                return strings ?? new T();

            }
            catch (Exception ex)
            {
                Constant.ListMesMessage.ShowInfoQueue(ex.ToString());
            }

            return new T();
        }


        public static void SaveSys<T>(T Model, string path, string Name = "") where T : class, new()
        {
            try
            {
                string strings = JSON.ToJsonFormat(Model);

                File.WriteAllText(path, strings);

                if (Name != "")
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{Name}配置修改完成");
                }
            }
            catch (Exception ex)
            {
                Constant.ListMesMessage.ShowInfoQueue(ex.ToString());
            }
        }

        public const string mes = "sys.json";
        public const string api = "api.json";
        public const string apisim = "apisim.json";
        public const string scan = "scan.json";
        public const string plc = "plc.json";
        public const string alarm = "alarm.json";
        //public const string glue = "glue.json";
        public const string stationNumber = "stationNumber.json";
        public const string opid = "opid.json";
        public const string openBoxCode = "openBoxCode.json";
        public const string lightConfig = "lightConfig.json";

        public static void SetFilePath(string ProductName)
        {
            if (string.IsNullOrEmpty(ProductName))
            {

            }
            #region 根据产品型号加载配置文件路径
            mespath = System.IO.Path.Combine(mainpath, ProductName, mes);
            apipath = System.IO.Path.Combine(mainpath, ProductName, api);
            simapipath = System.IO.Path.Combine(mainpath, ProductName, apisim);
            scanpath = System.IO.Path.Combine(mainpath, ProductName, scan);
            plcpath = System.IO.Path.Combine(mainpath, ProductName, plc);
            alarmpath = System.IO.Path.Combine(mainpath, ProductName, alarm);
            //gluepath = System.IO.Path.Combine(mainpath, ProductName, glue);
            stationNumberPath = System.IO.Path.Combine(mainpath, ProductName, stationNumber);
            opidPath = System.IO.Path.Combine(mainpath, ProductName, opid);
            openBoxCodePath = System.IO.Path.Combine(mainpath, ProductName, openBoxCode);
            lightConfigPath = System.IO.Path.Combine(mainpath, ProductName, lightConfig);
            List<string> pathList = new List<string>() { mespath, apipath, simapipath, scanpath, plcpath, alarmpath, materialpath, gluepath, stationNumberPath, opidPath, openBoxCodePath, lightConfigPath, productpath, userpath, ftppath, qrcodequalitypath };
            List<string> directoryList = new List<string>() { logmainpath };
            CheckDirectory(pathList, directoryList);
            #endregion
        }

        public static void CheckDirectory(List<string> pathList, List<string> directoryList)
        {
            foreach (var item in pathList)
            {
                if (!string.IsNullOrEmpty(item))
                {
                    System.IO.FileInfo fileInfo = new System.IO.FileInfo(item);
                    if (!fileInfo.Exists)
                    {
                        fileInfo.Directory.Create();
                        fileInfo.Create().Dispose();
                    }
                }
            }

            foreach (var item in directoryList)
            {
                if (!string.IsNullOrEmpty(item))
                {
                    System.IO.DirectoryInfo directoryInfo = new System.IO.DirectoryInfo(item);
                    if (!directoryInfo.Exists)
                    {
                        directoryInfo.Create();
                    }
                }
            }

        }
        #endregion


        public static void CheckDirectory()
        {
            Create(mainpath, mespath);
            Create(mainpath, alarmpath);
            Create(mainpath, plcpath);
            Create(mainpath, scanpath);
            Create(mainpath, apipath);
            Create(mainpath, simapipath);
            Create(mainpath, materialpath);
            Create(mainpath, gluepath);
            Create(mainpath, userpath);
            Create(mainpath, ftppath);
            Create(mainpath, qrcodequalitypath);
            Create(logmainpath);


            void Create(string directoryPath, string filePath = "")
            {
                if (!Directory.Exists(directoryPath))
                {
                    Directory.CreateDirectory(directoryPath);
                }
                if (filePath != "" && !File.Exists(filePath))
                {
                    FileStream fs = File.Create(filePath);
                    fs.Dispose();
                }
            }
        }

        public static DataItem GetDataItem(PLCGroupName groupName, PLCTagItem tagItem)
        {
            try
            {
                DataItem item = siemens.DicDataItems[groupName.ToString()][tagItem.ToString()];
                if (item != null)
                    return item;
            }
            catch (Exception ex)
            {
                Constant.ListPLCMessage.ShowInfoQueue(ex.ToString());
            }
            Constant.ListPLCMessage.ShowInfoQueue($"未找到标签--{groupName}--{tagItem}");
            return null;
        }

    }
}
