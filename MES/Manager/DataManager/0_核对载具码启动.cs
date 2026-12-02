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
        /// 核对载具或者Tray盘 读取PLC载具码发给PLC校验
        /// </summary>
        /// <param name="number">根据配置的触发信号组标签名_1 _2 _3</param>
        /// <returns></returns>
        public bool CarrierCheck(string number,
            string tray_TN = "载具码", string checkResult_TN = "核对载具码结果", string productType_TN = "")
        {
            bool flag = false;
            int iNumber = Convert.ToInt32(number) - 1;
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;

            SetHelper.NowMaterialCode[iNumber] = "";
            SetHelper.IsRestart[iNumber] = false;

            try
            {
                string carrierID = SetHelper.NowProductCode;

                #region 读载具码

                object obj = new object();
                //核对载具码用出站载具码
                if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{tray_TN}_{number}", ref obj))
                {
                    if (tray_TN == "滴漆载具码"|| tray_TN == "工装SN")
                    {
                        carrierID = obj.Obj2String();
                    }
                    else
                    {
                        if (stationName.ToUpper().Contains("OP1070") || stationName.ToUpper().Contains("OP1071"))
                        {
                            //int ID = obj.Obj2Int();
                            //carrierID = $"XCT-QR6-1-CXTP-{ID:D3}";
                            carrierID = obj.Obj2String();
                        }
                        else
                        {
                            //int ID = obj.Obj2Int();
                            //carrierID = $"CSF-STA-01-MES-{ID:D3}";
                            carrierID = obj.Obj2String();
                        }
                    }
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 核对载具码 读到{tray_TN}_{number}为{carrierID}");
                }
                else
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 核对载具码 读{tray_TN}_{number}失败");
                }

                #endregion 读载具码

                if (stationName.ToUpper().Contains("OP1200")||stationName.ToUpper().Contains("OP1331"))
                {
                    Constant.ListMesMessage.ShowInfoQueue($"{stationName} 请扫描精追码...");
                    string showMsg = $"请扫工装码上传MES,共{1}个，当前第{1}个";
                    string mesReturn = $"请扫工装码上传MES,共{1}个，当前第{1}个";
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
                }
                if (stationName.ToUpper().Contains("OP1200") || stationName.ToUpper().Contains("OP1331"))
                {
                    carrierID = SetHelper.NowMaterialCode[iNumber];
                }
                
                //SetHelper.MesSetting.ListGroup[iNumber].SGZSN = SetHelper.NowMaterialCode[iNumber];
                int result = 1;

                //SN = "1030000HR10000008TC00010";//测试用
                (bool, string, string) response = SetHelper.mesManager.CarrierCheck(carrierID.GetCarrierCheckModel(iNumber), iNumber).Result;
                //(bool, string, string) response = (true, "45KW", "");//测试用
                string msg = $"{stationName} 核对载具码结果：{response.Item1}\r\n\r\n MES返回信息：{response.Item2}\r\n\r\n MES返回完整信息:\r\n{response.Item3}";
                Constant.ListMesMessage.ShowInfoQueue(msg);

                if (!string.IsNullOrEmpty(checkResult_TN))
                {
                    result = response.Item1 ? 1 : 2;

                    #region 写物料校验完成

                    bool bResult = false;
                    bResult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkResult_TN}_{number}", result);
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {checkResult_TN}_{number}写{result},{(bResult ? "成功" : "失败")}");
                    SetHelper.NowProductCode = "";

                    #endregion 写物料校验完成
                }

                #region 写入机型信息

                if (!string.IsNullOrEmpty(productType_TN))
                {
                    //把产品型号名称改成产品型号ID
                    ProductType MESData = SetHelper.GetProductName(response.Item2) ?? new ProductType();
                    var result1 = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productType_TN}_{number}", MESData.ProductID);
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {productType_TN}_{number}写{MESData.ProductID}{(result1 ? "成功" : "失败")}");
                }

                #endregion 写入机型信息

                //优先展示材料Link
                if (SetHelper.MesSetting.ListGroup[iNumber].IsCarryCheckStation == "1" && SetHelper.MesSetting.ListGroup[iNumber].ScanMaterialCount < 1)
                {
                    SetHelper.resultModel[iNumber].Result2 = response.Item1 ? "OK" : "NG";
                    SetHelper.resultModel[iNumber].MaterialSN = carrierID;
                }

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
                flag = response.Item1;
            }
            catch (Exception ex)
            {
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 核对载具码失败--{ex.ToString()}");
            }

            return flag;
        }
    }
}