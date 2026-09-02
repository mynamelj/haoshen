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
        /// 通过MES获取产品型号
        /// </summary>
        /// <param name="Number"></param>
        /// <returns>（接口调用结果，产品型号）</returns>
        public (bool, int) GetProductFromMES(string number, string productType_TN = "MES机型信息", string productResult_TN = "产品型号结果")
        {
            string stationName = SetHelper.StationNumber.numberGroups[Convert.ToInt32(number) - 1].Name;
            int iNumber = Convert.ToInt32(number) - 1;
            (bool, int) res = (false, 0);
            string message = "";
            try
            {
                var response = SetHelper.mesManager.ChangeProductType(iNumber.GetChangeProductTypeModel(), iNumber).Result;
                if (response.Item1)//MES返回成功
                {
                    string[] result = response.Item2.Split(',');
                    if (result.Length == 3)//返回的信息规则正常
                    {
                        var productType = SetHelper.products.FirstOrDefault(x => x.ProductName == result[1].ToString());
                        if (productType != null)//与本地配置的产品型号能匹配上
                        {
                            res.Item1 = response.Item1;
                            res.Item2 = productType.ProductID;
                            message = $"获取产品型号成功:{response.Item2}，产品型号：{result[1]}";

                            SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productType_TN}_{number}", res.Item2);
                            SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productResult_TN}_{number}", res.Item1);
                        }
                        else
                        {
                            message = $"未匹配到产品型号:{result[1]}";
                        }
                    }
                    else
                    {
                        message = "获取产品型号时，MES返回信息规则不符";
                    }
                }
                else
                {
                    message = $"获取产品型号失败:{response.Item3 ?? ""}";
                }
                Constant.ListMesMessage.ShowInfoQueue(message);
                //6.8新增
                if (stationName.ToUpper().Contains("OP1030")|| stationName.ToUpper().Contains("OP1070") || stationName.ToUpper().Contains("OP1230") || stationName.ToUpper().Contains("OP1280") || stationName.ToUpper().Contains("OP1300") || stationName.ToUpper().Contains("OP1331") || stationName.ToUpper().Contains("OP1400"))
                {
                    ChangeProductType(res.Item2, number.Obj2Int());
                }
                //校验失败了
                if (!response.Item1)
                {
                    Application.Current.Dispatcher.BeginInvoke(() =>
                   {
                       if (SetHelper.IsMsgWindowOpen)
                       {
                           popupWindow.Close();
                       }
                       popupWindow = new PopupWindow(message);
                       popupWindow.Show();
                   });
                }
            }
            catch (Exception ex)
            {
                Constant.ListMesMessage.ShowInfoQueue(ex.ToString());
            }
            return res;
        }
    }
}