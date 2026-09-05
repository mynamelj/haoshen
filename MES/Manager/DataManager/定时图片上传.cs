using Global;
using MES.Comm;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace MES.Manager
{
    public partial class DataManager
    {
        /// <summary>共享源图只读，按原文件名上传 FTP，不调用 MES 图片接口。</summary>
        public void PictureUploadAsync()
        {
            Task.Run(async () =>
            {
                var uploader = new SharedImageFtpUploader();
                DateTime nextCleanup = DateTime.MinValue;
                Constant.ListMesMessage.ShowInfoQueue("[图片上传] 后台任务已启动，每3秒扫描一次");
                while (true)
                {
                    try
                    {
                        var stations = SetHelper.MesSetting.ListGroup.ToArray();
                        var ftp = SetHelper.FtpSetting;
                        Constant.ListMesMessage.ShowInfoQueue($"[图片上传] 开始扫描，本轮工站数：{stations.Length}");
                        foreach (var station in stations)
                        {
                            try
                            {
                                uploader.UploadStation(station, ftp,
                                    message => Constant.ListMesMessage.ShowInfoQueue(message));
                            }
                            catch (Exception ex)
                            {
                                Constant.ListMesMessage.ShowInfoQueue(
                                    $"[图片上传] 工站 {station.StationID} 扫描失败：{ex.GetType().Name}：{ex.Message}", false, "ex");
                            }
                        }
                        if (DateTime.UtcNow >= nextCleanup)
                        {
                            await DeleteLocalPicture();
                            nextCleanup = DateTime.UtcNow.AddHours(1);
                        }
                    }
                    catch (Exception ex)
                    {
                        Constant.ListMesMessage.ShowInfoQueue(
                            $"[图片上传] 后台任务异常：{ex.GetType().Name}：{ex.Message}", false, "ex");
                    }
                    await Task.Delay(3000);
                }
            });
        }

        /// <summary>只清理本程序归档的本地图片，绝不清理相机共享源目录。</summary>
        public Task DeleteLocalPicture()
        {
            foreach (var station in SetHelper.MesSetting.ListGroup.ToArray())
            {
                try
                {
                    SharedImageFtpUploader.CleanupArchive(station);
                }
                catch (Exception ex)
                {
                    Constant.ListMesMessage.ShowInfoQueue($"清理本地图片归档失败：{ex.Message}", false);
                }
            }
            return Task.CompletedTask;
        }
    }
}
