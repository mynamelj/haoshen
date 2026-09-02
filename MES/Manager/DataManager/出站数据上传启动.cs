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
        /// 数据上传
        /// </summary>
        /// <param name="stationNumber"></param>
        /// <returns></returns>
        public bool DataCollectoin(string stationNumber, string materialCode_TN = "产品SN")
        {
            bool flag = false;
            int iNumber = Convert.ToInt32(stationNumber) - 1;
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;

            #region 读SN

            object obj = new object();
            string SN = "";
            if (SetHelper.siemens.ReadItem(PLCGroupName.WriteGroup, $"{materialCode_TN}_{stationNumber}", ref obj))
            {
                SN = obj.Obj2String();
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{materialCode_TN}_{stationNumber}为{SN}");
            }
            else
            {
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{materialCode_TN}_{stationNumber}失败");
            }

            #endregion 读SN

            object data = new object();
            int checkOutResult = 1;
            List<DCData> dcInfoList = new List<DCData>();
            List<CompList> compList = new List<CompList>();

            var dic = SetHelper.siemens.DicDataItems[PLCGroupName.DataCollectionGroup.ToString()];//<TagName,DataItem>
                                                                                                  //读取对应工位的参数
            dic = dic.Where(it => it.Key.Contains("_" + stationNumber)).ToDictionary(it => it.Key, it => it.Value);
            if (dic.Count != 0)
            {
                List<string> TagNameList = dic.Keys.ToList();
                var dataItems = dic.Select(x => x.Value).ToArray();
                if (!SetHelper.siemens.ReadItems(dataItems, ref data))
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读取DataCollection数据失败！");
                }
                if (data is object[] datarray)
                {
                    for (int i = 0; i < datarray.Length; i++)
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"DataCollectoin:{stationName} 读到{TagNameList[i]}为{datarray[i]}");

                        DCData dC_Info = new DCData()
                        {
                            Item = TagNameList[i].Substring(0, TagNameList[i].LastIndexOf('_')),//去掉下划线
                            Value = datarray[i].ToString(),
                        };
                        dcInfoList.Add(dC_Info);
                    }
                }
            }

            #region 数据收集上传

            int checkInResult = 1;//mes校验结果
            (bool, string) response = SetHelper.mesManager.DataCollection(SN.GetDataCollectionModel(dcInfoList.ToArray(), compList.ToArray(), iNumber), iNumber).Result;
            checkInResult = response.Item1 ? 1 : 2;//1成功2失败
            Constant.ListMesMessage.ShowInfoQueue($"{stationName} {SN}--数据上传结果：{response.Item1},消息：{response.Item2},产品码{SN}");

            #endregion 数据收集上传

            #region 判断结果发送PLC

            bool result = false;//发plc结果
            result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, "数据上传结果_" + stationNumber, checkInResult);
            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {SN}--数据上传结果{checkInResult}写入{(result ? "成功" : "失败")}");

            #endregion 判断结果发送PLC

            flag = response.Item1;
            return flag;
        }
    }
}