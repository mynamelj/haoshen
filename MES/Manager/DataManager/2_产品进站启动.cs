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
using System;
using System.Collections;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using static MES.Extension;
using DateTime = System.DateTime;

namespace MES.Manager
{
    public partial class DataManager
    {
        /// <summary>
        /// 产品进站
        /// </summary>
        /// <param name="stationNumber"></param>
        /// <param name="tray_TN"></param>
        /// <param name="productSn_TN"></param>
        /// <param name="checkInResult_TN"></param>
        /// <param name="productType_TN"></param>
        /// <param name="materialResult_TN"></param>
        /// <param name="materialCheckResult_TN"></param>
        /// <returns></returns>
        public bool ProductCheckIn(string stationNumber,
            string tray_TN = "载具码", string productSn_TN = "产品SN", string checkInResult_TN = "产品进站结果",
            string productType_TN = "MES机型信息", string materialResult_TN = "扫描材料码结果", string materialCheckResult_TN = "检查材料合法性结果", string productTray_TN = "核对载具码结果", string materialSN_TN = "扫描材料码", string SN_TN = "精确物料SN",string MesRes = "Mes反馈滴漆后重量", bool forceNgOut10 = false)
        {
            bool flag = false;
            bool isFlowRequest = checkInResult_TN == "流向申请完成" || checkInResult_TN == "滴漆流向申请完成";
            int iNumber = Convert.ToInt32(stationNumber) - 1;
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;
            bool isDownLineNG = false;
            if (!forceNgOut10)
            {
                SetHelper.MesSetting.ListGroup[iNumber].StationIDNG = "stationName";
            }
            if (forceNgOut10)
            {
                SetHelper.MesSetting.ListGroup[iNumber].StationIDNG = "NGOut_10";
                SetHelper.MesSetting.ListGroup[iNumber].MachineIDNG = "Stator-01-NGI-10";
                isDownLineNG = true;
            }
            else if (stationName.ToUpper().Contains("OP1030") && string.IsNullOrEmpty(productSn_TN))
            {
                SetHelper.MesSetting.ListGroup[iNumber].StationIDNG = "NGOut_1";
                SetHelper.MesSetting.ListGroup[iNumber].MachineIDNG = "Stator-01-NGI-01";
                isDownLineNG = true;
            }
            else if (stationName.ToUpper().Contains("OP1060") && string.IsNullOrEmpty(productSn_TN))
            {
                SetHelper.MesSetting.ListGroup[iNumber].StationIDNG = "NGOut_2";
                SetHelper.MesSetting.ListGroup[iNumber].MachineIDNG = "Stator-01-NGI-02";
                isDownLineNG = true;
            }
            else if (stationName.ToUpper().Contains("OP1101") && string.IsNullOrEmpty(productSn_TN))
            {
                SetHelper.MesSetting.ListGroup[iNumber].StationIDNG = "NGOut_3";
                SetHelper.MesSetting.ListGroup[iNumber].MachineIDNG = "Stator-01-NGI-03";
                isDownLineNG = true;
            }
            else if (stationName.ToUpper().Contains("OP1170") && string.IsNullOrEmpty(productSn_TN))
            {
                SetHelper.MesSetting.ListGroup[iNumber].StationIDNG = "NGOut_4";
                SetHelper.MesSetting.ListGroup[iNumber].MachineIDNG = "Stator-01-NGI-04";
                isDownLineNG = true;
            }
            else if (stationName.ToUpper().Contains("OP1220") && string.IsNullOrEmpty(productSn_TN))
            {
                SetHelper.MesSetting.ListGroup[iNumber].StationIDNG = "NGOut_5";
                SetHelper.MesSetting.ListGroup[iNumber].MachineIDNG = "Stator-01-NGI-05";
                isDownLineNG = true;
            }
            else if (stationName.ToUpper().Contains("OP1251") && string.IsNullOrEmpty(productSn_TN))
            {
                SetHelper.MesSetting.ListGroup[iNumber].StationIDNG = "NGOut_6";
                SetHelper.MesSetting.ListGroup[iNumber].MachineIDNG = "Stator-01-NGI-06";
                isDownLineNG = true;
            }
            else if (stationName.ToUpper().Contains("OP1331") && string.IsNullOrEmpty(productSn_TN))
            {
                SetHelper.MesSetting.ListGroup[iNumber].StationIDNG = "NGOut_7";
                SetHelper.MesSetting.ListGroup[iNumber].MachineIDNG = "Stator-01-NGI-07";
                isDownLineNG = true;
            }
            else if (stationName.ToUpper().Contains("OP1381") && string.IsNullOrEmpty(productSn_TN))
            {
                SetHelper.MesSetting.ListGroup[iNumber].StationIDNG = "NGOut_8";
                SetHelper.MesSetting.ListGroup[iNumber].MachineIDNG = "Stator-01-NGI-08";
                isDownLineNG = true;
            }
            try
            {
                //手动工位增加清除登录状态的功能
                if (SetHelper.MesSetting.ListGroup[iNumber].IsMauaStation == "1")
                {
                    MainWindowViewModel.CheckInOrOut = true;
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"操作权限_1", false);
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"操作权限_2", false);
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"操作权限_3", false);
                }
                SetHelper.DateStart = DateTime.Now;
                if (!(SetHelper.MesSetting.ListGroup[iNumber].SNCodeLen > 0))
                {
                    //增加扫码进站时，不关弹窗
                    // SetHelper.IsRestart[iNumber] = true;//关闭弹窗功能
                }

                #region 读载具码+流

                object obj = new object();
                //PLC触发进站的常规工位用载具码进站
                string carryID = "";
                //直接扫码上线的工位用SN码进站
                string snCode = "";
                //PLC触发的NG上线工位SN码和载具码都需要进站上传
                string snCore = "";
                bool isNgInputStation = stationName.StartsWith("NGInput", StringComparison.OrdinalIgnoreCase);
                bool ngInputUseCarrierCheckIn = false;
                bool useBatchMaterialFeedingCheck = stationName.ToUpper().Contains("OP1280") || stationName.ToUpper().Contains("OP1300");


                #region MES扫码枪，扫描产品进站

                if (SetHelper.MesSetting.ListGroup[iNumber].SNCodeLen > 0 && !isNgInputStation)
                {
                    //精追码弹窗打开时，不触发扫码进站
                    if (SetHelper.IsOpen[iNumber] && SetHelper.MesSetting.ListGroup[iNumber].ScanMaterialCount > 0)
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} LinkComp扫码进行中,不触发扫码进站");
                        return flag;
                    }
                    //OP1010等工位直接用扫码得到的24位码来上传，PLC不需要触发
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 进站扫描到的SN码为{ScanManager.SNCode}");
                    snCode = ScanManager.SNCode;

                    #region 如果是扫码进站，先判断是否需要FeedingCheck校验这个SN码即产品条码

                    if (SetHelper.MesSetting.ListGroup[iNumber].FeedingSNCodeLen > 0 && !useBatchMaterialFeedingCheck)
                    {
                        (bool, string, string, string) response0 = SetHelper.mesManager.FeedingCheck(snCode.GetFeedingCheck(iNumber), iNumber).Result;
                        SetHelper.resultModel[iNumber].Result1 = response0.Item1 ? "OK" : "NG";
                        SetHelper.resultModel[iNumber].CheckInSN = snCode;
                        string msg0 = $"{stationName} SN码:{snCode}--FeedingcCheck结果:{response0.Item1},\r\n\r\nMES反馈的消息：{response0.Item2}\r\n\r\nMES反馈完整消息：{response0.Item3}";
                        Constant.ListMesMessage.ShowInfoQueue(msg0);
                        if (!response0.Item1)
                        {
                            Application.Current.Dispatcher.BeginInvoke(() =>
                           {
                               //MessageBox.Show("校验失败：" + msg);
                               if (SetHelper.IsMsgWindowOpen)
                               {
                                   popupWindow.Close();
                               }
                               popupWindow = new PopupWindow(msg0);
                               popupWindow.Show();
                           });
                            bool result0 = false;
                            //直接给PLC进站失败信号，重新扫码
                            if (!isFlowRequest) WriteOp1331FlowResult(stationName, stationNumber, 2, true);
                            result0 = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{stationNumber}", 2);
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {snCode}--{stationName} {checkInResult_TN}_{stationNumber}写{2}{(result0 ? "成功" : "失败")}");
                            return flag;
                        }
                    }

                    #endregion 如果是扫码进站，先判断是否需要FeedingCheck校验这个SN码即产品条码
                }

                #endregion MES扫码枪，扫描产品进站

                #region 正常PLC触发进站

                else
                {
                    if (stationName == "OP1010Input")
                    {
                        if (!string.IsNullOrEmpty(materialSN_TN))
                        {
                            if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{materialSN_TN}_{stationNumber}", ref obj))
                            {
                                snCore = obj.Obj2String();
                                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{materialSN_TN}_{stationNumber}为{snCore}");
                                (bool, string, string, string) response0 = SetHelper.mesManager.FeedingCheck(snCore.GetFeedingCheck(iNumber), iNumber).Result;
                                string msg0 = $"{stationName} 铁芯码:{snCore}--FeedingcCheck结果:{response0.Item1},\r\n\r\nMES反馈的消息：{response0.Item2}\r\n\r\nMES反馈完整消息：{response0.Item3}";
                                Constant.ListMesMessage.ShowInfoQueue(msg0);
                            }
                            else
                            {
                                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{materialSN_TN}_{stationNumber}失败");
                            }
                        }
                        else
                        {
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{materialSN_TN}_{stationNumber}为空");
                        }

                    }
                    else if (stationName == "OP1390Input")
                    {
                        Constant.ListMesMessage.ShowInfoQueue($"{stationName} 请扫描精追码...");
                        string showMsg = $"请扫铁芯码上传MES,共{1}个，当前第{1}个";
                        string mesReturn = $"请扫铁芯码上传MES,共{1}个，当前第{1}个";
                        while (!SetHelper.IsRestart[iNumber])
                        {
                            SetHelper.NowMaterialCode[iNumber] = "";
                            Thread.Sleep(100);

                            if (Application.Current != null)
                            {
                                Application.Current.Dispatcher.BeginInvoke(() =>
                                {
                                    if (!SetHelper.IsOpen[iNumber])
                                    {
                                        //重新打开，清空条码
                                        showMsg = mesReturn;
                                        SetHelper.NowMaterialCode[iNumber] = "";
                                        PopupSeqView window = new PopupSeqView(stationName, iNumber, showMsg);
                                        window.ShowActivated = true;
                                        window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                                        window.Show();
                                    }
                                });
                            }

                            if (SetHelper.NowMaterialCode[iNumber] == "")
                            {
                                continue;
                            }
                            else
                            {
                                SetHelper.IsRestart[iNumber] = true;
                            }

                        }
                        snCore = SetHelper.NowMaterialCode[iNumber].Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{materialSN_TN}_{stationNumber}为{snCore}");
                        (bool, string, string, string) response0 = SetHelper.mesManager.FeedingCheck(snCore.GetFeedingCheck(iNumber), iNumber).Result;
                        string msg0 = $"{stationName} 铁芯码:{snCore}--FeedingcCheck结果:{response0.Item1},\r\n\r\nMES反馈的消息：{response0.Item2}\r\n\r\nMES反馈完整消息：{response0.Item3}";
                        Constant.ListMesMessage.ShowInfoQueue(msg0);
                    }
                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{tray_TN}_{stationNumber}", ref obj))
                    {
                        if (tray_TN == "滴漆载具码")
                        {
                            carryID = obj.Obj2String();
                        }

                        else
                        {
                            if (stationName.ToUpper().Contains("OP1070") || stationName.ToUpper().Contains("OP1071"))
                            {
                                carryID = obj.Obj2String();
                                //int ID = obj.Obj2Int();
                                //carryID = $"XCT-QR6-1-CXTP-{ID:D3}";
                            }
                            else
                            {
                                carryID = obj.Obj2String();
                                //int ID = obj.Obj2Int();
                                //carryID = $"CSF-STA-01-MES-{ID:D3}";
                            }
                        }
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{tray_TN}_{stationNumber}为{carryID}");
                    }
                    else
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{tray_TN}_{stationNumber}失败");
                    }
                    if (!string.IsNullOrEmpty(productSn_TN))
                    {
                        if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{productSn_TN}_{stationNumber}", ref obj))
                        {
                            snCode = obj.Obj2String();
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{productSn_TN}_{stationNumber}为{snCode}");
                        }
                        else
                        {
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{productSn_TN}_{stationNumber}失败");
                        }
                    }
                    else
                    {
                        snCode = carryID;
                    }
                }

                #endregion 正常PLC触发进站

                #region 是否为NG上下线工位

                if (SetHelper.MesSetting.ListGroup[iNumber].IsNgCheckInStation == "1")
                {
                    //NG上线工位读取SN码和载具码进站
                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{productSn_TN}_{stationNumber}", ref obj))
                    {
                        snCode = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{productSn_TN}_{stationNumber}为{snCode}");
                    }
                    else
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{productSn_TN}_{stationNumber}失败");
                    }
                }

                //2026.10.8新增返修上线工站进站进行选择绑定选项
                #endregion 是否为NG上下线工位

                // 如果是 NGInput 系列返修工站，弹出选项：绑定 或 进站
                try
                {
                    if (isNgInputStation)
                    {
                    // 在 UI 线程同步弹出自定义选择窗口
                        bool bindChosen = Application.Current.Dispatcher.Invoke(() =>
                        {
                            var win = new RepairChoiceWindow($"{stationName} 为返修进站，请选择操作：");
                            var dr = win.ShowDialog();
                            // DialogResult true -> 绑定；false 或 null -> 进站
                            return dr == true;
                        });

                        if (bindChosen)
                        {
                            // 选择绑定流程：弹出扫码窗口，等待扫描SN
                            // 清空上次扫描
                            ScanManager.SNCode = "";
                            Application.Current.Dispatcher.Invoke(() =>
                            {
                                if (IsOP1010ViewOpen)
                                {
                                    op1010View.Close();
                                }
                                op1010View = new OP1010View("等待扫描SN码用于绑定", $"{stationName} 请扫码绑定产品SN");
                                op1010View.Show();
                                IsOP1010ViewOpen = true;
                            });


                            // 绑定失败后继续扫码，直到 MES 返回绑定成功
                            while (true)
                            {
                                // 等待扫描结果（没有超时）
                                while (string.IsNullOrEmpty(ScanManager.SNCode))
                                {
                                    Thread.Sleep(200);
                                }

                                string scannedSN = ScanManager.SNCode.Trim();
                                ScanManager.SNCode = "";

                                // 直接使用扫码SN调用绑定接口，避免PLC写入后立即回读为空
                                bool writeSnOk = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productSn_TN}_{stationNumber}", scannedSN);
                                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 写入扫描SN到{productSn_TN}_{stationNumber} {scannedSN},{(writeSnOk ? "成功" : "失败")}");

                                bool bindResult = SNCarrierBind(EnumBindType.Bind, stationNumber, tray_TN, productSn_TN, checkInResult_TN, scannedSN);
                                if (bindResult)
                                {
                                    Application.Current.Dispatcher.Invoke(() =>
                                    {
                                        if (IsOP1010ViewOpen && op1010View != null)
                                        {
                                            op1010View.Close();
                                            IsOP1010ViewOpen = false;
                                        }
                                    });

                                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{stationNumber}", 1);
                                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 绑定成功，写{checkInResult_TN}_{stationNumber}=1");

                                    // 绑定成功后，补齐正常进站流程返回给PLC的机型和状态信号
                                    if (!string.IsNullOrEmpty(productType_TN))
                                    {
                                        int productType = SetHelper.NowProduct?.ProductID ?? 0;
                                        bool productTypeWriteResult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productType_TN}_{stationNumber}", productType);
                                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 绑定成功，写{productType_TN}_{stationNumber}为{productType}{(productTypeWriteResult ? "成功" : "失败")}");
                                    }

                                    if (!string.IsNullOrEmpty(productTray_TN))
                                    {
                                        bool trayResultWrite = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productTray_TN}_{stationNumber}", 1);
                                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 绑定成功，写{productTray_TN}_{stationNumber}=1{(trayResultWrite ? "成功" : "失败")}");
                                    }

                                    return true;
                                }

                                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 绑定失败，请重新扫描SN");
                            }
                        }
                        else
                        {
                            // 选择直接进站，继续后续流程
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 选择直接进站");
                            // NGInput 的“进站”选项必须使用PLC读取的载具码调用SN_CheckIN
                            ngInputUseCarrierCheckIn = true;
                            snCode = carryID;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 处理返修选择异常：{ex.Message}");
                }
               

                #region 批追工位是否已经上料
                //2026.9.19 新增1280滴漆和1300涂覆进站前的物料校验  失败则不允许触发进站
                bool requiresMaterialFeedingCheck = stationName.ToUpper().Contains("OP1280") || stationName.ToUpper().Contains("OP1300");
                string materialFeedingCheckFailure = "";
                string materialFeedingCheckWarning = "";
                if (SetHelper.MesSetting.ListGroup[iNumber].BatchMaterialCount > 0)
                {
                    ObservableCollection<MaterailModel> materails = SetHelper.ReadSys<ObservableCollection<MaterailModel>>(SetHelper.materialpath);
                    if (materails.Count < SetHelper.MesSetting.ListGroup[iNumber].BatchMaterialCount)
                    {
                        if (!isFlowRequest) WriteOp1331FlowResult(stationName, stationNumber, 2, true);
                        var result0 = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{stationNumber}", 2);
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 存在批次物料未上料,应当上批次料:{SetHelper.MesSetting.ListGroup[iNumber].BatchMaterialCount},实际上料:{materails.Count},请继续上料");
                        return flag;
                    }
                }

                if (requiresMaterialFeedingCheck && SetHelper.MaterailOnLineList != null)
                {
                    ObservableCollection<MaterailModel> feedingMaterials = new ObservableCollection<MaterailModel>();
                    foreach (MaterailModel material in SetHelper.MaterailOnLineList)
                    {
                        if (material.LocationNo == stationName && !string.IsNullOrWhiteSpace(material.GlueCode))
                        {
                            feedingMaterials.Add(material);
                        }
                    }

                    if (feedingMaterials.Count == 0 && Regex.IsMatch(stationName, @"^OP1280DripPaint\.[2-8]$", RegexOptions.IgnoreCase))
                    {
                        foreach (MaterailModel material in SetHelper.MaterailOnLineList)
                        {
                            if (material.LocationNo == "OP1280DripPaint.1" && !string.IsNullOrWhiteSpace(material.GlueCode))
                            {
                                feedingMaterials.Add(material);
                            }
                        }

                        if (feedingMaterials.Count > 0)
                        {
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 未上料，使用OP1280DripPaint.1的物料码进行FeedingCheck");
                        }
                    }

                    foreach (MaterailModel material in feedingMaterials)
                    {

                        (bool, string, string, string) materialResponse = SetHelper.mesManager.FeedingCheck(
                            material.GlueCode.GetFeedingCheck(iNumber), iNumber).Result;
                        string materialMsg = $"{stationName} 物料码:{material.GlueCode}--FeedingCheck结果:{materialResponse.Item1},\r\n\r\nMES反馈的消息：{materialResponse.Item2}\r\n\r\nMES反馈完整消息：{materialResponse.Item3}";
                        Constant.ListMesMessage.ShowInfoQueue(materialMsg);
                        if (!materialResponse.Item1)
                        {
                            materialFeedingCheckFailure = materialMsg;
                            break;
                        }
                        if (materialResponse.Item2.Contains("保质期不足三天") || materialResponse.Item2.Contains("保质期不足3天"))
                        {
                            materialFeedingCheckWarning += materialMsg + "\r\n\r\n";
                        }
                    }
                }

                if (!string.IsNullOrEmpty(materialFeedingCheckFailure))
                {
                    Application.Current.Dispatcher.BeginInvoke(() =>
                    {
                        if (SetHelper.IsMsgWindowOpen)
                        {
                            popupWindow.Close();
                        }
                        popupWindow = new PopupWindow(materialFeedingCheckFailure);
                        popupWindow.Show();
                    });

                    if (!isFlowRequest) WriteOp1331FlowResult(stationName, stationNumber, 2, true);
                    bool materialCheckResult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{stationNumber}", 2);
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 批次物料FeedingCheck失败，{checkInResult_TN}_{stationNumber}写2{(materialCheckResult ? "成功" : "失败")}");
                    return flag;
                }

                if (!string.IsNullOrEmpty(materialFeedingCheckWarning))
                {
                    Application.Current.Dispatcher.BeginInvoke(() =>
                    {
                        if (SetHelper.IsMsgWindowOpen)
                        {
                            popupWindow.Close();
                        }
                        popupWindow = new PopupWindow(materialFeedingCheckWarning + "物料保质期不足三天，请尽快使用。");
                        popupWindow.Show();
                    });
                }

                #endregion 批追工位是否已经上料

                #endregion 读载具码+流

                #region 判断是否为下线工位，如果为下线工位则将载具码放到SN栏位进站

                bool isNGStation = false;
                bool isDownLine = false;

                if (stationName.Contains("NG") && stationName.Contains("IO"))
                {
                    isNGStation = true;
                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"是否下线_{stationNumber}", ref obj))
                    {
                        isDownLine = obj.ObjToBool();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到是否下线_{stationNumber}信号为{isDownLine}");
                    }
                    else
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读是否下线_{stationNumber}信号失败");
                    }
                }

                #endregion 判断是否为下线工位，如果为下线工位则将载具码放到SN栏位进站

                #region 进站校验 上传MES 1=OK 2=NG 3=NG+"空载具" 4=OK+"返修件" 5=OK+"返修特殊工位" //Item3为MES返回的SN,如果为空则失败
                (bool, string, string, string, string) response = (true, "", "", "", "");//测试用
                int checkInResult = 1;//mes校验结果
                if (stationName == ("OP1010Input") || stationName == ("OP1390Input"))
                {
                    response = SetHelper.mesManager.CheckIn(carryID.GetheckInModel(iNumber, snCore, isDownLine, isDownLineNG), iNumber).Result;
                }
                else if (ngInputUseCarrierCheckIn)
                {
                    // NGInput选择“进站”：载具码同时作为SN_CheckIN的SN和CarrierID
                    response = SetHelper.mesManager.CheckIn(carryID.GetheckInModel(iNumber, carryID, isDownLine, isDownLineNG), iNumber).Result;
                }
                else if ( stationName.ToUpper().Contains("OP1270") || stationName.ToUpper().Contains("OP1271") || stationName.ToUpper().Contains("OP1280") || stationName.ToUpper().Contains("OP1281") || stationName.ToUpper().Contains("OP1290") || stationName.ToUpper().Contains("OP1300") || stationName.ToUpper().Contains("OP1310") || stationName.ToUpper().Contains("OP1320") || stationName.ToUpper().Contains("OP1400OIL") || stationName == "OP1260StatorIn")
                {
                    response = SetHelper.mesManager.CheckIn(carryID.GetheckInModel(iNumber, snCode, isDownLine, isDownLineNG), iNumber).Result;
                }
                else
                {
                    response = SetHelper.mesManager.CheckIn(carryID.GetheckInModel(iNumber, carryID, isDownLine, isDownLineNG), iNumber).Result;
                }
                string msg = $"{stationName} 载具码:{carryID} SN码:{snCode}--产品进站结果:{response.Item1},\r\n\r\nMES反馈的消息：{response.Item2},\r\n\r\nMES反馈SN码:{response.Item3}\r\n\r\nMES反馈完整信息:\r\n{response.Item4}";
                Constant.ListMesMessage.ShowInfoQueue(msg);
                if (stationName.ToUpper().Contains("OP1300"))
                {
                    string str = response.Item3;
                    string[] arr = str.Split('#');
                    if (arr.Length > 1)
                    {
                        string res = arr[1];
                      bool  TFresult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{MesRes}_{stationNumber}", res);

                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {carryID}--{stationName} {MesRes}_{stationNumber}写{res}{(TFresult ? "成功" : "失败")}");
                    }
                    else
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读是否下线_{stationNumber}信号失败");
                    }
                }
                //测试用
                //response.Item1 = true;
                //response.Item2 = " ";
                isDownLineNG = false;
                int InResult = 0 ;
                if (response.Item1)
                {
                    InResult = 1;
                    if (response.Item5.Contains("返修件"))
                    {
                        checkInResult = 4;
                    }
                    else if (response.Item5.Contains("返修特殊工位"))
                    {
                        checkInResult = 5;
                    }
                    else
                    {
                        checkInResult = 1;
                    }
                }
                else//NG
                {
                    InResult = 2;
                    if (response.Item2.Contains("载具为空请核对"))
                    {
                        checkInResult = 3;
                    }
                    else
                    {
                        checkInResult = 2;
                    }
                }
                int index = SetHelper.MesSetting.ListGroup[iNumber].StationIDNG.IndexOf('_');
                if (index > 0)
                {
                    string NGresult = SetHelper.MesSetting.ListGroup[iNumber].StationIDNG.Substring(0, index);
                    if (NGresult == "NGOut")
                    {
                        if (response.Item1)
                        {
                            //给plc发1
                            checkInResult = 1;
                            if (!isFlowRequest) WriteOp1331FlowResult(stationName, stationNumber, 1, true);
                            bool Nresult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{stationNumber}", 1);
                            Constant.ListPLCMessage.ShowInfoQueue($"{SetHelper.MesSetting.ListGroup[iNumber].StationIDNG} {carryID}--{SetHelper.MesSetting.ListGroup[iNumber].StationIDNG} {checkInResult_TN}_{stationNumber}写1{(Nresult ? "成功" : "失败")}");
                            return true;
                        }
                        else
                        {
                            if (response.Item2.Contains("载具为空请核对"))
                            {
                                if (stationName.ToUpper().Contains("OP1331"))
                                {
                                    //给PLC发3
                                    checkInResult = 3;
                                    if (!isFlowRequest) WriteOp1331FlowResult(stationName, stationNumber, 3, true);
                                    bool Nresult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{stationNumber}", 3);
                                    Constant.ListPLCMessage.ShowInfoQueue($"{SetHelper.MesSetting.ListGroup[iNumber].StationIDNG} {carryID}--{SetHelper.MesSetting.ListGroup[iNumber].StationIDNG} {checkInResult_TN}_{stationNumber}写3{(Nresult ? "成功" : "失败")}");
                                    return true;
                                }
                                else
                                {
                                    //给PLC发1
                                    checkInResult = 1;
                                    if (!isFlowRequest) WriteOp1331FlowResult(stationName, stationNumber, 1, true);
                                    bool Nresult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{stationNumber}", 1);
                                    Constant.ListPLCMessage.ShowInfoQueue($"{SetHelper.MesSetting.ListGroup[iNumber].StationIDNG} {carryID}--{SetHelper.MesSetting.ListGroup[iNumber].StationIDNG} {checkInResult_TN}_{stationNumber}写1{(Nresult ? "成功" : "失败")}");
                                    return true;
                                }

                            }
                            else if (response.Item2.Contains("该产品OP1130Fail需补焊") )
                            {
                                //给PLC发3
                                checkInResult = 3;
                                if (!isFlowRequest) WriteOp1331FlowResult(stationName, stationNumber, 3, true);
                                bool Nresult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{stationNumber}", 3);
                                Constant.ListPLCMessage.ShowInfoQueue($"{SetHelper.MesSetting.ListGroup[iNumber].StationIDNG} {carryID}--{SetHelper.MesSetting.ListGroup[iNumber].StationIDNG} {checkInResult_TN}_{stationNumber}写3{(Nresult ? "成功" : "失败")}");
                                return true;
                            }
                            else if (response.Item2.Contains("该产品已焊接完成"))
                            {
                                //给PLC发3
                                checkInResult = 3;
                                if (!isFlowRequest) WriteOp1331FlowResult(stationName, stationNumber, 3, true);
                                bool Nresult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{stationNumber}", 3);
                                Constant.ListPLCMessage.ShowInfoQueue($"{SetHelper.MesSetting.ListGroup[iNumber].StationIDNG} {carryID}--{SetHelper.MesSetting.ListGroup[iNumber].StationIDNG} {checkInResult_TN}_{stationNumber}写3{(Nresult ? "成功" : "失败")}");
                                return true;
                            }
                            else if (response.Item2.Contains("该产品OP1130Fail且补焊次数超过3次"))
                            {
                                //给plc发2
                                checkInResult = 2;
                                if (!isFlowRequest) WriteOp1331FlowResult(stationName, stationNumber, 2, true);
                                bool Nresult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{stationNumber}", 2);
                                Constant.ListPLCMessage.ShowInfoQueue($"{SetHelper.MesSetting.ListGroup[iNumber].StationIDNG} {carryID}--{SetHelper.MesSetting.ListGroup[iNumber].StationIDNG} {checkInResult_TN}_{stationNumber}写2{(Nresult ? "成功" : "失败")}");
                                return true;
                            }
                            else
                            {
                                //给plc发2
                                checkInResult = 2;
                                if (!isFlowRequest) WriteOp1331FlowResult(stationName, stationNumber, 2, true);
                                bool Nresult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{stationNumber}", 2);
                                Constant.ListPLCMessage.ShowInfoQueue($"{SetHelper.MesSetting.ListGroup[iNumber].StationIDNG} {carryID}--{SetHelper.MesSetting.ListGroup[iNumber].StationIDNG} {checkInResult_TN}_{stationNumber}写2{(Nresult ? "成功" : "失败")}");
                                return true;
                            }
                        }
                    }
                }

                SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productTray_TN}_{stationNumber}", checkInResult);

                //进站时复位对应工位的结果值
                SetHelper.resultModel[iNumber] = new Result();
                SetHelper.resultModel[iNumber].Line = SetHelper.MesSetting.ListGroup[iNumber].Line;
                SetHelper.resultModel[iNumber].MachineID = SetHelper.MesSetting.ListGroup[iNumber].MachineID;
                SetHelper.resultModel[iNumber].StationID = SetHelper.MesSetting.ListGroup[iNumber].StationID;
                SetHelper.resultModel[iNumber].Result1 = checkInResult == 1 ? "OK" : (checkInResult == 3 ? "NG-空载具" : (checkInResult == 4 ? "OK-返修件" : "NG"));
                //SetHelper.resultModel[iNumber].Result1 = "OK";
                SetHelper.resultModel[iNumber].CheckInSN = response.Item3;
                // SetHelper.resultModel[iNumber].CheckInSN = "PAF68202303090083";


                #region 显示是否材料Link信息

                if (SetHelper.MesSetting.ListGroup[iNumber].ScanMaterialCount == 0 && SetHelper.MesSetting.ListGroup[iNumber].IsCarryCheckStation != "1")
                {
                    //没精追料也不是核对载具码工位
                    SetHelper.resultModel[iNumber].LinkVis = Visibility.Collapsed;
                }
                else
                {
                    SetHelper.resultModel[iNumber].LinkVis = Visibility.Visible;
                }
                //优先显示LinkComp的字
                if (SetHelper.MesSetting.ListGroup[iNumber].ScanMaterialCount != 0)
                {
                    SetHelper.resultModel[iNumber].MiddleText = "材料Link：";
                }
                else if (SetHelper.MesSetting.ListGroup[iNumber].IsCarryCheckStation == "1")
                {
                    SetHelper.resultModel[iNumber].MiddleText = "核对载具码：";
                }

                #endregion 显示是否材料Link信息

                if (isNGStation)
                {
                    SetHelper.resultModel[iNumber].Result1 = isDownLine ? ($"下线-{SetHelper.resultModel[iNumber].Result1}") : ("上线-" + SetHelper.resultModel[iNumber].Result1);
                }


                #endregion 进站校验 上传MES 1=OK 2=NG 3=NG+"空载具" 4=OK+"返修件" 5=OK+"返修特殊工位" //Item3为MES返回的SN,如果为空则失败

                #region 判断结果发送PLC

                bool result = false;

                #region 重复写产品SN 3次 新增读取SN码成功后再给PLC进站结果

                if (!string.IsNullOrEmpty(productSn_TN))
                {
                    string readCode = "";
                    //发plc结果
                    //result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productSn_TN}_{stationNumber}", SetHelper.resultModel[iNumber].CheckInSN);
                    result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productSn_TN}_{stationNumber}", SetHelper.resultModel[iNumber].CheckInSN);

                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {carryID}--{stationName} {productSn_TN}_{stationNumber}写{SetHelper.resultModel[iNumber].CheckInSN}{(result ? "成功" : "失败")}");
                    if (!string.IsNullOrEmpty(response.Item3))
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            Thread.Sleep(100);
                            //从写入地址中读取出来，确保写入成功
                            if (SetHelper.siemens.ReadItem(PLCGroupName.WriteGroup, $"{productSn_TN}_{stationNumber}", ref obj))
                            {
                                readCode = obj.Obj2String();
                                if (readCode.Trim() != response.Item3.Trim())
                                {
                                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读取PLC内部【{productSn_TN}_{stationNumber}】SN{readCode} 与进站接口返回SN{response.Item3} 不同");
                                }
                                else
                                {
                                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 确认接口返回SN{response.Item3} 给PLC已写入成功");
                                    break;
                                }
                            }
                            else
                            {
                                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读取写给PLC的产品码信息失败{response.Item3}");
                            }
                        }
                    }
                }

                #endregion 重复写产品SN 3次 新增读取SN码成功后再给PLC进站结果

                #region 写入机型信息

                if (!string.IsNullOrEmpty(productType_TN))
                {
                    //把产品型号名称改成产品型号ID
                    ProductType MESData = SetHelper.GetProductName(response.Item2 == "PASS" ? "product1" : response.Item2) ?? new ProductType();
                    result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productType_TN}_{stationNumber}", MESData.ProductID);
                    //result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productType_TN}_{stationNumber}", 2);


                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {productType_TN}_{stationNumber}写{MESData.ProductID}{(result ? "成功" : "失败")}");
                }

                #endregion 写入机型信息

                #region 工位无精追码，扫描材料码结果默认写1

                if (SetHelper.MesSetting.ListGroup[iNumber].ScanMaterialCount == 0 && (checkInResult == 1 || checkInResult == 4))
                {
                    //精追码扫码扫码数量为0，直接给PLC发送扫码完成信号
                    result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{materialResult_TN}_{stationNumber}", 1);
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {carryID}--{stationName} 工位无精追码。{materialResult_TN}_{stationNumber}写{checkInResult}{(result ? "成功" : "失败")}");
                }

                #endregion 工位无精追码，扫描材料码结果默认写1

                #region 如果进站完成了，并且该工位有胶水码，自动FeedingCheck胶水码,否则显示为NG或空载具

                if (checkInResult == 1 || checkInResult == 4)
                {
                    ObservableCollection<MaterailOnOffModel> GlueInfo = SetHelper.GlueOnLineList;
                    if (SetHelper.MesSetting.ListGroup[iNumber].IsGlueStation == "1" && GlueInfo.Count < 1)
                    {
                        //胶水工位没有上胶则直接进站失败弹窗
                        response.Item1 = false;
                        msg = $" 工站:{stationName}\r\n胶水未上料，进站失败!!!\r\n\r\n请扫描胶水码上料后重新进站";
                        result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{materialCheckResult_TN}_{stationNumber}", 2);
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {materialCheckResult_TN}_{stationNumber}写{2},{(result ? "成功" : "失败")}");
                    }
                    foreach (var info in GlueInfo)
                    {
                        if (!string.IsNullOrEmpty(info.GlueCode) && info.LocationNo == stationName)
                        {
                            FeedingCheck(stationNumber, info.GlueCode, materialResult_TN, 1, 2, "", "");
                        }
                    }
                }

                #endregion 如果进站完成了，并且该工位有胶水码，自动FeedingCheck胶水码,否则显示为NG或空载具

                #region 判断MES下发机型与PLC当前机型是否一致

                //int PLCReturnValue = 0;
                //int ReturnValue = 0;
                //if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, "PLC机型信息_" + stationNumber, ref obj))
                //{
                //    PLCReturnValue = obj.Obj2Int();
                //    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到PLC机型信息为{PLCReturnValue}");
                //}
                //else
                //{
                //    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} PLC机型信息读取失败");
                //}

                //if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, "机型一致信息_" + stationNumber, ref obj))
                //{
                //    ReturnValue = obj.Obj2Int();
                //    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到机型一致信息为{ReturnValue}");

                //    ProductType PLCData = SetHelper.GetProductType(PLCReturnValue) ?? new ProductType();

                //    if (ReturnValue == 2)
                //    {
                //        response.Item1 = false;
                //        msg = $" 设备机型和产品机型不匹配\r\n 当前设备机型：{PLCData.ProductName}，MES返回产品机型：{response.Item2}。";
                //    }
                //}
                //else
                //{
                //    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 核对地址读取失败");
                //}

                #endregion 判断MES下发机型与PLC当前机型是否一致





                #endregion 判断结果发送PLC

                if (!response.Item1)
                {
                    Application.Current.Dispatcher.BeginInvoke(() =>
                   {
                       //MessageBox.Show("校验失败：" + msg);
                       if (SetHelper.IsMsgWindowOpen)
                       {
                           popupWindow.Close();
                       }
                       popupWindow = new PopupWindow(msg);
                       popupWindow.Show();
                   });
                }
                //result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{stationNumber}", checkInResult);
                if (checkInResult_TN == "产品进站结果")
                {
                    if (!isFlowRequest) WriteOp1331FlowResult(stationName, stationNumber, checkInResult, true);
                }
                result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{stationNumber}", InResult);
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {carryID}--{stationName} {checkInResult_TN}_{stationNumber}写{InResult}{(result ? "成功" : "失败")}");
                flag = response.Item1;
            }
            catch (Exception ex)
            {
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 产品进站出错--{ex.ToString()}");
            }

            return flag;
        }
    }
}