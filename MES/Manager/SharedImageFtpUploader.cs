using Settings;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace MES.Manager
{
    /// <summary>共享源目录只读。上传凭据使用 FTP 配置，SMB 凭据由 Windows 管理。</summary>
    internal sealed class SharedImageFtpUploader
    {
        private readonly string cacheRoot;
        private readonly Action<string, string, NetworkCredential> transfer;

        internal SharedImageFtpUploader(string cacheRoot = null,
            Action<string, string, NetworkCredential> transfer = null)
        {
            this.cacheRoot = cacheRoot ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "image-upload-cache");
            this.transfer = transfer ?? UploadFtpFile;
        }

        internal void UploadStation(MesSetting setting, string currentProduct, FtpSetting ftp, Action<string> log)
        {
            if (string.IsNullOrWhiteSpace(setting.PictureFilePath) || ftp == null ||
                string.IsNullOrWhiteSpace(ftp.Host) || string.IsNullOrWhiteSpace(ftp.UserName) ||
                string.IsNullOrWhiteSpace(ftp.Password)) return;

            string product = string.IsNullOrWhiteSpace(setting.PictureProductName)
                ? currentProduct : setting.PictureProductName.Trim();
            string station = string.IsNullOrWhiteSpace(setting.PictureStationCode)
                ? Regex.Match(setting.StationID ?? "", @"^OP\d+(?:\.\d+)?", RegexOptions.IgnoreCase).Value
                : setting.PictureStationCode.Trim();
            RequireSegment(product, "图片型号");
            RequireSegment(station, "相机工位号");
            RequireSegment(setting.StationID, "MES站名");
            RequireSegment(setting.MachineID, "机台编号");
            if (!int.TryParse(setting.CCDNumber, out int camera) || camera < 0)
                throw new InvalidOperationException("相机序号必须为非负整数，0 表示当前工位的全部相机。");

            string sourcePath = setting.PictureFilePath.Trim();
            if (!Regex.IsMatch(sourcePath, @"^(?:[A-Za-z]:[\\/]|\\\\[^\\]+\\[^\\]+)"))
                throw new InvalidOperationException("原图片地址必须是共享根目录或本地绝对路径。");
            string root = Path.GetFullPath(sourcePath);
            string archive = ArchiveRoot(setting);
            EnsureSeparate(root, archive);
            EnsureSeparate(root, cacheRoot);
            string modelRoot = Path.Combine(root, product);
            if (!Directory.Exists(modelRoot))
                throw new DirectoryNotFoundException("图片型号目录不可访问：" + modelRoot);

            string host = ftp.Host.Trim().TrimEnd('/');
            if (!host.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase)) host = "ftp://" + host;
            var server = new Uri(host, UriKind.Absolute);
            if (server.Scheme != Uri.UriSchemeFtp || !string.IsNullOrEmpty(server.UserInfo) ||
                !string.IsNullOrEmpty(server.Query) || !string.IsNullOrEmpty(server.Fragment))
                throw new InvalidOperationException("FTP 地址格式无效，请在独立配置项填写账号密码。");
            var credential = new NetworkCredential(ftp.UserName, ftp.Password);

            foreach (string result in new[] { "PASS", "FAIL" })
            {
                string resultRoot = Path.Combine(modelRoot, result);
                foreach (string dateRoot in Directories(resultRoot))
                {
                    if (!DateTime.TryParseExact(Path.GetFileName(dateRoot), "yyyyMMdd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out DateTime date)) continue;
                    string ftpDirectory = host + $"/Stator/{date:yyyyMM}/{date:dd}/FA01/" +
                        Uri.EscapeDataString(setting.StationID) + "/" + Uri.EscapeDataString(setting.MachineID) +
                        (result == "PASS" ? "/OK" : "/NG");

                    foreach (string cameraRoot in Directories(dateRoot))
                    {
                        // 同时兼容 Cam1_OP1050 和 Cam1\_OP1050 两种目录。
                        var match = Regex.Match(Path.GetFileName(cameraRoot), @"^Cam(?<number>\d+)(?:_(?<station>.+))?$",
                            RegexOptions.IgnoreCase);
                        if (!match.Success || !int.TryParse(match.Groups["number"].Value, out int number) ||
                            (camera != 0 && camera != number)) continue;
                        string positionRoot;
                        if (match.Groups["station"].Success)
                        {
                            if (!string.Equals(match.Groups["station"].Value, station, StringComparison.OrdinalIgnoreCase)) continue;
                            positionRoot = cameraRoot;
                        }
                        else positionRoot = Path.Combine(cameraRoot, "_" + station);

                        foreach (string position in Directories(positionRoot))
                        {
                            if (!Regex.IsMatch(Path.GetFileName(position), @"^Pos\d+$", RegexOptions.IgnoreCase)) continue;
                            foreach (string source in Directory.EnumerateFiles(position))
                            {
                                string ext = Path.GetExtension(source);
                                if (!new[] { ".jpg", ".jpeg", ".png", ".bmp" }.Contains(ext, StringComparer.OrdinalIgnoreCase)) continue;
                                try
                                {
                                    UploadImage(source, ftpDirectory, archive, credential, log);
                                }
                                catch (Exception ex)
                                {
                                    log($"图片 FTP 上传失败，将重试：{source}；{ex.Message}");
                                }
                            }
                        }
                    }
                }
            }
        }

        private void UploadImage(string source, string ftpDirectory, string archive,
            NetworkCredential credential, Action<string> log)
        {
            var before = new FileInfo(source);
            // 跳过空文件、新文件和链接；打开文件时禁止并发写入，再复核复制前后的状态。
            if ((before.Attributes & FileAttributes.ReparsePoint) != 0 || before.Length == 0 ||
                DateTime.UtcNow - before.LastWriteTimeUtc < TimeSpan.FromSeconds(3)) return;
            long length = before.Length;
            long modified = before.LastWriteTimeUtc.Ticks;
            string remote = ftpDirectory + "/" + Uri.EscapeDataString(before.Name);
            string identity;
            using (var sha = SHA256.Create())
            {
                identity = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(
                    source.ToUpperInvariant() + "\n" + length + "\n" + modified + "\n" + remote))).Replace("-", "");
            }
            string receipt = Path.Combine(cacheRoot, "receipts", identity + ".done");
            if (File.Exists(receipt)) return;
            string pending = Path.Combine(cacheRoot, "pending", identity + ".tmp");
            Directory.CreateDirectory(Path.GetDirectoryName(pending));
            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var output = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output);
            }
            var after = new FileInfo(source);
            if (after.Length != length || after.LastWriteTimeUtc.Ticks != modified || new FileInfo(pending).Length != length)
            {
                File.Delete(pending);
                return;
            }

            transfer(remote, pending, credential);
            // 各源文件独立归档，文件名保持原样；远端目录/文件名完全遵循配置。
            string archiveDirectory = Path.Combine(archive, identity);
            Directory.CreateDirectory(archiveDirectory);
            string archivedFile = Path.Combine(archiveDirectory, before.Name);
            File.Copy(pending, archivedFile, true);
            File.SetLastWriteTimeUtc(archivedFile, DateTime.UtcNow);
            Directory.CreateDirectory(Path.GetDirectoryName(receipt));
            // 原子落盘完成标记；断电前未落盘的任务会按同一远端文件名重试。
            string receiptTemp = receipt + ".tmp";
            File.WriteAllText(receiptTemp, remote, Encoding.UTF8);
            File.Move(receiptTemp, receipt);
            File.Delete(pending);
            log($"图片 FTP 上传成功：{source} → {remote}");
        }

        private static IEnumerable<string> Directories(string root)
        {
            if (!Directory.Exists(root)) yield break;
            foreach (string path in Directory.EnumerateDirectories(root))
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0) yield return path;
        }

        private static void RequireSegment(string value, string label)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "." || value == ".." ||
                value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new InvalidOperationException(label + "未配置或包含非法目录字符。");
        }

        private static string ArchiveRoot(MesSetting setting)
        {
            string root = setting.PictureUploadedFilePath?.Trim();
            if (string.IsNullOrEmpty(root) || root == "\\")
                root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "image-upload-cache", "archive");
            if (!Regex.IsMatch(root, @"^[A-Za-z]:[\\/]"))
                throw new InvalidOperationException("已上传图片地址必须是上位机本地绝对路径。");
            return Path.Combine(Path.GetFullPath(root), "FtpImages");
        }

        private static void EnsureSeparate(string source, string destination)
        {
            string from = Path.GetFullPath(source).TrimEnd('\\', '/') + "\\";
            string to = Path.GetFullPath(destination).TrimEnd('\\', '/') + "\\";
            if (to.StartsWith(from, StringComparison.OrdinalIgnoreCase) || from.StartsWith(to, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("本地缓存/归档目录不能与原图片目录重叠。");
        }

        internal static void CleanupArchive(MesSetting setting)
        {
            if (setting.PictureSaveTime <= 0) return;
            string root = ArchiveRoot(setting);
            if (!string.IsNullOrWhiteSpace(setting.PictureFilePath)) EnsureSeparate(setting.PictureFilePath, root);
            // 仅清理本上传器创建的哈希目录，上传记录永久保留，防止清理后重新上传。
            foreach (string directory in Directories(root))
            {
                if (!Regex.IsMatch(Path.GetFileName(directory), "^[A-F0-9]{64}$")) continue;
                foreach (string file in Directory.EnumerateFiles(directory))
                    if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0 &&
                        DateTime.UtcNow - File.GetLastWriteTimeUtc(file) >= TimeSpan.FromDays(setting.PictureSaveTime))
                        File.Delete(file);
            }
        }

        private static FtpWebRequest Request(string address, string method, NetworkCredential credential)
        {
            var request = (FtpWebRequest)WebRequest.Create(address);
            request.Credentials = credential;
            request.Method = method;
            request.UseBinary = true;
            request.UsePassive = true;
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            return request;
        }

        private static void UploadFtpFile(string remote, string local, NetworkCredential credential)
        {
            var uri = new Uri(remote);
            string directory = uri.GetLeftPart(UriPartial.Authority);
            foreach (string segment in uri.Segments.Skip(1).Take(uri.Segments.Length - 2))
            {
                directory += "/" + segment.TrimEnd('/');
                try
                {
                    using (var response = (FtpWebResponse)Request(directory, WebRequestMethods.Ftp.MakeDirectory, credential).GetResponse()) { }
                }
                catch (WebException ex) when (ex.Response is FtpWebResponse response &&
                    response.StatusCode == FtpStatusCode.ActionNotTakenFileUnavailable)
                {
                    // FTP 常用 550 表示目录已存在；权限错误会在随后的 STOR 中明确失败。
                    response.Close();
                }
            }
            var upload = Request(remote, WebRequestMethods.Ftp.UploadFile, credential);
            using (var input = File.OpenRead(local))
            {
                upload.ContentLength = input.Length;
                using (var output = upload.GetRequestStream()) input.CopyTo(output);
            }
            // 数据流必须先关闭，服务器才能确认传输完成。
            using (var response = (FtpWebResponse)upload.GetResponse()) { }
        }
    }
}
