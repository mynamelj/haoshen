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
using System.Threading;
using System.Windows;
using static MES.Extension;
using DateTime = System.DateTime;

namespace MES.Manager
{
    public partial class DataManager
    {
        private bool BindSubFixCarrier(string stationNumber, string parentCarrierID)
        {
            int iNumber = Convert.ToInt32(stationNumber) - 1;
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;

            if (string.IsNullOrWhiteSpace(parentCarrierID))
            {
                object obj = new object();
                if (!SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"载具码_{stationNumber}", ref obj))
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读取母托盘载具码失败");
                    return false;
                }

                parentCarrierID = obj.Obj2String();
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 绑定流程读取母托盘载具码为{parentCarrierID}");
            }

            PopupSeqView bindPopup = null;
            while (true)
            {
                SetHelper.NowMaterialCode[iNumber] = "";
                SetHelper.IsRestart[iNumber] = false;
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (SetHelper.IsOpen[iNumber])
                    {
                        SetHelper.IsRestart[iNumber] = true;
                        Thread.Sleep(1000);
                        SetHelper.IsRestart[iNumber] = false;
                    }

                    bindPopup = new PopupSeqView(
                        stationName,
                        iNumber,
                        $"{stationName}请扫描子托盘码（扫描材料码）");
                    bindPopup.ShowActivated = true;
                    bindPopup.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                    bindPopup.Show();
                });

                while (string.IsNullOrEmpty(SetHelper.NowMaterialCode[iNumber]) && !SetHelper.IsRestart[iNumber])
                {
                    Thread.Sleep(100);
                }

                string childCarrierID = SetHelper.NowMaterialCode[iNumber]?.Trim();
                SetHelper.NowMaterialCode[iNumber] = "";
                if (SetHelper.IsRestart[iNumber] && string.IsNullOrEmpty(childCarrierID))
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 收到进站复位信号，退出子托盘绑定扫码");
                    return false;
                }
                if (string.IsNullOrEmpty(childCarrierID))
                {
                    continue;
                }

                bool writeScanCode = SetHelper.siemens.WriteItem(
                    PLCGroupName.WriteGroup,
                    $"扫描材料码_{stationNumber}",
                    childCarrierID);
                Constant.ListPLCMessage.ShowInfoQueue(
                    $"{stationName} 扫描材料码_{stationNumber}写{childCarrierID}{(writeScanCode ? "成功" : "失败")}");

                (bool, string, string) checkResponse = SetHelper.mesManager
                    .CarrierCheck(childCarrierID.GetCarrierCheckModel(iNumber), iNumber).Result;
                Constant.ListMesMessage.ShowInfoQueue(
                    $"{stationName} 子托盘Carrier_Check结果：{checkResponse.Item1}，消息：{checkResponse.Item2}");
                if (!checkResponse.Item1)
                {
                    continue;
                }

                (bool, string) bindResponse = SetHelper.mesManager
                    .CarrierBind(childCarrierID.GetCarrierBindModel(iNumber, EnumBindType.Bind, parentCarrierID), iNumber).Result;
                Constant.ListMesMessage.ShowInfoQueue(
                    $"{stationName} 子母托盘SN_CarrierBind结果：{bindResponse.Item1}，SN(母托盘)：{parentCarrierID}，CarrierID(子托盘)：{childCarrierID}，消息：{bindResponse.Item2}");
                if (bindResponse.Item1)
                {
                    Application.Current.Dispatcher.BeginInvoke(() =>
                    {
                        if (bindPopup != null)
                        {
                            bindPopup.Close();
                        }
                    });
                    return true;
                }
            }
        }

        /// <summary>
        /// 托盘解绑和绑定
        /// </summary>
        /// <param name="enumBindType"></param>
        /// <param name="stationNumber"></param>
        /// <param name="carryID_TN"></param>
        /// <param name="productSN_TN"></param>
        /// <param name="result_TN"></param>
        /// <returns></returns>
        public bool SNCarrierBind(EnumBindType enumBindType, string stationNumber,
            string carryID_TN = "载具码", string productSN_TN = "产品SN", string result_TN = "结果", string directProductSN = null)
        {
            bool flag = false;
            int iNumber = Convert.ToInt32(stationNumber) - 1;
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;

            #region 解绑

            if (enumBindType == EnumBindType.UNBIND)
            {
                #region 读载具码

                object obj = new object();
                string carryID = "";
                if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{carryID_TN}_{stationNumber}", ref obj))
                {
                    carryID = obj.Obj2String();
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{carryID_TN}_{stationNumber}为{carryID}");
                }
                else
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{carryID_TN}_{stationNumber}失败");
                }

                #endregion 读载具码

                #region 解绑

                int checkInResult = 1;//mes校验结果
                (bool, string) response = SetHelper.mesManager.CarrierBind(carryID.GetCarrierBindModel(iNumber, enumBindType), iNumber).Result;
                checkInResult = response.Item1 ? (response.Item2 != "" ? 1 : 2) : 2;//1成功2失败
                Constant.ListMesMessage.ShowInfoQueue($"{stationName}  {carryID}--产品解绑结果：{response.Item1},消息：{response.Item2}");
                string SN = response.Item2;

                #endregion 解绑

                #region 判断结果发送PLC

                bool result = false;//发plc结果
                result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productSN_TN}_{stationNumber}", SN);
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName}  {carryID}--产品解绑 {productSN_TN}_{stationNumber}写{SN}{(result ? "成功" : "失败")}");
                result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{result_TN}_{stationNumber}", checkInResult);
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName}--{result_TN}_{stationNumber}写{checkInResult}{(result ? "成功" : "失败")}");

                #endregion 判断结果发送PLC

                flag = checkInResult == 1;
            }

            #endregion 解绑

            #region 绑定

            else
            {
                #region 读载具码

                object obj = new object();
                string carryID = "";
                if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{carryID_TN}_{stationNumber}", ref obj))
                {
                    if (carryID_TN == "滴漆载具码" || carryID_TN == "工装SN")
                        if (stationName.ToUpper().Contains("OP1200") || stationName.ToUpper().Contains("OP1331"))
                        {
                            carryID = SetHelper.NowMaterialCode[iNumber];
                        }
                        else
                        {
                            carryID = obj.Obj2String();
                        }
                    else
                    {
                        //int ID = obj.Obj2Int();
                        //carryID = $"CSF-STA-01-MES-{ID:D3}";
                        carryID = obj.Obj2String();
                    }
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{carryID_TN}_{stationNumber}为{carryID}");
                }
                else
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{carryID_TN}_{stationNumber}失败");
                }

                #endregion 读载具码

                #region 读SN

                string SN = directProductSN ?? "";
                if (!string.IsNullOrWhiteSpace(SN))
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 使用扫描到的产品SN为{SN}");
                }
                else if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{productSN_TN}_{stationNumber}", ref obj))
                {
                    SN = obj.Obj2String();
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{productSN_TN}_{stationNumber}为{SN}");
                }
                else
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{productSN_TN}_{stationNumber}失败");
                }

                #endregion 读SN

                #region 绑定

                int checkInResult = 1;//mes校验结果
                (bool, string) response = SetHelper.mesManager.CarrierBind(carryID.GetCarrierBindModel(iNumber, enumBindType, SN), iNumber).Result;
                checkInResult = response.Item1 ? 1 : 2;//1成功2失败
                Constant.ListMesMessage.ShowInfoQueue($"{stationName} {carryID}--产品绑定结果：{response.Item1},消息：{response.Item2},产品码{SN}");

                #endregion 绑定

                #region 判断结果发送PLC

                bool result = false;//发plc结果
                result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{result_TN}_{stationNumber}", checkInResult);
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {carryID} 产品绑定--{result_TN}_{stationNumber}写{checkInResult}{(result ? "成功" : "失败")}");

                #endregion 判断结果发送PLC

                flag = checkInResult == 1;
            }

            #endregion 绑定

            return flag;
        }
    }
}