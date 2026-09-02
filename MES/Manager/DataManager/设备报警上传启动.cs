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
        /// 报警上传
        /// </summary>
        /// <param name="number"></param>
        public void AlarmUpload(string number)
        {
            try
            {
                int iNumber = Convert.ToInt32(number) - 1;

                string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;
                UploadStatusAlarmInfo(0, iNumber, true);
            }
            catch (Exception ex)
            {
                Constant.ListPLCMessage.ShowInfoQueue($"报警信息上传出错--{ex.ToString()}");
            }
        }
    }
}