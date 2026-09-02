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
        /// 扫描进站
        /// </summary>
        /// <param name="stationNumber"></param>
        public async void ScanCheckIn(string stationNumber)
        {
            try
            {
                int iNumber = Convert.ToInt32(stationNumber) - 1;
                string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;
                SetHelper.IsRestart[iNumber] = false;

                while (!SetHelper.IsRestart[iNumber])
                {
                    Thread.Sleep(10);

                    if (Application.Current != null)
                    {
                        await Application.Current.Dispatcher.BeginInvoke(() =>
                        {
                            if (!SetHelper.IsOpen[iNumber])
                            {
                                //重新打开，清空条码
                                SetHelper.NowMaterialCode[iNumber] = "";
                                PopupSeqView window;
                                window = new PopupSeqView(stationName, iNumber, "");
                                window.ShowActivated = true;
                                window.WindowStartupLocation = WindowStartupLocation.Manual;
                                window.Top = 400;
                                window.Left = 0;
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
                        ProductCheckIn(stationNumber, "载具码", "产品SN", "产品进站结果", SetHelper.NowMaterialCode[iNumber]);

                        if (CheckInStatus) break;
                        SetHelper.IsRestart[iNumber] = false;
                        SetHelper.NowMaterialCode[iNumber] = "";
                        continue;
                    }
                }
            }
            catch (Exception ex)
            {
            }
        }
    }
}