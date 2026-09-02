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
        /// 获取重量
        /// </summary>
        /// <param name="stationNumber"></param>
        public async void GetWeight(string stationNumber, string productSn_TN = "产品SN", string weight_TN = "重量")
        {
            int iNumber = Convert.ToInt32(stationNumber) - 1;
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;

            #region 读SN

            object obj = new object();
            string SN = "";
            if (SetHelper.siemens.ReadItem(PLCGroupName.WriteGroup, $"{productSn_TN}_{stationNumber}", ref obj))
            {
                SN = obj.Obj2String();
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{productSn_TN}_{stationNumber}为{SN}");
            }
            else
            {
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{productSn_TN}_{stationNumber}失败");
            }

            #endregion 读SN

            #region 获取数据

            int checkInResult = 1;//mes校验结果
            (bool, string, string) response = await SetHelper.mesManager.CarrierCheck(SN.GetCarrierCheckModel(iNumber), iNumber);
            checkInResult = response.Item1 ? 1 : 2;//1成功2失败
            Constant.ListMesMessage.ShowInfoQueue($"{stationName} {SN}--获取重量结果：{response.Item1},消息：{response.Item2},重量：{response.Item3},产品码{SN}");

            #endregion 获取数据

            #region 判断结果发送PLC

            bool result = false;//发plc结果
            result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{weight_TN}_{stationNumber}", response.Item3.ObjToFloat());
            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {SN}--{weight_TN}_{stationNumber}写{response.Item3.ObjToFloat()}{(result ? "成功" : "失败")}");

            #endregion 判断结果发送PLC
        }
    }
}