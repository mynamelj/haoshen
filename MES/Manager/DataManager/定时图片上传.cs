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
using System.Net;
using System.Text.RegularExpressions;
using System.Windows;
using static MES.Extension;
using DateTime = System.DateTime;

namespace MES.Manager
{
    public partial class DataManager
    {
        /// <summary>
        /// 定时图片上传
        /// </summary>
        public void PictureUploadAsync()
        {
            Task.Run(async () =>
            {
                while (true)
                {
                    try
                    {
                        //本地图片命名规则
                        //Original/Detection_SN_该SN的第几张图片_1/2
                        //前面随便加本地地址
                        DateTime dtNow = DateTime.Now;
                        List<string> strings = new List<string>() { "OK", "NG" };

                        //分别传递各个工位的图片 每个工位找对应的
                        for (int i = 0; i < SetHelper.StationNumber.numberGroups.Count; i++)
                        {
                            var mesSetting = SetHelper.MesSetting.ListGroup[i];
                            if (string.IsNullOrWhiteSpace(SetHelper.FtpSetting.Host) || string.IsNullOrWhiteSpace(SetHelper.FtpSetting.UserName) || string.IsNullOrWhiteSpace(SetHelper.FtpSetting.Password)) continue;

                            string ccdNmuber = mesSetting.CCDNumber;
                            //分别传OK和NG的图片
                            foreach (var item in strings)
                            {
                                int count = 1;
                                string SN = "";

                                string ftpPath = $"ftp://{SetHelper.FtpSetting.Host.TrimEnd('/')}" +
                                                 $"/Stator/{dtNow:yyyyMM}/{dtNow:dd}/FA01/{mesSetting.StationID}/{mesSetting.MachineID}/{item}";
                                //原图片地址
                                string path = $"{SetHelper.MesSetting.ListGroup[i].PictureFilePath}{item}\\";
                                //已经上传的图片地址
                                string uploadedpath = $"{SetHelper.MesSetting.ListGroup[i].PictureUploadedFilePath}{item}\\";
                                if (!Directory.Exists(path))
                                {
                                    Directory.CreateDirectory(path);
                                }
                                if (!Directory.Exists(uploadedpath))
                                {
                                    Directory.CreateDirectory(uploadedpath);
                                }
                                //从本地文件夹中获取图片，每次最多只获取1张
                                var DirectoryList = Directory.GetFiles(path).Where(x => (x.EndsWith(".jpeg") || (x.EndsWith(".jpg") || x.EndsWith(".bmp") || x.EndsWith(".png")))).Take(1).ToList();
                                List<string> fileList = new List<string>();

                                //完整路径
                                DirectoryList.ForEach((x) =>
                                {
                                    fileList.Add(new System.IO.FileInfo(x).Name);
                                });

                                //var t = new DirectoryInfo(path).GetFiles("*").Where(x => (x.Name.EndsWith(".jpg") || x.Name.EndsWith(".bmp") || x.Name.EndsWith(".png"))).Select(x => x.Name).ToList();
                                if (fileList.Count == 0) continue;

                                List<Mes.Request.SNList> snlists = new List<Mes.Request.SNList>();
                                Dictionary<string, List<FileInfos>> fileinfos = new Dictionary<string, List<FileInfos>>();
                                Dictionary<string, string> localNetName = new Dictionary<string, string>();

                                foreach (var picture in fileList)
                                {
                                    #region 文件名解析

                                    int ccdNo = 1;
                                    string type = PictureType.Original.ToString();
                                    string[] ListPictureData = picture.Split('_').ToArray();
                                    if (ListPictureData.Length == 3)
                                    {//Original_123_1.jpg
                                        type = ListPictureData[0].ToString();//Original Detection
                                        SN = ListPictureData[1];//进站后获取的
                                        count = ListPictureData[2].Split('.').FirstOrDefault().Obj2Int();//同一个sn下的第多少个 1，2，3
                                    }
                                    else if (ListPictureData.Length == 4)
                                    {//Original_123_1_1.jpg
                                        type = ListPictureData[0].ToString();
                                        SN = ListPictureData[1];
                                        ccdNo = ListPictureData[2].Obj2Int();//可能有多个相机，则要区分
                                        count = ListPictureData[3].Split('.').FirstOrDefault().Obj2Int();
                                        if (ccdNo != Convert.ToInt32(ccdNmuber) && Convert.ToInt32(ccdNmuber) != 0)//如果不是这个工站的则不上传。如果设置为0，则默认上传到这个工站
                                        {
                                            continue;
                                        }
                                    }
                                    else
                                    {
                                        Constant.ListMesMessage.ShowInfoQueue($"图片命名不符合规约,文件夹：{item}图片名字：{picture}");
                                        continue;
                                    }
                                    if (SN == "")
                                    {
                                        Constant.ListMesMessage.ShowInfoQueue($"图片命名不符合规约,文件夹：{item}图片名字：{picture}");
                                        continue;
                                    }
                                    //count = fileinfos.Count(x => x.Key == SN) + 1;

                                    #endregion 文件名解析

                                    #region 拼接MES端文件名，放到集合中

                                    //拼接新的上传文件的文件名
                                    if (type == "Dection")
                                    {
                                        type = "Detection";
                                    }
                                    else if (type == "Origional")
                                    {
                                        type = "Original";
                                    }
                                    var jpg = new FileInfos()
                                    {
                                        //yyyyMMdd_StationID_Result_MMdd_HHmmss_MachineID_穴位_Original/Detection_SN_该SN的第几张图片
                                        FileName = $"{dtNow.ToString("yyyyMMdd")}_{SetHelper.MesSetting.ListGroup[i].StationID}_{item}_{SN}_{dtNow.ToString("MMdd")}_{dtNow.ToString("HHmmss")}_{SetHelper.MesSetting.ListGroup[i].MachineID}_01_{type}_{count}.jpg",
                                        FilePath = ftpPath,
                                    };

                                    //如果是同一个SN则放到一个fileinfos中上传
                                    if (fileinfos.ContainsKey(SN))
                                    {
                                        fileinfos[SN].Add(jpg);
                                    }
                                    else
                                    {
                                        List<FileInfos> files = new List<FileInfos>();
                                        files.Add(jpg);
                                        fileinfos.Add(SN, files);
                                    }

                                    #endregion 拼接MES端文件名，放到集合中

                                    #region 本地文件名称和mes组合文件名绑定

                                    if (picture != null && localNetName.ContainsKey(picture))
                                    {
                                        localNetName[picture] = jpg.FileName;
                                    }
                                    else
                                    {
                                        localNetName.Add(picture, jpg.FileName);
                                    }

                                    #endregion 本地文件名称和mes组合文件名绑定
                                }

                                #region 文件转移到本地已上传文件夹后上传到映射盘

                                if (fileinfos.Count == 0) continue;

                                //if (response.Item1)
                                //{
                                foreach (var name in fileList)
                                {
                                    Thread.Sleep(1000);
                                    var file = DirectoryList.FirstOrDefault(x => x.Contains(name));
                                    if (file != null)
                                    {
                                        string netName = "";
                                        if (localNetName.TryGetValue(name, out netName) && !string.IsNullOrEmpty(netName))
                                        {
                                            string uploadedfilepath = $"{SetHelper.MesSetting.ListGroup[i].PictureUploadedFilePath}{item}\\{(netName ?? name)}";
                                            if (!Directory.Exists(uploadedpath))
                                            {
                                                Directory.CreateDirectory(uploadedpath);
                                            }

                                            CreateFtpDirectory(ftpPath, new NetworkCredential(SetHelper.FtpSetting.UserName, SetHelper.FtpSetting.Password));
                                            UploadFtpFile($"{ftpPath}/{Uri.EscapeDataString(netName ?? name)}", file, new NetworkCredential(SetHelper.FtpSetting.UserName, SetHelper.FtpSetting.Password));

                                            if (File.Exists(uploadedfilepath))
                                            {
                                                File.Delete(uploadedfilepath);
                                            }
                                            File.Move(file, uploadedfilepath);
                                        }
                                    }
                                }
                                //}

                                #endregion 文件转移到本地已上传文件夹后上传到映射盘

                                #region 上传MES

                                snlists = fileinfos.Select(x => new Mes.Request.SNList()
                                {
                                    SN = x.Key,
                                    FileInfo = x.Value.ToArray()
                                }).ToList();

                                FileUploadModel model = new FileUploadModel()
                                {
                                    Line = SetHelper.MesSetting.ListGroup[i].Line,
                                    MachineID = SetHelper.MesSetting.ListGroup[i].MachineID,
                                    OPID = SetHelper.MesSetting.ListGroup[i].OPID,
                                    StationID = SetHelper.MesSetting.ListGroup[i].StationID,
                                    SNList = snlists.ToArray()
                                };

                                (bool, string) response = await SetHelper.mesManager.FileUpLoad(model, i);

                                #endregion 上传MES

                                #region 清除超时图片

                                DeleteLocalPicture();

                                #endregion 清除超时图片

                                Constant.ListMesMessage.ShowInfoQueue($"图片上传结果：{response.Item1},消息：{response.Item2}");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Constant.ListMesMessage.ShowInfoQueue($"图片上传失败：{ex.ToString()}", false, "ex");
                    }
                    Thread.Sleep(1000 * 3);
                }
            });
        }

        /// <summary>
        /// 删除本地图片，根据设定的保存时间，删除超过保存时间的图片，避免磁盘占满
        /// </summary>
        /// <returns></returns>
        public Task DeleteLocalPicture()
        {
            try
            {
                DateTime dateTime = DateTime.Now;
                List<string> strings = new List<string>() { "OK", "NG" };
                for (int i = 0; i < SetHelper.StationNumber.numberGroups.Count; i++)
                {
                    List<string> Paths = new List<string>() { SetHelper.MesSetting.ListGroup[i].PictureFilePath, SetHelper.MesSetting.ListGroup[i].PictureUploadedFilePath };
                    foreach (var itempath in Paths)
                    {
                        foreach (var item in strings)
                        {
                            string path = itempath;

                            if (!path.EndsWith("\\"))
                            {
                                path = path + "\\";
                            }
                            path = path + item + "\\";

                            DirectoryInfo directoryInfo = new DirectoryInfo(path);
                            System.IO.FileInfo[] fileInfos = directoryInfo.GetFiles();
                            foreach (var file in fileInfos)
                            {
                                double days = (dateTime - file.CreationTime).TotalDays;
                                if (days >= SetHelper.MesSetting.ListGroup[i].PictureSaveTime)
                                {
                                    file.Delete();
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Constant.ListMesMessage.ShowInfoQueue($"删除超时图片异常：{ex.ToString()}", false);
            }
            return Task.CompletedTask;
        }

        private static void CreateFtpDirectory(string ftpPath, NetworkCredential credential)
        {
            Uri uri = new Uri(ftpPath);
            string currentPath = $"{uri.Scheme}://{uri.Authority}";
            foreach (string segment in uri.Segments.Skip(1))
            {
                currentPath += "/" + segment.TrimEnd('/');
                FtpWebRequest request = (FtpWebRequest)WebRequest.Create(currentPath);
                request.Credentials = credential;
                request.Method = WebRequestMethods.Ftp.MakeDirectory;
                request.UseBinary = true;
                request.UsePassive = true;

                try
                {
                    using FtpWebResponse response = (FtpWebResponse)request.GetResponse();
                }
                catch (WebException ex) when (ex.Response is FtpWebResponse response && response.StatusCode == FtpStatusCode.ActionNotTakenFileUnavailable)
                {
                    response.Close();
                }
            }
        }

        private static void UploadFtpFile(string ftpFilePath, string localFilePath, NetworkCredential credential)
        {
            FtpWebRequest request = (FtpWebRequest)WebRequest.Create(ftpFilePath);
            request.Credentials = credential;
            request.Method = WebRequestMethods.Ftp.UploadFile;
            request.UseBinary = true;
            request.UsePassive = true;

            using FileStream localFile = File.OpenRead(localFilePath);
            request.ContentLength = localFile.Length;
            using Stream requestStream = request.GetRequestStream();
            localFile.CopyTo(requestStream);
            using FtpWebResponse response = (FtpWebResponse)request.GetResponse();
        }
    }
}