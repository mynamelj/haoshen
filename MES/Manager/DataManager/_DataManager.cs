using Global;
using Hal;
using Mes.Request;
using Mes.Response;
using MES.Comm;
using MES.View;
using MES.VM;
using Newtonsoft.Json;
using S7.Net.Types;
using Settings;
using System.Collections;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using static MES.Extension;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;
using DateTime = System.DateTime;

namespace MES.Manager
{
    public delegate void RecItemDelegate(MesInfo data);

    public delegate void ChangeParamsDelegate(ProductType product);

    public delegate void MaterialOffline(string code);

    public partial class DataManager
    {
        public ChangeParamsDelegate ChangeParamsAction;
        public MaterialOffline MaterialOfflineAction;

        public event RecItemDelegate RecItemEvent;

        /// <summary>
        /// 是否首次启动
        /// </summary>
        private bool isFirstStart { get; set; } = true;

        /// <summary>
        /// 确认框
        /// </summary>
        private PopupWindow popupWindow { get; set; }

        /// <summary>
        /// 扫码进站弹窗，目前OP1010工位使用，其他工位如果需要扫码进站也可以使用这个弹窗，所以就放在DataManager里了
        /// </summary>
        public static OP1010View op1010View { get; set; }

        /// <summary>
        /// 是否打开扫码进站弹窗
        /// </summary>
        public static bool IsOP1010ViewOpen { get; set; }

        /// <summary>
        /// 扫码是否成功
        /// </summary>
        public static bool[] ScanSuccess { get; set; }

        /// <summary>
        /// 进站状态，1=OK 2=NG 3=NG+"空载具" 4=OK+"返修件"
        /// </summary>
        private bool CheckInStatus { get; set; } = false;

        // 定义一个静态锁对象（确保全局唯一）
        private static readonly object _plcLock = new object();

        public DataManager()
        {
            SetHelper.siemens.OnDataChange += Siemens_OnDataChange;
            GetStatusInfo();
            PictureUploadAsync();
        }

        public bool InitialzePLC()
        {
            bool plcResult = SetHelper.siemens.InitailzePLC(SetHelper.PLCSetting.IPAddress, SetHelper.PLCSetting.ListGroup);
            status = new int[SetHelper.StationNumber.numberGroups.Count];
            ScanSuccess = new bool[SetHelper.StationNumber.numberGroups.Count];
            //UploadStatusStart();
            //UploadAlarms();
            DeleteLocalPicture();
            DeleteLocalLog();
            DeleteLocalMesLog();
            if (isFirstStart)
            {
                GetGlueShortage();
                isFirstStart = false;
            }

            return plcResult;
        }

        /// <summary>
        /// 信号回调
        /// </summary>
        /// <param name="TagName"></param>
        /// <param name="Address"></param>
        /// <param name="Bit"></param>
        /// <param name="TagValue"></param>
        public async void Siemens_OnDataChange(string TagName, int Address, int Bit, object TagValue)
        {



            if (!TagName.Contains("心跳") && !TagName.Contains("设备运行状态") && Address > 0)
            {
                Constant.ListPLCMessage.ShowInfoQueue($"{TagName}-{Address}.{Bit}-{TagValue}");
            }
            if (!TagName.Contains("心跳") && Address < 0)
            {
                Constant.ListPLCMessage.ShowInfoQueue($"手动触发 {TagName} {TagValue}");//模拟触发
            }
            if (!TagName.Contains("心跳") && Address == 0)
            {
                Constant.ListPLCMessage.ShowInfoQueue($"扫码触发 {TagName} {TagValue}");//目前OP1010使用
            }

            #region 获取tag信息

            PLCTagItem item = TagName.String2PLCTagItem();
            Match match = Regex.Match(TagName, @"(\d+)$");
            //默认是1
            string Number = "1";
            if (match.Success)
            {
                Number = match.Value;
            }

            Thread.Sleep(100);
            string ItemName = "";
            if (TagName.LastIndexOf('_') > 0)
            {
                ItemName = TagName.Remove(TagName.LastIndexOf('_'));
            }
            else
            {
                ItemName = TagName;
            }

            #endregion 获取tag信息

            //获取当前工位。PLC配置和工位配置数量不一致时，忽略无效信号，避免回调线程索引越界。
            int index = Convert.ToInt32(Number) - 1;
            var numberGroups = SetHelper.StationNumber?.numberGroups;
            if (numberGroups == null || index < 0 || index >= numberGroups.Count)
            {
                int stationCount = numberGroups?.Count ?? 0;
                Constant.ListPLCMessage.ShowInfoQueue($"PLC标签[{TagName}]对应工位序号{Number}无效，当前已加载{stationCount}个工位，该信号已忽略");
                return;
            }
            string stationName = numberGroups[index].Name;
            SetHelper.NowScanStation = stationName;
            switch (ItemName)
            {
                case "心跳":
                    //心跳一个工控机只留一个
                    if (Number == "1")
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"心跳_{Number}", (bool)TagValue);
                        if ((bool)TagValue)
                        {
                            MessageViewModel.PlcHeartStatic = "★☆★☆★☆";
                        }
                        else
                        {
                            MessageViewModel.PlcHeartStatic = "☆★☆★☆★";
                        }
                    }
                    break;

                #region 设备部分

                case "设备运行状态":
                    await StatusUpLoad(Number, Convert.ToInt32(TagValue));
                    break;

                case "设备报警启动":
                    if ((short)TagValue == 1)
                    {
                        AlarmUpload(Number);
                    }
                    break;

                case "OEE上报启动":
                    if ((bool)TagValue)
                    {
                        OEEDataCollection(Number);
                    }
                    break;

                case "设定参数上报启动":
                    if ((bool)TagValue)
                    {
                        UploadGetParam(Number);
                    }
                    break;

                #endregion 设备部分

                #region 换型

                case "获取换型功能启动":
                    if (TagValue.ToString() == "10")
                    {
                        GetProductFromMES(Number);

                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"获取换型功能结果_{Number}", 0);
                    }
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"获取换型功能结果_{Number}", (short)TagValue);
                    break; ;

                //case "产品型号切换":
                //    if (TagValue.Obj2Int() != 0)
                //    {
                // ChangeProductType(TagValue.Obj2Int(), Number.Obj2Int());
                //    }
                //    break;
                //case "获取换型功能启动":
                //    if (TagValue.ToString() == "10")
                //    {
                //        // FeedingCheck(Number, "", "检查材料合法性结果", 1, 2, "MES传递SN", "扫描材料码", "机型");
                //    }
                //    //复位
                //    if (TagValue.ToString() == "3")
                //    {
                //        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"获取换型功能结果_{Number}", 0);
                //    }
                //    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"检查材料合法性完成_{Number}", (short)TagValue);
                //    break;

                #endregion 换型

                #region 产品进站

                case "检查材料合法性启动":
                    if (TagValue.ToString() == "10")
                    {
                        FeedingCheck(Number, "", "检查材料合法性结果", 1, 2, "MES传递SN", "扫描材料码");
                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"检查材料合法性结果_{Number}", 0);
                    }
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"检查材料合法性完成_{Number}", (short)TagValue);
                    break;

                case "核对载具码启动":
                    if ((bool)TagValue)
                    {
                        CarrierCheck(Number);
                    }
                    break;
                //2026/5/23 新增工装扫码
                case "工装扫码启动":
                    if (TagValue.ToString() == "10")
                    {
                        if (CarrierCheck(Number, "工装SN", "产品进站结果"))
                        {
                            SNCarrierBind(EnumBindType.Bind, Number, "工装SN", "产品SN", "产品进站结果");
                        }
                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"工装扫码结果_{Number}", 0);
                    }
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"工装扫码启动_{Number}", (short)TagValue);
                    break;

                //2026/9/12 新增NG_10下线申请启动(NG_10专用)
                case "NG下线申请启动":
                  
                    if (TagValue.ToString() == "10")
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} NG下线申请启动，使用NGOut_10/Stator-01-NGI-10");
                        ProductCheckIn(Number, "载具码", "", "NG下线申请结果", forceNgOut10: true);
                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"NG下线申请结果_{Number}", 0);
                    }
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"NG下线申请完成_{Number}", (short)TagValue);
                    break;


                //2026/5/23 新增流向
                case "流向申请启动":
                    //try
                    //{
                    //    string flowRequestValue = TagValue?.ToString() ?? "null";
                    //    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 收到流向申请启动_{Number}={flowRequestValue}");

                    //    // 1. 业务逻辑（耗时操作）放在锁的外面
                    //    if (flowRequestValue == "10")
                    //    {
                    //        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 开始执行流向申请 MES 调用");
                    //        ProductCheckIn(Number, "载具码", "", "流向申请完成");
                    //        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 流向申请 MES 调用结束");
                    //    }

                    //    // 2. 只有真正与 PLC 通讯的部分才加锁
                    //    lock (_plcLock)
                    //    {
                    //        if (flowRequestValue == "3")
                    //        {
                    //            bool resetCompleted = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"流向申请完成_{Number}", 0);
                    //            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 流向申请完成_{Number}写0{(resetCompleted ? "成功" : "失败")}");
                    //        }

                    //        short flowResult = Convert.ToInt16(TagValue);
                    //        bool writeResult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"流向申请结果_{Number}", flowResult);
                    //        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 流向申请结果_{Number}写{flowResult}{(writeResult ? "成功" : "失败")}");
                    //    }
                    //}
                    //catch (Exception ex)
                    //{
                    //    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 处理流向申请启动_{Number}={TagValue}异常：{ex}");
                    //}
                    if (TagValue.ToString() == "10")
                    {
                        ProductCheckIn(Number, "载具码", "", "流向申请完成");
                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"流向申请完成_{Number}", 0);
                    }
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"流向申请结果_{Number}", (short)TagValue);
                    break;
                case "滴漆流向申请启动":
                    if (TagValue.ToString() == "10")
                    {
                        ProductCheckIn(Number, "流向载具码", "", "滴漆流向申请完成");
                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        bool TFresult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"滴漆流向申请完成_{Number}", 0);
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 滴漆流向申请完成_{Number}为0{(TFresult ? "成功" : "失败")}");
                    }
                    bool TFresult1 = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"滴漆流向申请结果_{Number}", (short)TagValue);
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 滴漆流向申请结果_{Number}为{(short)TagValue}{(TFresult1 ? "成功" : "失败")}");
                    break;
                case "线杯转运托盘验证":
                    if (TagValue.ToString() == "10")
                    {
                        if (FeedingCheck(Number, "", "线杯转运托盘验证结果", 1, 2, "MES传递SN", "", "", "线成型载具码"))
                        {
                            // LinkCompStart(Number, "产品SN", "扫描材料码结果", true);
                        }
                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"线杯转运托盘验证结果_{Number}", 0);
                    }
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"线杯转运托盘验证完成_{Number}", (short)TagValue);
                    break;
                case "产品进站启动":
                    if (TagValue.ToString() == "10")
                    {
                        //OP1010工位PLC给进站信号触发弹窗提示扫码
                        //Address != 0 扫码触发

                        #region MES扫描枪 扫描分总成

                        if (stationName.Equals("Bind_SubFix", StringComparison.OrdinalIgnoreCase))
                        {
                            bool parentCarrierChecked = CarrierCheck(Number, "载具码", "核对载具码结果");
                            if (parentCarrierChecked && BindSubFixCarrier(Number, ""))
                            {
                                bool productResult = SetHelper.siemens.WriteItem(
                                    PLCGroupName.WriteGroup,
                                    $"产品进站结果_{Number}",
                                    1);
                                Constant.ListPLCMessage.ShowInfoQueue(
                                    $"{stationName} 子母托盘绑定成功，产品进站结果_{Number}写1{(productResult ? "成功" : "失败")}");
                                if (productResult)
                                {
                                    int resultIndex = Convert.ToInt32(Number) - 1;
                                    SetHelper.resultModel[resultIndex].Result1 = "OK";
                                }
                            }
                        }
                        else if ((stationName.ToUpper().Contains("OPXXXX")) && Address != 0) //0为扫码触发
                        {
                            await System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
                            {
                                if (IsOP1010ViewOpen)
                                {
                                    op1010View.Close();
                                }

                                op1010View = new OP1010View("等待扫描SN码进站", $"{stationName}工位请扫码进站");
                                op1010View.Show();
                                IsOP1010ViewOpen = true;
                            });
                        }

                        #endregion MES扫描枪 扫描分总成

                        #region 铁芯上线

                        else if (stationName == "OP1010Input") //铁芯上线
                        {
                            if (CarrierCheck(Number, "载具码", "核对载具码结果", "MES机型信息"))
                            {
                                //6.3
                                //ProductCheckIn(Number, "载具码", "产品SN", "产品进站结果");
                            }
                        }

                        #endregion 铁芯上线
                        #region 备用上线

                        else if (stationName == "OP1390Input") //铁芯上线
                        {
                            if (CarrierCheck(Number, "载具码", "核对载具码结果", "MES机型信息"))
                            {
                                ProductCheckIn(Number, "载具码", "产品SN", "产品进站结果");
                            }
                        }

                        #endregion 备用

                        #region 激光打码

                        else if (stationName.ToUpper().Contains("OP1030"))//激光打码
                        {
                            if (ProductCheckIn(Number, "载具码", "产品SN", "产品进站结果"))
                            {
                                SNRelease(Number, "载具码", "产品SN", "产品进站结果", "打标SN");
                            }
                        }

                        #endregion 激光打码

                        #region 定子下线

                        else if (stationName == "OP1260StatorIn")//定子下线
                        {
                            if (CarrierCheck(Number, "载具码", "产品进站结果"))
                            {
                                ProductCheckIn(Number, "载具码", "产品SN", "产品进站结果");
                            }
                        }

                        #endregion 定子下线
                        #region 定子上线
                        else if (stationName == "OP1260StatorOut")//定子上线
                        {
                            //if (CarrierCheck(Number, "载具码", "产品进站结果"))
                            //{
                            ProductCheckIn(Number, "载具码", "产品SN", "产品进站结果");
                            // }
                        }
                        #endregion 定子上线
                        #region 拆套管及涂覆固化

                        //else if (stationName.ToUpper().Contains("OP1310"))//拆套管及涂覆固化
                        //{
                        //    if (CarrierCheck(Number, "载具码", "产品进站结果"))
                        //    {
                        //        if (ProductCheckIn(Number, "载具码", "产品SN", "产品进站结果"))
                        //        {
                        //            SNCarrierBind(EnumBindType.Bind, Number, "载具码", "产品SN", "产品进站结果");
                        //        }
                        //    }
                        //}

                        #endregion 拆套管及涂覆固化

                        #region 线成型及自动插线

                        else if (stationName.ToUpper().Contains("OP1071"))//线成型及自动插线
                        {
                            ProductCheckIn(Number, "载具码", "产品SN", "产品进站结果");
                        }
                        else if (stationName.ToUpper().Contains("OP1070"))//线成型及自动插线
                        {
                            if (CarrierCheck(Number, "载具码", "产品进站结果"))
                            {
                                ProductCheckIn(Number, "载具码", "产品SN", "产品进站结果");
                            }
                        }
                        #endregion 线成型及自动插线

                        #region 合装工位
                        else if (stationName.ToUpper().Contains("OP1080"))//上报虚拟线成型SN，返回线杯虚拟SN
                        {
                            if (ProductCheckIn(Number, "载具码", "产品SN", "产品进站结果"))
                            {

                            }
                        }
                        else if (stationName.ToUpper().Contains("OP1340") || stationName.ToUpper().Contains("OP1350"))//合装工位
                        {
                            if (ProductCheckIn(Number, "载具码", "产品SN", "产品进站结果"))
                            {
                                LinkCompStart(Number, "产品SN", "扫描材料码结果");
                            }
                        }

                        #endregion 合装工位

                        #region 工装校验工位

                        else if (stationName.ToUpper().Contains("OP1110"))//工装校验工位
                        {
                            if (ProductCheckIn(Number, "载具码", "产品SN", "产品进站结果"))
                            {
                                if (CarrierCheck(Number, "工装SN", "产品进站结果"))
                                {
                                    SNCarrierBind(EnumBindType.Bind, Number, "工装SN", "产品SN", "产品进站结果");
                                }
                            }
                        }

                        #endregion 工装校验工位
                        #region 装busbar焊接工装

                        else if (stationName.ToUpper().Contains("OP1200") || stationName.ToUpper().Contains("OP1331"))//装busbar焊接工装
                        {
                            if (ProductCheckIn(Number, "载具码", "产品SN", "产品进站结果"))
                            {
                                if (CarrierCheck(Number, "工装SN", "产品进站结果"))
                                {
                                    if (SNCarrierBind(EnumBindType.Bind, Number, "工装SN", "产品SN", "产品进站结果"))
                                    {
                                        LinkCompStart(Number, "产品SN", "产品进站结果");
                                    }
                                }
                            }
                        }

                        #endregion 装busbar焊接工装

                        #region 涂覆固化

                        else if (stationName.ToUpper().Contains("OP1270") || stationName.ToUpper().Contains("OP1290") || stationName.ToUpper().Contains("OP1310") || stationName.ToUpper().Contains("OP1320"))//涂覆固化
                        {
                            if (CarrierCheck(Number, "滴漆载具码", "产品进站结果"))
                            {
                                if (ProductCheckIn(Number, "滴漆载具码", "产品SN", "产品进站结果"))
                                {
                                    SNCarrierBind(EnumBindType.Bind, Number, "滴漆载具码", "产品SN", "产品进站结果");
                                }
                            }
                        }
                        else if (stationName.ToUpper().Contains("OP1271") || stationName.ToUpper().Contains("OP1281") || stationName.ToUpper().Contains("OP1280") || stationName.ToUpper().Contains("OP1300"))
                        {
                            ProductCheckIn(Number, "", "产品SN", "产品进站结果");
                        }

                        #endregion 涂覆固化


                        else //工位正常进站
                        {


                            ProductCheckIn(Number, "载具码", "产品SN", "产品进站结果");
                        }
                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        int iNumber = Convert.ToInt32(Number) - 1;
                        if (SetHelper.StationNumber.numberGroups.Count() > iNumber)
                        {
                            #region MES扫描枪 先提示扫描分总成

                            if (stationName.ToUpper().Contains("OPXXXX"))
                            {
                                await Application.Current.Dispatcher.BeginInvoke(() =>
                                {
                                    if (IsOP1010ViewOpen)
                                    {
                                        op1010View.Close();
                                        IsOP1010ViewOpen = false;
                                    }
                                });
                            }

                            #endregion MES扫描枪 先提示扫描分总成

                            else
                            {
                                if (SetHelper.IsRestart.Length > iNumber)
                                {
                                    try
                                    {
                                        //关闭该工位弹窗，1秒后可再次触发弹窗
                                        SetHelper.IsRestart[iNumber] = true;
                                        Thread.Sleep(1000);
                                        SetHelper.IsRestart[iNumber] = false;
                                    }
                                    catch (Exception ex)
                                    {
                                    }
                                }
                            }
                        }
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"产品进站结果_{Number}", 0);
                    }
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"产品进站完成_{Number}", (short)TagValue);

                    break;

                #endregion 产品进站
                case "扫描材料码启动":
                    if (TagValue.ToString() == "10")
                    {
                        ProductCheckIn(Number, "载具码", "产品SN", "产品进站结果");
                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"扫描材料码结果_{Number}", 0);
                    }
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"检查材料合法性完成_{Number}", (short)TagValue);
                    break;
                case "精确物料校验请求":
                    if (TagValue.ToString() == "10")
                    {
                        ProductCheckIn(Number, "载具码", "产品SN", "精确物料校验结果");
                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"精确物料校验结果_{Number}", 0);

                    }
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"精确物料校验完成_{Number}", (short)TagValue);
                    break;
                #region 产品加工

                //case "扫描材料码启动":
                //    if (TagValue.ToString() == "10")
                //    {
                //        #region 手动扫描 扫描分总成

                //        if (stationName.Contains("OPXXXX"))
                //        {
                //            int iNumber = Convert.ToInt32(Number) - 1;
                //            await System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
                //            {
                //                if (IsOP1010ViewOpen)
                //                {
                //                    op1010View.Close();
                //                }
                //                SetHelper.NowScanStation = stationName;
                //                op1010View = new OP1010View("等待扫描材料码", $"{stationName}工位请扫描材料码");
                //                op1010View.Show();
                //                IsOP1010ViewOpen = true;
                //            });
                //        }

                //        #endregion 手动扫描 扫描分总成

                //        #region 手动扫描 精追码

                //        else
                //        {
                //            LinkCompStart(Number);
                //        }

                //        #endregion 手动扫描 精追码
                //    }
                //    else
                //    {
                //        #region MES扫描枪 扫描分总成

                //        if (stationName.Contains("OPXXXX"))
                //        {
                //            int iNo = Convert.ToInt32(Number) - 1;
                //            if (SetHelper.StationNumber.numberGroups.Count() > iNo)
                //            {
                //                await Application.Current.Dispatcher.BeginInvoke(() =>
                //                {
                //                    if (IsOP1010ViewOpen)
                //                    {
                //                        op1010View.Close();
                //                        IsOP1010ViewOpen = false;
                //                    }
                //                });
                //            }
                //        }

                //        #endregion MES扫描枪 扫描分总成

                //        else
                //        {
                //            int iNumber = Convert.ToInt32(Number) - 1;
                //            if (SetHelper.IsRestart.Length > iNumber)
                //            {
                //                try
                //                {
                //                    //关闭该工位弹窗，1秒后可再次触发弹窗
                //                    SetHelper.IsRestart[iNumber] = true;
                //                    Thread.Sleep(1000);
                //                    SetHelper.IsRestart[iNumber] = false;
                //                }
                //                catch (Exception ex)
                //                {
                //                }
                //            }
                //        }
                //    }
                //    break;

                case "获取重量":
                    GetWeight(Number);
                    break;

                case "打印信号发送启动":
                    if ((bool)TagValue)
                    {
                        UploadPrint(Number);
                    }
                    break;

                case "返修下线启动":
                    if (TagValue.ToString() == "10")
                    {
                        // 支持 NGInput 命名的返修工站
                        if (stationName != null && stationName.IndexOf("NGInput", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            FeedingCheck(Number, "", "检查材料合法性结果", 1, 2, "MES传递SN", "载具码");
                        }
                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"返修下线结果_{Number}", 0);
                    }
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"返修下线完成_{Number}", (short)TagValue);
                    break;
                case "返修上线申请":
                    if (TagValue.ToString() == "10")
                    {
                        ProductCheckIn(Number, "载具码", "产品SN", "返修上线结果");
                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"返修上线结果_{Number}", 0);
                    }
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"返修上线完成_{Number}", (short)TagValue);
                    break;
                case "返修上线启动":
                    if (TagValue.ToString() == "10")
                    {
                        // 支持 NGInput 命名的返修工站
                        if (stationName != null && stationName.IndexOf("NGInput", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            if (Address != 0)
                            {
                                await Application.Current.Dispatcher.BeginInvoke(() =>
                                {
                                    if (IsOP1010ViewOpen)
                                    {
                                        op1010View.Close();
                                    }

                                    op1010View = new OP1010View("等待扫描SN码进站", $"{stationName}工位请扫码进站");
                                    op1010View.Show();
                                    IsOP1010ViewOpen = true;
                                });
                            }
                            else
                            {
                                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 进站扫描到的SN码为{ScanManager.SNCode}");
                                if (FeedingCheck(Number, ScanManager.SNCode, "检查材料合法性结果", 1, 2, "MES传递SN", ""))
                                {
                                    await Application.Current.Dispatcher.BeginInvoke(() =>
                                    {
                                        if (IsOP1010ViewOpen)
                                        {
                                            op1010View.Close();
                                            IsOP1010ViewOpen = false;
                                        }
                                    });

                                    if (CarrierCheck(Number))
                                    {
                                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"返修上线完成_{Number}", short.Parse("10"));
                                    }
                                }
                            }
                        }
                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"返修上线结果_{Number}", 0);
                        await Application.Current.Dispatcher.BeginInvoke(() =>
                        {
                            if (IsOP1010ViewOpen)
                            {
                                op1010View.Close();
                                IsOP1010ViewOpen = false;
                            }
                        });
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"返修上线完成_{Number}", short.Parse("3"));
                    }

                    break;

                #endregion 产品加工

                #region 托盘解绑绑定

                case "解绑启动":
                    if ((bool)TagValue)
                    {
                        SNCarrierBind(EnumBindType.UNBIND, Number);
                    }
                    break;

                case "绑定启动":
                    if ((bool)TagValue)
                    {
                        SNCarrierBind(EnumBindType.Bind, Number);
                    }
                    break;

                #endregion 托盘解绑绑定

                #region 产品出站

                case "数据上传启动":
                    if (TagValue.ToString() == "10")
                    {
                        DataCollectoin(Number);
                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"数据上传结果_{Number}", 0);
                    }
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"数据上传完成_{Number}", (short)TagValue);
                    break;

                case "产品出站启动":
                    if (TagValue.ToString() == "10")
                    {
                        ProductCheckOut(Number);
                    }
                    //复位
                    if (TagValue.ToString() == "3")
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"产品出站结果_{Number}", 0);
                    }

                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"产品出站完成_{Number}", (short)TagValue);



  


                    break;
               

                #endregion 产品出站

                   


                case "产品下线启动":
                    break;

                default:
                    Constant.ListPLCMessage.ShowInfoQueue($"未找到PLC触发信号标签--{TagName}");
                    break;
            }
        }
    }
}
