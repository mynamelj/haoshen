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
        public Task DeleteLocalLog()
        {
            try
            {
                DateTime dateTime = DateTime.Now;

                string path = SetHelper.logmainpath;
                if (!Directory.Exists(path)) return Task.CompletedTask;
                if (!path.EndsWith("\\"))
                {
                    path = path + "\\";
                }
                path = path + "\\";

                DirectoryInfo directoryInfo = new DirectoryInfo(path);
                System.IO.FileInfo[] fileInfos = directoryInfo.GetFiles();
                foreach (var file in fileInfos)
                {
                    double days = (dateTime - file.CreationTime).TotalDays;
                    if (days >= SetHelper.MesSetting.ListGroup[0].PictureSaveTime)
                    {
                        file.Delete();
                    }
                }
            }
            catch (Exception ex)
            {
                Constant.ListMesMessage.ShowInfoQueue($"删除超时日志异常：{ex.ToString()}", false);
            }

            return Task.CompletedTask;
        }

        public Task DeleteLocalMesLog()
        {
            try
            {
                string path = "D:\\MESLOG\\";

                if (!Directory.Exists(path)) return Task.CompletedTask;

                DirectoryInfo directoryInfo = new DirectoryInfo(path);
                DirectoryInfo[] yearInfos = directoryInfo.GetDirectories();

                DateTime dateTime = DateTime.Now;

                foreach (var year in yearInfos)
                {
                    string pathy = path + year + "\\";
                    DirectoryInfo directoryInfomonth = new DirectoryInfo(pathy);
                    DirectoryInfo[] monthInfos = directoryInfomonth.GetDirectories();
                    if (monthInfos.Count() == 0)
                    {
                        year.Delete(true);
                        continue;
                    }
                    foreach (var month in monthInfos)
                    {
                        string pathm = path + year + "\\" + month + "\\";
                        DirectoryInfo directoryInfday = new DirectoryInfo(pathm);
                        DirectoryInfo[] dayInfos = directoryInfday.GetDirectories();
                        if (dayInfos.Count() == 0)
                        {
                            month.Delete(true);
                            continue;
                        }
                        foreach (var day in dayInfos)
                        {
                            string dt = $"{year}-{month}-{day} 00:00:00";
                            double days = (dateTime - dt.Obj2DateTime()).TotalDays;
                            if (days >= SetHelper.MesSetting.ListGroup[0].PictureSaveTime)
                            {
                                day.Delete(true);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Constant.ListMesMessage.ShowInfoQueue($"删除超时mes日志异常：{ex.ToString()}", false);
            }
            return Task.CompletedTask;
        }
    }
}