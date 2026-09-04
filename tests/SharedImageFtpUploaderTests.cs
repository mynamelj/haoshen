using MES.Manager;
using Settings;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;

// 独立编译测试不运行 Fody，只需要配置类上的属性声明。
namespace PropertyChanged
{
    internal sealed class AddINotifyPropertyChangedInterfaceAttribute : Attribute { }
}

internal static class SharedImageFtpUploaderTests
{
    private static int assertions;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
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
            StationID = "OP1050Test", MachineID = "Machine01", CCDNumber = "0"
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
        string original = Picture(root, @"QR006\FAIL\20260720\Cam1_OP1050\Pos1\WCL12607150003-007_NG_103545952_Compressed.jpg");
        Picture(root, @"QR006\PASS\20260721\Cam2_OP1050\pos0\任意名字.JPG");
        Picture(root, @"QR006\FAIL\20260720\Cam3\_OP1050\Pos2\split.png");
        Picture(root, @"QR006\FAIL\20260720\Cam1_OP10501\Pos1\wrong-station.jpg");
        Picture(root, @"OtherModel\FAIL\20260720\Cam1_OP1050\Pos1\wrong-model.jpg");
        Picture(root, @"QR006\FAIL\invalid-date\Cam1_OP1050\Pos1\wrong-date.jpg");
        Picture(root, @"QR006\FAIL\20260720\Cam1_OP1050\Other\wrong-position.jpg");
        Picture(root, @"QR006\FAIL\20260720\Cam1_OP1050\Pos1\ignore.txt");
        string empty = Picture(root, @"QR006\FAIL\20260720\Cam1_OP1050\Pos1\empty.jpg", "");
        string young = Picture(root, @"QR006\FAIL\20260720\Cam1_OP1050\Pos1\young.jpg");
        File.SetLastWriteTimeUtc(young, DateTime.UtcNow);
        string locked = Picture(root, @"QR006\FAIL\20260720\Cam1_OP1050\Pos1\locked.jpg");
        using (var writer = new FileStream(locked, FileMode.Open, FileAccess.Write, FileShare.Read))
        {
            uploader.UploadStation(settings, "QR006", ftp, logs.Add);
            Check(uploaded.Count == 3, "只上传匹配的型号/工位/机位图片，跳过未完成的文件");
            Check(uploaded.Contains("ftp://example.invalid/Stator/202607/20/FA01/OP1050Test/Machine01/NG/" + Path.GetFileName(original)),
                "原文件名、日期和 NG 目录必须正确");
            Check(uploaded.Any(x => x.Contains("/21/FA01/OP1050Test/Machine01/OK/")), "PASS 应映射到 OK");
            Check(File.Exists(original), "源图不得移走");
            new SharedImageFtpUploader(cache, transfer).UploadStation(settings, "QR006", ftp, logs.Add);
            Check(uploaded.Count == 3, "重启后不得重复上传");
        }
        File.SetLastWriteTimeUtc(young, DateTime.UtcNow.AddMinutes(-1));
        uploader.UploadStation(settings, "QR006", ftp, logs.Add);
        Check(uploaded.Count == 5, "写入完成后应继续上传");

        string retry = Picture(root, @"QR006\FAIL\20260720\Cam1_OP1050\Pos1\retry.jpg");
        var failing = new SharedImageFtpUploader(cache, (r, l, c) => { throw new IOException("模拟 FTP 断线"); });
        failing.UploadStation(settings, "QR006", ftp, logs.Add);
        Check(Directory.GetFiles(Path.Combine(cache, "receipts"), "*.done").Length == 5, "失败不得写成功记录");
        Check(File.Exists(retry), "上传失败必须保留源图");
        uploader.UploadStation(settings, "QR006", ftp, logs.Add);
        Check(uploaded.Count == 6, "FTP 失败后应重试成功");

        settings.CCDNumber = "1";
        Picture(root, @"QR006\FAIL\20260720\Cam2_OP1050\Pos3\camera2-new.jpg");
        uploader.UploadStation(settings, "QR006", ftp, logs.Add);
        Check(uploaded.Count == 6, "指定相机时不能上传其他相机");
        settings.PictureStationCode = "OP10501";
        settings.PictureProductName = "QR006";
        uploader.UploadStation(settings, "OtherModel", ftp, logs.Add);
        Check(uploaded.Count == 7 && uploaded.Last().EndsWith("wrong-station.jpg"), "显式型号和相机工位配置应生效");

        string[] archived = Directory.GetFiles(archive, "*", SearchOption.AllDirectories);
        Check(archived.Length == 7, "成功图片应本地归档");
        foreach (string file in archived) File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-3));
        settings.PictureSaveTime = 0;
        SharedImageFtpUploader.CleanupArchive(settings);
        Check(Directory.GetFiles(archive, "*", SearchOption.AllDirectories).Length == 7, "周期为 0 不删除归档");
        settings.PictureSaveTime = 1;
        SharedImageFtpUploader.CleanupArchive(settings);
        Check(Directory.GetFiles(archive, "*", SearchOption.AllDirectories).Length == 0, "只删除过期本地归档");
        Check(File.Exists(original) && File.Exists(empty), "清理归档不得删除源文件");
        uploader.UploadStation(settings, "QR006", ftp, logs.Add);
        Check(uploaded.Count == 7, "归档清理后完成记录仍应阻止重复上传");

        settings.PictureUploadedFilePath = root;
        bool rejected = false;
        try { uploader.UploadStation(settings, "QR006", ftp, logs.Add); }
        catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "源目录与归档重叠必须拒绝");
        Console.WriteLine("PASS: " + assertions + " assertions; workspace: " + work);
        return 0;
    }
}
