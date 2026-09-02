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
        /// 校验设置的参数-由PLC触发
        /// </summary>
        public async void UploadGetParam(string number)
        {
            int iNumber = Convert.ToInt32(number) - 1;
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;

            object obj = new object();
            string version = "";

            if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, "设定参数版本_" + number, ref obj))
            {
                version = obj.Obj2String();
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到参数版本为{version}");
            }
            else
            {
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读取参数版本失败");
            }

            object data = new object();

            int getParaResult = 1;
            //从设定参数组中获取参数
            var dic = SetHelper.siemens.DicDataItems[PLCGroupName.GetParaGroup.ToString()];
            dic = dic.Where(it => it.Key.Contains("_" + number)).ToDictionary(it => it.Key, it => it.Value);

            List<ParaList> paraLists = new List<ParaList>();

            //获取ParaList
            if (dic.Count != 0)
            {
                List<string> TagNameList = dic.Keys.ToList();
                List<DataItem> TagValueList = dic.Values.ToList();
                var dataItems = dic.Select(x => x.Value).ToArray();
                if (!SetHelper.siemens.ReadItems(dataItems, ref data))
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读取设定参数数据失败！");
                }
                if (data is object[] datarray)
                {
                    for (int i = 0; i < datarray.Length; i++)
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{TagNameList[i]}为{datarray[i]}");
                        PLCTag tag = SetHelper.PLCSetting.ListGroup.FirstOrDefault(x => x.GroupType == PLCGroupName.GetParaGroup.ToString())?.ListTag.FirstOrDefault(x => TagNameList[i].Contains(x.TagName));

                        ParaList para_Info = new ParaList()
                        {
                            ParaItem = TagNameList[i].Substring(0, TagNameList[i].LastIndexOf('_')),
                            Value = datarray[i].ToString(),
                            Up = tag.UpLimit.ToString(),
                            Down = tag.LowLimit.ToString()
                        };
                        paraLists.Add(para_Info);
                    }
                }
            }
            else
            {
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 设定参数组数据获取失败！");
            }

            List<Para_Info> paraInfo = new List<Para_Info>
            {
                new Para_Info() { ParaREV = version, ParaList = paraLists.ToArray() }
            };

            //上传MES参数
            (bool, string, string) response = await SetHelper.mesManager.GetParaCheck(paraInfo.GetGetParaModel(iNumber), iNumber);
            string msg = $"{stationName} 设定参数上报结果：{response.Item1}\r\n\r\nMES返回信息：{response.Item2}\r\n\r\nnMES返回完整信息:\r\n{response.Item3}";
            Constant.ListMesMessage.ShowInfoQueue(msg);

            #region 给PLC发送完成信号

            getParaResult = response.Item1 ? 1 : 2;
            bool result = false;
            result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, "设定参数上报结果_" + number, getParaResult);
            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 设定参数结果写{getParaResult},{(result ? "成功" : "失败")}");

            #endregion 给PLC发送完成信号

            if (!response.Item1)
            {
                await Application.Current.Dispatcher.BeginInvoke(() =>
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
        }
    }
}