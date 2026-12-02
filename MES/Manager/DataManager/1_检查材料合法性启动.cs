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
        /// 检查材料合法性，从PLC获取产品码给MES，返回PASS or FAIL
        /// </summary>
        /// <param name="number"></param>
        /// <returns></returns>
        public bool FeedingCheck(string number, string sn,
           string checkResult_TN = "检查材料合法性结果", int writePass = 1, int writeFail = 2,
           string productSN_TN = "MES传递SN", string materialCode_TN = "扫描材料码",string Plane_TN = "机型", string tray_TN = "载具码")
        {
            bool flag = false;
            int iNumber = Convert.ToInt32(number) - 1;
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;
            try
            {
                string SN = sn;
                string MESsn = "";

                if (stationName.ToUpper().Contains("OP1080"))
                {
                    object obj = new object();
                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{tray_TN}_{number}", ref obj))
                    {
                        if (stationName.ToUpper().Contains("OP1080"))
                        {
                            //int ID = obj.Obj2Int();
                            //SN = $"XCT-QR6-1-CXTP-{ID:D3}";
                            SN=obj.Obj2String();
                        }
                        else
                        {
                            //int ID = obj.Obj2Int();
                            //SN = $"CSF-STA-01-MES-{ID:D3}";
                            SN=obj.Obj2String();
                        }

                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{tray_TN}_{number}为{SN}");
                    }
                    else
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{tray_TN}_{number}失败");
                    }
                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{productSN_TN}_{number}", ref obj))
                    {
                        MESsn = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{productSN_TN}_{number}为{MESsn}");
                    }
                    else
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{productSN_TN}_{number}失败");
                    }
                }
                int FeedingCheckResult = 1;

                if (!string.IsNullOrEmpty(materialCode_TN))
                {
                    object obj = new object();
                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{materialCode_TN}_{number}", ref obj))
                    {
                        SN = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{materialCode_TN}_{number}为{SN}");
                    }
                    else
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{materialCode_TN}_{number}失败");
                    }
                }

                #region 数据上传MES

                (bool, string, string, string) response = SetHelper.mesManager.FeedingCheck(SN.GetFeedingCheck(iNumber), iNumber).Result;
                string msg = $"{stationName} \r\n\r\n{checkResult_TN}\r\n{response.Item1}\r\n\r\n消息:\r\n{response.Item2}\r\n\r\nMES返回完整信息:{response.Item3}";
                Constant.ListMesMessage.ShowInfoQueue(msg);
                if (response.Item1 == true)
                {
                    (bool, string) reuslt = SetHelper.mesManager.LinkComp(response.Item4.GetLinkCompModel(MESsn, iNumber), iNumber).Result;
                    string msg1 = $"{stationName} SN:{SN}\r\n--产品LinkComp结果：{reuslt.Item1},消息：{reuslt.Item2}";
                    Constant.ListMesMessage.ShowInfoQueue(msg1);
                    if (reuslt.Item1 == true)
                    {
                        FeedingCheckResult = writePass;
                    }
                    else
                    {
                        FeedingCheckResult = writeFail;

                    }
                }
                else
                {
                    FeedingCheckResult = writeFail;
                }
                #endregion 数据上传MES

                #region 写物料校验完成

                bool result = false;
                result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkResult_TN}_{number}", FeedingCheckResult);
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {checkResult_TN}_{number}写{FeedingCheckResult},{(result ? "成功" : "失败")}", true, EnumLogType.log.ToString(), result);
                SetHelper.NowProductCode = "";

                #endregion 写物料校验完成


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
                else
                {
                    #region 写入产品SN 是否只是OP1010写入产品码
                    if (stationName.ToUpper().Contains("OP1080"))
                    {
                        SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productSN_TN}_{number}", MESsn);
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {productSN_TN}_{number}写{MESsn}", true, EnumLogType.log.ToString(), result);
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(productSN_TN))
                        {
                            SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productSN_TN}_{number}", response.Item4);
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {productSN_TN}_{number}写{response.Item4}", true, EnumLogType.log.ToString(), result);
                        }
                    }


                    #endregion 写入产品SN 是否只是OP1010写入产品码
                }

                flag = response.Item1;

            }
            catch (Exception ex)
            {
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 材料合法性校验出错--{ex.ToString()}");
            }

            return flag;
        }
    }
}