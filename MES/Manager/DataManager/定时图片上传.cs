using Global;
using MES.Comm;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace MES.Manager
{
    public partial class DataManager
    {
        /// <summary>共享源图只读，FTP成功后将保存的图片地址提交MES。</summary>
        public void PictureUploadAsync()
        {
            Task.Run(async () =>
            {
                var uploader = new SharedImageFtpUploader();
                DateTime nextCleanup = DateTime.MinValue;
                Constant.ListMesMessage.ShowInfoQueue("[图片上传] 后台任务已启动，每轮结束后等待15秒再扫描");
                while (true)
                {
                    try
                    {
                        var stations = SetHelper.MesSetting.ListGroup.ToArray();
                        var ftp = SetHelper.FtpSetting;
                        //Constant.ListMesMessage.ShowInfoQueue($"[图片上传] 开始扫描，本轮工站数：{stations.Length}");
                        for (int stationIndex = 0; stationIndex < stations.Length; stationIndex++)
                        {
                            var station = stations[stationIndex];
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
                            // 源目录暂时不可访问时，也继续补报已经传到FTP的图片。
                            int apiIndex = stationIndex;
                            await uploader.ReportStationAsync(station,
                                model => SetHelper.mesManager.FileUpLoad(model, apiIndex),
                                message => Constant.ListMesMessage.ShowInfoQueue(message));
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
                    await Task.Delay(TimeSpan.FromSeconds(15));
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
