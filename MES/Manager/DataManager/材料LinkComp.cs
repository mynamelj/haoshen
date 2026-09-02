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
using DateTime = System.DateTime;

namespace MES.Manager
{
    public partial class DataManager
    {
        /// <summary>
        /// 物料Link PLC给True触发后，弹窗等待扫码，如果扫码上传失败可以重复扫。PLC将信号置为False后关闭弹窗强制结束流程,扫描材料码后将材料吗与SN码发送给MES绑定
        /// </summary>
        /// <param name="stationNumber"></param>
        /// <returns></returns>
        public bool LinkCompStart(string stationNumber, string productSn_TN = "产品SN", string checkResult_TN = "扫描材料码结果", bool IsAutoStation = false)
        {
            bool flag = false;
            //20250401让PLC触发扫码，避免扫码NG无法关弹窗放行
            int iNumber = Convert.ToInt32(stationNumber) - 1;
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;
            if (SetHelper.MesSetting.ListGroup[iNumber].ScanMaterialCount > 0)
            {
                //精追码扫码扫码数量大于0，全部扫码后给PLC发送扫码完成信号
                ScanSuccess[iNumber] = false;
                object obj_MESWrite = new object();
                string SN = "";
                object obj = new object();
                if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{productSn_TN}_{stationNumber}", ref obj))
                {
                    SN = obj.Obj2String();
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{productSn_TN}_{stationNumber}为{SN}");
                }
                else
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{productSn_TN}_{stationNumber}失败");
                    bool result0 = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkResult_TN}_{stationNumber}", 2);
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读取PLC的SN失败。{checkResult_TN}_{stationNumber}写{2}{(result0 ? "成功" : "失败")}");
                    return flag;
                }

                #region 自动扫描

                if (IsAutoStation)//一个客户端，多个工位多个精确码
                {
                    try
                    {
                        for (int i = 0; i < SetHelper.MesSetting.ListGroup[iNumber].ScanMaterialCount; i++)
                        {
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 第{i + 1}循环开始！");
                            bool LinkResult = ProductLinkComp_Auto((iNumber + 1).ToString(), SN, SetHelper.MesSetting.ListGroup[iNumber].ScanMaterialCount, i + 1);
                            ScanSuccess[iNumber] = LinkResult;
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 第{i + 1}循环结束！执行结果：{ScanSuccess[iNumber]}");
                        }
                        SetHelper.resultModel[iNumber].Result2 = ScanSuccess[iNumber] ? "OK" : "NG";
                        int value_new = ScanSuccess[iNumber] ? 1 : 2;
                        bool result_new = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkResult_TN}_{stationNumber}", value_new);
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 全部码扫描完成。{checkResult_TN}_{stationNumber}写{value_new}{(result_new ? "成功" : "失败")}");
                    }
                    catch (Exception ex)
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 执行报错！！！" + ex.ToString(), false, "ex");
                    }
                }

                #endregion 自动扫描

                #region 手动扫描

                else
                {
                    for (int i = 0; i < SetHelper.MesSetting.ListGroup[iNumber].ScanMaterialCount; i++)
                    {
                        bool LinkResult = ProductLinkComp((iNumber + 1).ToString(), SN, SetHelper.MesSetting.ListGroup[iNumber].ScanMaterialCount, i + 1);
                        if (SetHelper.IsRestart[iNumber])//PLC给关闭弹窗信号，关闭所有弹窗
                        {
                            break;
                        }
                        ScanSuccess[iNumber] = LinkResult;
                        //关窗口
                        SetHelper.IsRestart[iNumber] = true;
                        Thread.Sleep(500);
                        SetHelper.IsRestart[iNumber] = false;
                    }
                    SetHelper.resultModel[iNumber].Result2 = ScanSuccess[iNumber] ? "OK" : "NG";
                    int value = ScanSuccess[iNumber] ? 1 : 2;
                    //无效点位
                    //bool result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkResult_TN}_{stationNumber}", value);
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 全部码扫描完成。{checkResult_TN}_{stationNumber}写{value}");
                }

                #endregion 手动扫描

                flag = ScanSuccess[iNumber];
            }

            return flag;
        }

        /// <summary>
        /// 自动工位扫描分总成
        /// </summary>
        /// <param name="number"></param>
        /// <param name="sn"></param>
        /// <param name="tatolNumber"></param>
        /// <param name="currentNumber"></param>
        /// <param name="materialCode_TN"></param>
        /// <returns></returns>
        public bool ProductLinkComp_Auto(string number, string sn, int tatolNumber, int currentNumber, string materialCode_TN = "扫描材料码")
        {
            int iNumber = Convert.ToInt32(number) - 1;
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;
            string SN = sn;//SetHelper.NowProductCode;
            int feedingResult = 2;
            int linkResult = 2;
            string materialCode = "";
            string showMsg = $"请扫精追码上传MES,共{tatolNumber}个，当前第{currentNumber}个";
            string mesReturn = $"请扫精追码上传MES,共{tatolNumber}个，当前第{currentNumber}个";
            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读PLC物料码开始");
            object obj = new object();
            if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{materialCode_TN}_{number}", ref obj))
            {
                materialCode = obj.Obj2String();
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{materialCode_TN}_{number}为{materialCode}");
            }
            else
            {
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{materialCode_TN}_{number}失败");
                Thread.Sleep(3000);
            }
            SetHelper.NowMaterialCode[iNumber] = materialCode;
            //先feedingCheck扫描出的物料码,再绑定Link
            (bool, string, string, string) reuslt0 = SetHelper.mesManager.FeedingCheck(SetHelper.NowMaterialCode[iNumber].GetFeedingCheck(iNumber), iNumber).Result;
            feedingResult = reuslt0.Item1 ? 1 : 2;
            string msg0 = $"{stationName} SN:{SN} 精追码:{SetHelper.NowMaterialCode[iNumber]}\r\n--FeedingCheck结果：{reuslt0.Item1},消息：{reuslt0.Item2}";
            Constant.ListMesMessage.ShowInfoQueue(msg0);
            if (!reuslt0.Item1)
            {
                showMsg = "";
                mesReturn = $"条码:{SetHelper.NowMaterialCode[iNumber]}FeedingCheck上传失败请重新扫码\r\n\r\nMES返回信息:{reuslt0.Item2}";
                return false;
            }

            #region 材料绑定上传

            (bool, string) reuslt = SetHelper.mesManager.LinkComp(SetHelper.NowMaterialCode[iNumber].GetLinkCompModel(SN, iNumber), iNumber).Result;
            linkResult = reuslt.Item1 ? 1 : 2;
            //SetHelper.resultModel[iNumber].Result2 = reuslt.Item1 ? "OK" : "NG";
            SetHelper.resultModel[iNumber].MaterialSN = SetHelper.NowMaterialCode[iNumber];
            string msg = $"{stationName} SN:{SN}\r\n--产品LinkComp结果：{reuslt.Item1},消息：{reuslt.Item2}";
            Constant.ListMesMessage.ShowInfoQueue(msg);
            if (!reuslt.Item1)
            {
                showMsg = "";
                mesReturn = $"条码:{SetHelper.NowMaterialCode[iNumber]}LinkComp上传失败请重新扫码\r\n\r\nMES返回信息:{reuslt.Item2}";
                return false;
            }
            else
            {
                return true;
            }

            #endregion 材料绑定上传
        }

        /// <summary>
        /// 手动工位扫描分总成，弹窗扫码
        /// </summary>
        /// <param name="number"></param>
        /// <returns></returns>
        public bool ProductLinkComp(string number, string sn, int tatolNumber, int currentNumber)
        {
            int iNumber = Convert.ToInt32(number) - 1;
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;

            SetHelper.NowMaterialCode[iNumber] = "";
            SetHelper.IsRestart[iNumber] = false;

            string SN = sn;//SetHelper.NowProductCode;
            int feedingResult = 2;
            int linkResult = 2;

            #region 材料绑定

            SetHelper.NowMaterialCode[iNumber] = "";
            Constant.ListMesMessage.ShowInfoQueue($"{stationName} 请扫描精追码...");
            string showMsg = $"请扫精追码上传MES,共{tatolNumber}个，当前第{currentNumber}个";
            string mesReturn = $"请扫精追码上传MES,共{tatolNumber}个，当前第{currentNumber}个";
            while (!SetHelper.IsRestart[iNumber])
            {
                Thread.Sleep(10);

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
                    //先feedingCheck扫描出的物料码,再绑定Link
                    (bool, string, string, string) reuslt0 = SetHelper.mesManager.FeedingCheck(SetHelper.NowMaterialCode[iNumber].GetFeedingCheck(iNumber), iNumber).Result;
                    feedingResult = reuslt0.Item1 ? 1 : 2;
                    string msg0 = $"{stationName} SN:{SN} 精追码:{SetHelper.NowMaterialCode[iNumber]} \r\n--FeedingCheck结果：{reuslt0.Item1},消息：{reuslt0.Item2}";
                    Constant.ListMesMessage.ShowInfoQueue(msg0);
                    if (!reuslt0.Item1)
                    {
                        showMsg = "";
                        mesReturn = $"条码:{SetHelper.NowMaterialCode[iNumber]}FeedingCheck上传失败请重新扫码\r\n\r\nMES返回信息:{reuslt0.Item2}";
                        Thread.Sleep(100);
                        SetHelper.NowMaterialCode[iNumber] = "";
                        continue;
                    }

                    #region 材料绑定上传

                    (bool, string) reuslt = SetHelper.mesManager.LinkComp(SetHelper.NowMaterialCode[iNumber].GetLinkCompModel(SN, iNumber), iNumber).Result;

                    //(bool, string) reuslt = (true,"MES返回的信息");//测试用
                    linkResult = reuslt.Item1 ? 1 : 2;
                    //SetHelper.resultModel[iNumber].Result2 = reuslt.Item1 ? "OK" : "NG";
                    SetHelper.resultModel[iNumber].MaterialSN = SetHelper.NowMaterialCode[iNumber];
                    string msg = $"{stationName} SN:{SN}\r\n--产品LinkComp结果：{reuslt.Item1},消息：{reuslt.Item2}";
                    Constant.ListMesMessage.ShowInfoQueue(msg);
                    if (!reuslt.Item1)
                    {
                        showMsg = "";
                        mesReturn = $"条码:{SetHelper.NowMaterialCode[iNumber]}LinkComp上传失败请重新扫码\r\n\r\nMES返回信息:{reuslt.Item2}";
                        Thread.Sleep(100);
                        SetHelper.NowMaterialCode[iNumber] = "";
                        continue;
                    }
                    else
                    {
                        return true;
                    }

                    #endregion 材料绑定上传
                }
            }
            return false;

            #endregion 材料绑定
        }
    }
}