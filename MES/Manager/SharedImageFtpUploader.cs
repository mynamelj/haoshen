using Settings;
using Mes.Request;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MES.Manager
{
    /// <summary>共享源目录只读。上传凭据使用 FTP 配置，SMB 凭据由 Windows 管理。</summary>
    internal sealed class SharedImageFtpUploader
    {
        private readonly string cacheRoot;
        private readonly Action<string, string, NetworkCredential> transfer;
        private readonly bool useDefaultTransfer;

        internal SharedImageFtpUploader(string cacheRoot = null,
            Action<string, string, NetworkCredential> transfer = null)
        {
            this.cacheRoot = cacheRoot ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "image-upload-cache");
            this.transfer = transfer ?? UploadFtpFile;
            useDefaultTransfer = transfer == null;
        }

        internal void UploadStation(MesSetting setting, FtpSetting ftp, Action<string> log)
        {
            //Log(log, $"工站扫描开始：StationID={setting?.StationID ?? "<空>"}，MachineID={setting?.MachineID ?? "<空>"}");
            if (setting == null)
            {
                Log(log, "跳过：工站配置对象为空");
                return;
            }
            if (string.IsNullOrWhiteSpace(setting.PictureFilePath))
            {
                Log(log, "跳过：原图片地址 PictureFilePath 未配置");
                return;
            }
            if (ftp == null || string.IsNullOrWhiteSpace(ftp.Host) ||
                string.IsNullOrWhiteSpace(ftp.UserName) || string.IsNullOrWhiteSpace(ftp.Password))
            {
                Log(log, $"跳过：FTP配置不完整，Host配置={ftp != null && !string.IsNullOrWhiteSpace(ftp.Host)}，" +
                    $"UserName配置={ftp != null && !string.IsNullOrWhiteSpace(ftp.UserName)}，" +
                    $"Password配置={ftp != null && !string.IsNullOrWhiteSpace(ftp.Password)}");
                return;
            }

            RequireSegment(setting.StationID, "MES站名");
            RequireSegment(setting.MachineID, "机台编号");
            string sourcePath = setting.PictureFilePath.Trim();
            if (!Regex.IsMatch(sourcePath, @"^(?:[A-Za-z]:[\\/]|\\\\[^\\]+\\[^\\]+)"))
                throw new InvalidOperationException("原图片地址必须是共享根目录或本地绝对路径。");
            string root = Path.GetFullPath(sourcePath);
            string archive = ArchiveRoot(setting);
            //Log(log, $"路径检查：共享根目录={root}，本地归档目录={archive}，本地缓存目录={cacheRoot}");
            EnsureSeparate(root, archive);
            EnsureSeparate(root, cacheRoot);
            if (!Directory.Exists(root))
                throw new DirectoryNotFoundException("原图片目录不可访问：" + root);

            string host = ftp.Host.Trim().TrimEnd('/');
            if (!host.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase)) host = "ftp://" + host;
            var server = new Uri(host, UriKind.Absolute);
            if (server.Scheme != Uri.UriSchemeFtp || !string.IsNullOrEmpty(server.UserInfo) ||
                !string.IsNullOrEmpty(server.Query) || !string.IsNullOrEmpty(server.Fragment))
                throw new InvalidOperationException("FTP 地址格式无效，请在独立配置项填写账号密码。");
            var credential = new NetworkCredential(ftp.UserName, ftp.Password);
            //Log(log, $"FTP配置检查通过：Host={host}，UserName={ftp.UserName}，密码已配置（不显示）");

            DateTime uploadDate = DateTime.Now;
            foreach (string result in new[] { "OK", "NG" })
            {
                string resultRoot = Path.Combine(root, result);
                //Log(log, $"检查源目录：{resultRoot}");
                if (!Directory.Exists(resultRoot))
                {
                    Log(log, $"跳过：源目录不存在或无访问权限：{resultRoot}");
                    continue;
                }
                string ftpDirectory = host + $"/Stator/{uploadDate:yyyyMM}/{uploadDate:dd}/FA01/" +
                    Uri.EscapeDataString(setting.StationID) + "/" + Uri.EscapeDataString(setting.MachineID) +
                    "/" + result;

                string[] sourceFiles = Directory.GetFiles(resultRoot);
                //Log(log, $"源目录读取成功：{resultRoot}，共发现{sourceFiles.Length}个文件，FTP目标={ftpDirectory}");
                foreach (string source in sourceFiles)
                {
                    //Log(log, $"开始检查文件：{source}");
                    string ext = Path.GetExtension(source);
                    if (!new[] { ".jpg", ".jpeg", ".png", ".bmp" }.Contains(ext, StringComparer.OrdinalIgnoreCase))
                    {
                        Log(log, $"跳过：扩展名不支持：{source}");
                        continue;
                    }
                    string fileName = Path.GetFileName(source);
                    if (!MatchesMesImageName(fileName, result, setting, out string reason))
                    {
                        Log(log, $"跳过：文件名检查未通过：{fileName}，原因：{reason}");
                        continue;
                    }
                    //Log(log, $"文件名检查通过：{fileName}，所属工站及{result}目录匹配");
                    try
                    {
                        UploadImage(source, ftpDirectory, archive, credential, log);
                    }
                    catch (Exception ex)
                    {
                        Log(log, $"失败：文件将在下轮重试：{source}；{DescribeException(ex)}");
                    }
                }
                //Log(log, $"目录扫描结束：{resultRoot}");
            }
            //Log(log, $"工站扫描结束：StationID={setting.StationID}，MachineID={setting.MachineID}");
        }

        /// <summary>
        /// 图片名：yyyyMMdd_StationID_[CCD_]Result_SN_MMdd_HHmmss_MachineID_Position_Type_Count[_Model].ext。
        /// 扁平共享目录包含多个工站，只接收站名和机台编号均匹配当前配置的图片。
        /// </summary>
        private static bool MatchesMesImageName(string fileName, string folderResult,
            MesSetting setting, out string reason)
        {
            string[] parts = Path.GetFileNameWithoutExtension(fileName).Split('_');
            bool hasCcd = parts.Length > 2 && string.Equals(parts[2], "CCD", StringComparison.OrdinalIgnoreCase);
            int requiredParts = hasCcd ? 11 : 10;
            if ((parts.Length != requiredParts && parts.Length != requiredParts + 1) ||
                parts.Any(part => string.IsNullOrWhiteSpace(part)))
            {
                reason = "文件名段数错误或存在空字段：不带CCD应为10或11段，带CCD应为11或12段（末尾型号可选）";
                return false;
            }
            // 移除可选 CCD 标记，后续字段按统一位置校验；可选型号保留在末尾。
            if (hasCcd) parts = parts.Take(2).Concat(parts.Skip(3)).ToArray();
            if (!string.Equals(parts[1], setting.StationID, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(parts[6], setting.MachineID, StringComparison.OrdinalIgnoreCase))
            {
                reason = "其他工站";
                return false;
            }
            if (!DateTime.TryParseExact(parts[0], "yyyyMMdd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTime date) || parts[4] != date.ToString("MMdd"))
            {
                reason = "日期格式错误";
                return false;
            }
            if (!DateTime.TryParseExact(parts[5], "HHmmss", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out _))
            {
                reason = "时间格式错误";
                return false;
            }
            if (!string.Equals(parts[2], folderResult, StringComparison.OrdinalIgnoreCase))
            {
                reason = "文件名结果与文件夹不一致";
                return false;
            }
            if (!string.Equals(parts[8], "Original", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(parts[8], "Detection", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(parts[8], "Compressed", StringComparison.OrdinalIgnoreCase))
            {
                reason = "图片类型错误";
                return false;
            }
            if (!int.TryParse(parts[7], out int position) || position < 0 ||
                !int.TryParse(parts[9], out int count) || count < 1)
            {
                reason = "穴位或序号错误";
                return false;
            }
            reason = "";
            return true;
        }

        private void UploadImage(string source, string ftpDirectory, string archive,
            NetworkCredential credential, Action<string> log)
        {
            var before = new FileInfo(source);
            //Log(log, $"读取文件状态：{source}，大小={before.Length}字节，最后修改={before.LastWriteTime:yyyy-MM-dd HH:mm:ss.fff}");
            // 跳过空文件、新文件和链接；打开文件时禁止并发写入，再复核复制前后的状态。
            if ((before.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                Log(log, $"跳过：文件是链接或重解析点：{source}");
                return;
            }
            if (before.Length == 0)
            {
                Log(log, $"跳过：文件大小为0：{source}");
                return;
            }
            if (DateTime.UtcNow - before.LastWriteTimeUtc < TimeSpan.FromSeconds(3))
            {
                //Log(log, $"等待：文件最近3秒仍有修改，可能尚未写完：{source}");
                return;
            }
            long length = before.Length;
            long modified = before.LastWriteTimeUtc.Ticks;
            string remote = ftpDirectory + "/" + Uri.EscapeDataString(before.Name);
            // 固定首次选择的目标，跨天/重启重试仍使用同一目录。
            string destinationScope = Regex.Replace(ftpDirectory, @"/Stator/\d{6}/\d{2}/", "/Stator/");
            string targetKey = Hash(source.ToUpperInvariant() + "\n" + length + "\n" + modified + "\n" + destinationScope);
            string targetRecord = Path.Combine(cacheRoot, "targets", targetKey + ".target");
            if (File.Exists(targetRecord)) remote = File.ReadAllText(targetRecord, Encoding.UTF8);
            else SaveRecord(targetRecord, remote);
            string identity;
            using (var sha = SHA256.Create())
            {
                identity = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(
                    source.ToUpperInvariant() + "\n" + length + "\n" + modified + "\n" + remote))).Replace("-", "");
            }
            string receipt = Path.Combine(cacheRoot, "receipts", identity + ".done");
            if (File.Exists(receipt))
            {
                //Log(log, $"跳过：已存在上传完成标记：{receipt}");
                return;
            }
            string pending = Path.Combine(cacheRoot, "pending", identity + ".tmp");
            //Log(log, $"开始复制到本地暂存：{source} → {pending}");
            Directory.CreateDirectory(Path.GetDirectoryName(pending));
            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var output = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output);
            }
            //Log(log, $"本地暂存复制完成：{pending}，大小={new FileInfo(pending).Length}字节");
            var after = new FileInfo(source);
            if (after.Length != length || after.LastWriteTimeUtc.Ticks != modified || new FileInfo(pending).Length != length)
            {
                File.Delete(pending);
                //Log(log, $"等待：复制期间源文件发生变化，已删除暂存文件，下轮重试：{source}");
                return;
            }

            //Log(log, $"源文件稳定性检查通过，准备FTP上传：{pending} → {remote}");
            if (useDefaultTransfer)
                UploadFtpFile(remote, pending, credential, log);
            else
            {
                Log(log, "调用FTP传输接口（测试/替代传输器）");
                transfer(remote, pending, credential);
                Log(log, "FTP传输接口返回成功（测试/替代传输器）");
            }
            // 远端保留原名；本地归档使用短哈希名，避免新长文件名超过 Windows 路径上限。
            Directory.CreateDirectory(archive);
            string archivedFile = Path.Combine(archive, identity + before.Extension.ToLowerInvariant());
            //Log(log, $"FTP上传成功，开始本地归档：{pending} → {archivedFile}");
            File.Copy(pending, archivedFile, true);
            File.SetLastWriteTimeUtc(archivedFile, DateTime.UtcNow);
            Directory.CreateDirectory(Path.GetDirectoryName(receipt));
            // 原子落盘完成标记；断电前未落盘的任务会按同一远端文件名重试。
            string receiptTemp = receipt + ".tmp";
            File.WriteAllText(receiptTemp, remote, Encoding.UTF8);
            File.Move(receiptTemp, receipt);
            //Log(log, $"上传完成标记已保存：{receipt}");
            File.Delete(pending);
            //Log(log, $"全部完成：{source} → {remote}，源图片保留，暂存文件已删除");

            //// =========【修改】FTP 成功并落盘 .done 标记后，再删除源文件=========
            //// 此时 ReportStationAsync 会在下一轮扫描到 .done 文件并触发 MES 上报
            try
            {
                if (File.Exists(source))
                {
                    File.Delete(source);
                    //Log(log, $"源文件已删除：{source}");
                }
            }
            catch (Exception exDel)
            {
                Log(log, $"源文件删除失败，下轮继续重试：{source}；{DescribeException(exDel)}");
            }
        }

        /// <summary>根据 FTP 成功记录报 MES，不依赖源图片仍存在；成功后单独记录。</summary>
        internal async Task ReportStationAsync(MesSetting setting,
            Func<FileUploadModel, Task<(bool, string)>> report, Action<string> log)
        {
            string receipts = Path.Combine(cacheRoot, "receipts");
            if (!Directory.Exists(receipts)) return;
            foreach (string receipt in Directory.EnumerateFiles(receipts, "*.done"))
            {
                string mesReceipt = Path.ChangeExtension(receipt, ".mesdone");
                if (File.Exists(mesReceipt)) continue;
                try
                {
                    string remote = File.ReadAllText(receipt, Encoding.UTF8);
                    var uri = new Uri(remote, UriKind.Absolute);
                    if (uri.Scheme != Uri.UriSchemeFtp || !string.IsNullOrEmpty(uri.UserInfo))
                        throw new InvalidDataException("FTP成功记录地址无效");
                    int slash = remote.LastIndexOf('/');
                    string fileName = Uri.UnescapeDataString(remote.Substring(slash + 1));
                    string folderResult = Uri.UnescapeDataString(uri.Segments[uri.Segments.Length - 2].TrimEnd('/'));
                    if (folderResult != "OK" && folderResult != "NG") continue;
                    if (!MatchesMesImageName(fileName, folderResult, setting, out _)) continue;
                    string[] parts = Path.GetFileNameWithoutExtension(fileName).Split('_');
                    string sn = parts[string.Equals(parts[2], "CCD", StringComparison.OrdinalIgnoreCase) ? 4 : 3];
                    // ============【新增】生成MES需要的w://路径，去掉FTP主机名，只保留目录（去除文件名） ============
                    string ftpFullDir = remote.Substring(0, slash + 1);
                    Uri dirUri = new Uri(ftpFullDir);
                    string absoluteDirPath = dirUri.AbsolutePath;
                    if (absoluteDirPath.StartsWith("/"))
                    {
                        absoluteDirPath = absoluteDirPath.Substring(1);
                    }
                    absoluteDirPath = Regex.Replace(absoluteDirPath, "%23", "#", RegexOptions.IgnoreCase);
                    string mesFilePath = $"w://{absoluteDirPath}";
                    // ====================================================================


                    var model = new FileUploadModel
                    {
                        Line = setting.Line, StationID = setting.StationID,
                        MachineID = setting.MachineID, OPID = setting.OPID,
                        SNList = new[] { new SNList { SN = sn, FileInfo = new[] { new FileInfos
                        {
                            FileName = fileName,
                            //FilePath = remote.Substring(0, slash + 1)
                            FilePath = mesFilePath // ✅使用处理后的w://目录路径
                        } } } }
                    };
                    //Log(log, $"开始MES图片登记：SN={sn}，FilePath={model.SNList[0].FileInfo[0].FilePath}，FileName={fileName}");
                    var response = await report(model).ConfigureAwait(false);
                    if (!response.Item1)
                    {
                        //Log(log, $"MES图片登记失败，下轮仅重试MES：{fileName}；{response.Item2}");
                        continue;
                    }
                    SaveRecord(mesReceipt, remote);
                    //Log(log, $"MES图片登记成功：{fileName}；{response.Item2}");
                }
                catch (Exception ex)
                {
                    //Log(log, $"MES图片登记异常，下轮重试：{receipt}；{DescribeException(ex)}");
                }
            }
        }

        private static string Hash(string value)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "");
        }

        private static void SaveRecord(string path, string value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, value, Encoding.UTF8);
            File.Move(temporary, path);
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
            // 仅清理本上传器创建的哈希归档，上传记录永久保留，防止清理后重新上传。
            foreach (string file in Directory.Exists(root) ? Directory.EnumerateFiles(root) : Enumerable.Empty<string>())
            {
                if (!Regex.IsMatch(Path.GetFileNameWithoutExtension(file), "^[A-F0-9]{64}$")) continue;
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0 &&
                    DateTime.UtcNow - File.GetLastWriteTimeUtc(file) >= TimeSpan.FromDays(setting.PictureSaveTime))
                    File.Delete(file);
            }
            // 兼容清理首版已经产生的哈希子目录。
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
            UploadFtpFile(remote, local, credential, _ => { });
        }

        private static void UploadFtpFile(string remote, string local, NetworkCredential credential, Action<string> log)
        {
            var uri = new Uri(remote);
            string directory = uri.GetLeftPart(UriPartial.Authority);
            //Log(log, $"FTP开始逐级检查/创建目录，服务器={uri.GetLeftPart(UriPartial.Authority)}");
            foreach (string segment in uri.Segments.Skip(1).Take(uri.Segments.Length - 2))
            {
                directory += "/" + segment.TrimEnd('/');
                //Log(log, $"FTP创建目录请求：{directory}");
                try
                {
                    using (var response = (FtpWebResponse)Request(directory, WebRequestMethods.Ftp.MakeDirectory, credential).GetResponse());
                    //Log(log, $"FTP创建目录成功：{directory}；状态={response.StatusCode} {response.StatusDescription?.Trim()}");
                }
                catch (WebException ex) when (ex.Response is FtpWebResponse response &&
                    response.StatusCode == FtpStatusCode.ActionNotTakenFileUnavailable)
                {
                    // FTP 常用 550 表示目录已存在；权限错误会在随后的 STOR 中明确失败。
                    //Log(log, $"FTP目录返回550（通常表示已存在）：{directory}；状态={response.StatusCode} {response.StatusDescription?.Trim()}");
                    response.Close();
                }
            }
            //Log(log, $"FTP开始上传文件：{local} → {remote}，大小={new FileInfo(local).Length}字节");
            var upload = Request(remote, WebRequestMethods.Ftp.UploadFile, credential);
            using (var input = File.OpenRead(local))
            {
                upload.ContentLength = input.Length;
                using (var output = upload.GetRequestStream())
                {
                    //Log(log, "FTP已建立数据流，开始发送文件内容");
                    input.CopyTo(output);
                }
            }
            //Log(log, "FTP文件内容发送完毕，等待服务器最终响应");
            // 数据流必须先关闭，服务器才能确认传输完成。
            using (var response = (FtpWebResponse)upload.GetResponse())
                Log(log, $"FTP服务器确认上传完成");
        }

        private static void Log(Action<string> log, string message)
        {
            log?.Invoke("[图片上传] " + message);
        }

        private static string DescribeException(Exception ex)
        {
            if (ex is WebException webException)
            {
                string message = $"WebException，Status={webException.Status}，Message={webException.Message}";
                if (webException.Response is FtpWebResponse ftpResponse)
                    message += $"，FtpStatus={ftpResponse.StatusCode} {ftpResponse.StatusDescription?.Trim()}";
                return message;
            }
            return $"{ex.GetType().Name}：{ex.Message}";
        }
    }
}
