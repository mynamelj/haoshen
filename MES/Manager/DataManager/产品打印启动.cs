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
        ///  打印
        /// </summary>
        /// <param name="number"></param>
        public async void UploadPrint(string number, string productSn_TN = "产品SN", string printResult_TN = "打印信号发送结果")
        {
            int iNumber = Convert.ToInt32(number) - 1;
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;
            try
            {
                string SN = SetHelper.NowProductCode;

                #region 读产品SN

                object obj = new object();
                if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{productSn_TN}_{number}", ref obj))
                {
                    SN = obj.Obj2String();
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 打印信号发送 读到{productSn_TN}_{number}为{SN}");
                }
                else
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 打印信号发送 读{productSn_TN}_{number}失败");
                }

                #endregion 读产品SN

                int result = 1;

                (bool, string, string) response = await SetHelper.mesManager.CodeSoftPrint(SN.GetCodeSoftPrintModel(iNumber), iNumber);
                string msg = $"{stationName} 打印信号发送结果：{response.Item1},\r\n\r\nMES反馈的消息：{response.Item2}\r\n\r\nMES反馈完整消息:\r\n{response.Item3}";
                Constant.ListMesMessage.ShowInfoQueue(msg);
                result = response.Item1 ? 1 : 2;

                #region 给PLC写完成信号

                bool bResult = false;
                bResult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{printResult_TN}_{number}", result);
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {printResult_TN}_{number}写{result},{(bResult ? "成功" : "失败")}");
                SetHelper.NowProductCode = "";

                #endregion 给PLC写完成信号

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
            catch (Exception ex)
            {
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 打印信号发送失败--{ex.ToString()}");
            }
        }
    }
}