using MES.Manager;
using Settings;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Mes.Request;

namespace PropertyChanged
{
    internal sealed class AddINotifyPropertyChangedInterfaceAttribute : Attribute { }
}

internal static class SharedImageFtpUploaderTests
{
    private static int assertions;
    private static void Check(bool condition, string message)
    {
        if (!condition) { Console.Error.WriteLine("FAIL: " + message); Environment.Exit(1); }
        assertions++;
    }

    private static string Picture(string root, string relative, string content = "picture bytes")
    {
        string path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, content);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-1));
        return path;
    }

    private static int Main(string[] args)
    {
        string work = Path.Combine(Path.GetFullPath(args[0]), Guid.NewGuid().ToString("N"));
        string root = Path.Combine(work, "Image");
        string cache = Path.Combine(work, "cache");
        string archive = Path.Combine(work, "archive");
        var settings = new MesSetting
        {
            PictureFilePath = root, PictureUploadedFilePath = archive,
            StationID = "OP4020Assy", MachineID = "L2-OP4020Assy", CCDNumber = "0"
        };
        var ftp = new FtpSetting { Host = "example.invalid", UserName = "test", Password = "test" };
        var uploaded = new List<string>();
        var logs = new List<string>();
        Action<string, string, NetworkCredential> transfer = (remote, local, credential) =>
        {
            Check(local.StartsWith(cache), "必须从本地缓存上传");
            Check(File.ReadAllText(local) == "picture bytes", "图片内容应保持不变");
            uploaded.Add(remote);
        };
        var uploader = new SharedImageFtpUploader(cache, transfer);
        string originalName = "20260821_OP4020Assy_NG_1033115DJ10100059H946640_0821_142644_L2-OP4020Assy_01_Detection_1.jpg";
        string original = Picture(root, "NG\\" + originalName);
        Picture(root, @"OK\20260821_OP4020Assy_OK_SN002_0821_142648_L2-OP4020Assy_01_Original_1.JPG");
        Picture(root, @"NG\20260821_OP4020Assy_NG_SN003_0821_142706_L2-OP4020Assy_02_Detection_2.png");
        Picture(root, @"NG\20260821_OP4030BoltAssy_NG_SN004_0821_144758_L2-OP4030Assy_01_Detection_1.jpg");
        Picture(root, @"NG\20260821_OP4020Assy_NG_SN005_0821_142711_OTHER-MACHINE_01_Original_1.jpg");
        Picture(root, @"OK\20260821_OP4020Assy_NG_SN006_0821_142711_L2-OP4020Assy_01_Original_1.jpg");
        Picture(root, @"NG\20260832_OP4020Assy_NG_SN007_0832_142711_L2-OP4020Assy_01_Original_1.jpg");
        Picture(root, @"NG\20260821_OP4020Assy_NG_SN008_0821_252711_L2-OP4020Assy_01_Original_1.jpg");
        Picture(root, @"NG\20260821_OP4020Assy_NG_SN009_0821_142711_L2-OP4020Assy_01_Unknown_1.jpg");
        Picture(root, @"NG\WCL12607150003-007_NG_103545952_Compressed.jpg");
        Picture(root, @"PASS\20260821_OP4020Assy_OK_WRONG_0821_142711_L2-OP4020Assy_01_Original_1.jpg");
        Picture(root, @"NG\ignore.txt");
        string empty = Picture(root, @"NG\20260821_OP4020Assy_NG_EMPTY_0821_142711_L2-OP4020Assy_01_Original_1.jpg", "");
        string young = Picture(root, @"NG\20260821_OP4020Assy_NG_YOUNG_0821_142712_L2-OP4020Assy_01_Original_1.jpg");
        File.SetLastWriteTimeUtc(young, DateTime.UtcNow);
        string locked = Picture(root, @"NG\20260821_OP4020Assy_NG_LOCKED_0821_142713_L2-OP4020Assy_01_Original_1.jpg");

        using (var writer = new FileStream(locked, FileMode.Open, FileAccess.Write, FileShare.Read))
        {
            uploader.UploadStation(settings, ftp, logs.Add);
            Check(uploaded.Count == 3, "只上传名称有效且属于当前站名和机台的扁平 OK/NG 图片");
            string currentTarget = $"/Stator/{DateTime.Now:yyyyMM}/{DateTime.Now:dd}/FA01/OP4020Assy/L2-OP4020Assy/";
            Check(uploaded.Contains("ftp://example.invalid" + currentTarget + "NG/" + originalName),
                "应使用上传当天、NG 目录和原文件名");
            Check(uploaded.Any(x => x.Contains(currentTarget + "OK/")), "OK 目标目录必须保持");
            Check(uploaded.All(x => !x.Contains("OP4030")), "不得上传其他工站图片");
            Check(File.Exists(original), "源图不得移动");
            new SharedImageFtpUploader(cache, transfer).UploadStation(settings, ftp, logs.Add);
            Check(uploaded.Count == 3, "重启后不得重复上传，实际=" + uploaded.Count + "；" + string.Join(" | ", uploaded));
        }

        File.SetLastWriteTimeUtc(young, DateTime.UtcNow.AddMinutes(-1));
        uploader.UploadStation(settings, ftp, logs.Add);
        Check(uploaded.Count == 5, "文件稳定并解锁后应继续上传");

        string retry = Picture(root, @"NG\20260821_OP4020Assy_NG_RETRY_0821_142714_L2-OP4020Assy_01_Original_1.jpg");
        var failing = new SharedImageFtpUploader(cache, (r, l, c) => { throw new IOException("模拟 FTP 断线"); });
        failing.UploadStation(settings, ftp, logs.Add);
        Check(Directory.GetFiles(Path.Combine(cache, "receipts"), "*.done").Length == 5, "FTP 失败不得写成功记录");
        Check(File.Exists(retry), "上传失败必须保留源图");
        uploader.UploadStation(settings, ftp, logs.Add);
        Check(uploaded.Count == 6, "FTP 失败后应重试成功");

        settings.CCDNumber = "99";
        Picture(root, @"NG\20260821_OP4020Assy_NG_NO-CAMERA_0821_142715_L2-OP4020Assy_03_Detection_3.jpg");
        uploader.UploadStation(settings, ftp, logs.Add);
        Check(uploaded.Count == 7, "新命名不应使用旧 CCDNumber 筛选");

        string[] archived = Directory.GetFiles(archive, "*", SearchOption.AllDirectories);
        Check(archived.Length == 7, "成功图片应本地归档");
        foreach (string file in archived) File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-3));
        settings.PictureSaveTime = 1;
        SharedImageFtpUploader.CleanupArchive(settings);
        Check(Directory.GetFiles(archive, "*", SearchOption.AllDirectories).Length == 0, "只删除过期本地归档");
        Check(File.Exists(original) && File.Exists(empty), "清理归档不得删除共享源文件");
        uploader.UploadStation(settings, ftp, logs.Add);
        Check(uploaded.Count == 7, "归档清理后完成记录仍应阻止重复上传");

        // 现场 CCD 命名允许末尾带型号或不带型号，旧命名仍兼容。
        string ccdRoot = Path.Combine(work, "CcdImage");
        var ccdSettings = new MesSetting
        {
            PictureFilePath = ccdRoot, PictureUploadedFilePath = archive,
            StationID = "OP1071WC", MachineID = "Stator-01-WCC-01"
        };
        string ccdName = "20260905_OP1071WC_CCD_OK_WCL12609050001_0905_125350_Stator-01-WCC-01_01_Compressed_1";
        string legacyName = ccdName.Replace("_CCD_", "_");
        string[] compatibleNames = { ccdName + "_QR006.jpg", ccdName + ".jpg",
            legacyName + ".jpg", legacyName + "_QR006.jpg" };
        foreach (string name in compatibleNames) Picture(ccdRoot, "OK\\" + name);
        string[] invalidNames = { ccdName + "_.jpg", ccdName + "_QR006_extra.jpg",
            ccdName.Replace("_CCD_", "_CAM_") + "_QR006.jpg",
            ccdName.Replace("_OK_", "_NG_") + ".jpg",
            ccdName.Replace("Stator-01-WCC-01", "OTHER-MACHINE") + ".jpg",
            ccdName.Replace("OP1071WC", "OTHER-STATION") + ".jpg",
            ccdName.Replace("_0905_", "_0906_") + ".jpg",
            ccdName.Replace("_125350_", "_255350_") + ".jpg",
            ccdName.Replace("_Compressed_", "_Unknown_") + ".jpg",
            ccdName.Replace("_01_Compressed_1", "_01_Compressed_0") + ".jpg" };
        foreach (string name in invalidNames) Picture(ccdRoot, "OK\\" + name);
        int beforeCcd = uploaded.Count;
        uploader.UploadStation(ccdSettings, ftp, logs.Add);
        Check(uploaded.Count == beforeCcd + compatibleNames.Length, "仅接受兼容格式，拒绝无效字段及其他工站");
        foreach (string name in compatibleNames)
            Check(uploaded.Skip(beforeCcd).Any(url => url.EndsWith("/" + name)), "兼容图片上传并保留完整原名：" + name);
        Check(logs.Any(message => message.Contains("末尾型号可选")), "段数错误应提示可选型号规则");

        var mesModels = new List<FileUploadModel>();
        Func<FileUploadModel, Task<(bool, string)>> mesSuccess = model =>
        {
            mesModels.Add(model);
            return Task.FromResult((true, "OK"));
        };
        int mesAttempts = 0;
        uploader.ReportStationAsync(ccdSettings, model =>
        {
            mesAttempts++;
            return Task.FromResult((false, "模拟MES失败"));
        }, logs.Add).GetAwaiter().GetResult();
        Check(mesAttempts == 4, "FTP成功后才逐张报MES，失败保留待重试记录");
        Check(Directory.GetFiles(Path.Combine(cache, "receipts"), "*.mesdone").Length == 0, "MES失败不得写成功标记");
        uploader.UploadStation(ccdSettings, ftp, logs.Add);
        Check(uploaded.Count == beforeCcd + 4, "MES失败不能导致重复FTP上传");
        // 模拟旧日期的FTP成功记录，补报必须使用记录中的地址而非今天的目录。
        string ccdReceipt = Directory.GetFiles(Path.Combine(cache, "receipts"), "*.done")
            .First(path => File.ReadAllText(path).EndsWith("/" + compatibleNames[0]));
        string savedRemote = File.ReadAllText(ccdReceipt);
        string oldRemote = savedRemote.Replace($"/Stator/{DateTime.Now:yyyyMM}/{DateTime.Now:dd}/", "/Stator/202608/01/");
        File.WriteAllText(ccdReceipt, oldRemote);
        foreach (string name in compatibleNames) File.Delete(Path.Combine(ccdRoot, "OK", name));
        var restarted = new SharedImageFtpUploader(cache, transfer);
        restarted.ReportStationAsync(ccdSettings, mesSuccess, logs.Add).GetAwaiter().GetResult();
        Check(mesModels.Count == 4, "源图片已删除，重启后仍可补报MES");
        Check(mesModels.All(model => model.EventID == "SN_FileUpload" && model.StationID == ccdSettings.StationID &&
            model.MachineID == ccdSettings.MachineID && model.SNList[0].SN == "WCL12609050001"), "MES工站机台SN正确，兼容有无CCD及型号");
        Check(mesModels.All(model => compatibleNames.Contains(model.SNList[0].FileInfo[0].FileName)), "MES保留FTP原文件名");
        Check(mesModels.Any(model => model.SNList[0].FileInfo[0].FilePath + model.SNList[0].FileInfo[0].FileName == oldRemote), "跨天MES补报使用保存的FTP目录");
        restarted.ReportStationAsync(ccdSettings, mesSuccess, logs.Add).GetAwaiter().GetResult();
        Check(mesModels.Count == 4, "MES成功后不重复登记");

        string failedName = ccdName.Replace("_125350_", "_125351_") + ".jpg";
        Picture(ccdRoot, "OK\\" + failedName);
        failing.UploadStation(ccdSettings, ftp, logs.Add);
        restarted.ReportStationAsync(ccdSettings, mesSuccess, logs.Add).GetAwaiter().GetResult();
        Check(mesModels.Count == 4, "FTP失败的图片不得报MES");
        restarted.UploadStation(ccdSettings, ftp, logs.Add);
        restarted.ReportStationAsync(ccdSettings, model =>
        {
            throw new IOException("模拟MES超时");
        }, logs.Add).GetAwaiter().GetResult();
        int ftpAfterTimeout = uploaded.Count;
        restarted.UploadStation(ccdSettings, ftp, logs.Add);
        restarted.ReportStationAsync(ccdSettings, mesSuccess, logs.Add).GetAwaiter().GetResult();
        Check(mesModels.Count == 5 && uploaded.Count == ftpAfterTimeout, "MES异常后只补报MES，FTP不重复传输");

        settings.PictureUploadedFilePath = root;
        bool rejected = false;
        try { uploader.UploadStation(settings, ftp, logs.Add); }
        catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "源目录与归档重叠必须拒绝");
        Console.WriteLine("PASS: " + assertions + " assertions; workspace: " + work);
        return 0;
    }
}
