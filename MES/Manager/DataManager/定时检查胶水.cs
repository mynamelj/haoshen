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
        /// 定时检查胶水站缺胶状态，并上传MES
        /// </summary>
        public void GetGlueShortage()
        {
            Task.Run(async () =>
            {
                Stopwatch sw = new Stopwatch();
                sw.Restart();
                while (true)
                {
                    Thread.Sleep(10);
                    try
                    {
                        var mes = SetHelper.MesSetting.ListGroup.FirstOrDefault(x => x.IsGlueStation == "1");
                        if (mes == null)
                        {
                            continue;
                        }

                        var number = SetHelper.MesSetting.ListGroup.IndexOf(mes);

                        object obj = new object();
                        bool result = SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, "缺胶_" + (number + 1), ref obj);
                        bool shortage = obj.ObjToBool();
                        if (!shortage)
                        {
                            Thread.Sleep(5 * 1000);
                        }
                        else
                        {
                            var response = await SetHelper.mesManager.GlueOnOrOffLine(number.GetGlueShortageModel(), number);
                            Thread.Sleep(5 * 60 * 1000);
                        }
                    }
                    catch (Exception ex)
                    {
                        Constant.ListMesMessage.ShowInfoQueue(ex.ToString(), true);
                    }
                }
            });
        }
    }
}