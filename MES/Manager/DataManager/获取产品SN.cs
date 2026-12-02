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
        /// 获取产品SN
        /// </summary>
        /// <param name="stationNumber"></param>
        public async void SNRelease(string stationNumber, string tray_TN = "载具码", string productSn_TN = "产品SN", string checkInResult_TN = "产品进站结果", string printSn_TN = "打标SN")
        {
            int iNumber = Convert.ToInt32(stationNumber) - 1;
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;

            #region 读载具、SN

            object obj = new object();
            string carryID = "";
            if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{tray_TN}_{stationNumber}", ref obj))
            {
                //int ID = obj.Obj2Int();
                //carryID = $"CSF-STA-01-MES-{ID:D3}";
                carryID=obj.Obj2String();
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{tray_TN}为{carryID}");
            }
            else
            {
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{tray_TN}失败");
            }
            string SN = "";
            if (SetHelper.siemens.ReadItem(PLCGroupName.WriteGroup, $"{productSn_TN}_{stationNumber}", ref obj))
            {
                SN = obj.Obj2String();
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{productSn_TN}_{stationNumber}为{SN}");
            }
            else
            {
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{productSn_TN}__{stationNumber}失败");
            }

            #endregion 读载具、SN

            #region 获取数据

            int checkInResult = 1;//mes获取结果
            bool result = false;//发plc
            (bool, string, string, string) response = await SetHelper.mesManager.SNRelease(SN.SNReleaseModel(iNumber, carryID), iNumber);
            string msg = $"{stationName} {SN}--获取产品SN结果：{(response.Item1 ? "成功" : "失败")},\r\n\r\nMES反馈的消息：{response.Item2}\r\n\r\nMES反馈完整消息:\r\n{response.Item3}";
            Constant.ListMesMessage.ShowInfoQueue(msg);
            checkInResult = response.Item1 ? 1 : 2;//1成功2失败
            if (response.Item1)
            {
                Constant.ListMesMessage.ShowInfoQueue($"{stationName} {SN}--获取产品SN：{(response.Item1 ? "成功" : "失败")},消息：{response.Item2},定子SN：{response.Item4},铁芯SN：{SN}");
                //判断结果发送PLC
                //result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{printSn_TN}_{stationNumber}", response.Item4);
                result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{printSn_TN}_{stationNumber}", response.Item4);

                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {SN}--写{printSn_TN}_{stationNumber}:{response.Item4}{(result ? "成功" : "失败")}");
            }
            else
            {
                result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{stationNumber}", checkInResult);
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {carryID}--{stationName} {checkInResult_TN}_{stationNumber}写{checkInResult}{(result ? "成功" : "失败")}");
            }

            #endregion 获取数据
        }
    }
}