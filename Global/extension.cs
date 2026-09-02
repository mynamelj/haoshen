using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;

namespace Global
{
    public static class extension
    {
        public static string logmainpath = Environment.CurrentDirectory + "\\log\\";

        static object lockobj = new object();
        public static void ShowInfoQueue(this ConcurrentQueue<Msg> ListMessage, string msg, bool isShow = true, string name = "log", bool result = false)
        {
            lock (lockobj)
            {
                var logFilePath = $"{logmainpath}{name}-{System.DateTime.Now.ToString("yyyy-MM-dd")}.txt";
                Directory.CreateDirectory(logmainpath);
                if (!File.Exists(logFilePath)) File.Create(logFilePath).Close();
                File.AppendAllText(logFilePath, $"{System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss fff")}：{msg}\r\n");
                if (isShow)
                {
                    Msg Msg = new Msg();
                    if (ListMessage.Count >= 100)
                    {
                        ListMessage.TryDequeue(out Msg);
                    }

                    var msgModel = new Msg() { Info = msg };
                    if (msg.Contains("产品进站结果：False") || msg.Contains("产品出站结果：False") || msg.Contains("产品LinkComp结果：False") || msg.Contains("与设定SN码长度"))
                    {
                        msgModel.FailBrush = Brushes.Red;
                    }
                    msgModel.FailBrush = result ? Brushes.Red : Brushes.Black;
                    ListMessage.Enqueue(msgModel);
                }
            }
        }
    }
}
