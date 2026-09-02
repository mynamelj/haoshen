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
        /// OEE数据收集
        /// </summary>
        /// <param name="number"></param>
        /// <returns></returns>
        public bool OEEDataCollection(string number, string tray_TN = "载具码")
        {
            bool flag = false;
            int iNumber = Convert.ToInt32(number) - 1;
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;
            try
            {
                string SN = SetHelper.NowProductCode;
                object obj = new object();
                string carryID = "";

                if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{tray_TN}_{number}", ref obj))
                {
                    carryID = obj.Obj2String();
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{tray_TN}为{carryID}");
                }
                else
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{tray_TN}失败");
                    //return;
                }

                #region 读取产品需要上传MES的数据

                object data = new object();
                int oeeResult = 1;
                List<OeeInfo> oeeInfoList = new List<OeeInfo>();
                var dic = SetHelper.siemens.DicDataItems[PLCGroupName.OeeGroup.ToString()];

                //读取对应工位的oee参数
                //循环时间 552  设定CT 556 稼动率 560 抛料率 564 抛料数量 568
                //有些工位螺栓有2-3种批次号，有的工位是垫片+螺栓两种批次号
                //需要分工位讨论（5.16日加）
                dic = dic.Where(it => it.Key.Contains("_" + number)).ToDictionary(it => it.Key, it => it.Value);
                if (dic.Count != 0)
                {
                    List<string> TagNameList = dic.Keys.ToList();

                    //string json = File.ReadAllText(SetHelper.materialpath);
                    // List<MaterailModel> materails = SetHelper.ReadSys<List<MaterailModel>>(SetHelper.materialpath);

                    var dataItems = dic.Select(x => x.Value).ToArray();//PLC点位信息

                    if (!SetHelper.siemens.ReadItems(dataItems, ref data))
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读取OEE数据失败！");
                    }
                    if (data is object[] datarray)
                    {
                        for (int i = 0; i < datarray.Length; i++)
                        {
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到OEE参数:{TagNameList[i]}为{datarray[i]}");
                            OeeInfo dC_Info = new OeeInfo()
                            {
                                Item = TagNameList[i].Substring(0, TagNameList[i].LastIndexOf('_')),//去掉下划线
                                Value = datarray[i].ToString()
                            };

                            oeeInfoList.Add(dC_Info);
                        }
                    }
                }

                #endregion 读取产品需要上传MES的数据

                #region 数据上传MES

                (bool, string, string) response = SetHelper.mesManager.OEEDataCollect(oeeInfoList.GetOEEModel(carryID, iNumber), iNumber).Result;
                string msg = $"{stationName} 载具码:{carryID} \r\n\r\n OEE数据收集结果：{response.Item1},\r\n\r\nMES返回消息：{response.Item2}\r\n\r\nMES返回完整信息:\r\n{response.Item3}";
                Constant.ListMesMessage.ShowInfoQueue(msg);
                oeeResult = response.Item1 ? 1 : 2;

                #endregion 数据上传MES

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

                // GetOEEDataAsync(carryID);
            }
            catch (Exception ex)
            {
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 产品OEE数据收集出错--{ex.ToString()}");
            }
            return flag;
        }

        public async Task GetOEEDataAsync(string carryid)
        {
            try
            {
                double time = (SetHelper.DateEnd - SetHelper.DateStart).TotalSeconds;
                object data = new object();
                List<OeeInfo> dcInfoList = new List<OeeInfo>();
                dcInfoList.Add(new OeeInfo() { Item = "Cycle_Time", Value = time.Obj2String() });
                dcInfoList.Add(new OeeInfo() { Item = "Eq_Active_Rate", Value = "100%" });
                dcInfoList.Add(new OeeInfo() { Item = "Takt_Time", Value = time.Obj2String() });
                dcInfoList.Add(new OeeInfo() { Item = "TossingCOLLECTION", Value = "0" });
                //(bool, string) reuslt = await SetHelper.mesManager.EQOEE(dcInfoList.GetOEEModel(carryid));
                // Constant.ListMesMessage.ShowInfoQueue($"OEE上传结果：{reuslt.Item1},消息：{reuslt.Item2}");
            }
            catch (Exception ex)
            {
                Constant.ListMesMessage.ShowInfoQueue(ex.ToString());
            }
        }
    }
}