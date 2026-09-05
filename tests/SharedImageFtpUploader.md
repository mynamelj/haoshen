# 共享图片 FTP 上传

## 目录与配置

- 原图片地址：`\\192.168.100.1\Image`。
- 图片平铺在 `\\192.168.100.1\Image\OK` 和 `\\192.168.100.1\Image\NG`。
- 站名、机台编号：使用当前工站的 StationID、MachineID，并与文件名对应字段精确匹配。共享目录中的其他工站图片会被忽略。
- 相机序号：新命名不包含独立相机号，不参与筛选。
- 已上传图片地址：上位机本地绝对路径；留空使用程序目录下 `image-upload-cache/archive`。
- FTP：沿用 `configs/ftpconfig.json`，账号密码不硬编码。

## 文件名规则

`yyyyMMdd_StationID_OK或NG_SN_MMdd_HHmmss_MachineID_穴位_Original或Detection_序号.jpg`

例如：

`20260821_OP4020Assy_NG_1033115DJ10100059H946640_0821_142644_L2-OP4020Assy_01_Detection_1.jpg`

校验内容：固定 10 段、首尾日期一致、时间有效、文件名结果与 OK/NG 文件夹一致、站名和机台匹配、图片类型为 Original/Detection、穴位及序号为数字。

图片保持原文件名；目标路径保持为：

`ftp://{Host}/Stator/{上传当天yyyyMM}/{上传当天dd}/FA01/{StationID}/{MachineID}/{OK或NG}/{原文件名}`

源文件始终保留。程序先复制到本地暂存，FTP 成功后本地归档并保存完成标记；失败后重试，重启后跳过已完成文件。本地清理不删除共享源图。

## 验证

运行 `powershell -File tests/Test-SharedImageFtpUploader.ps1`。测试使用模拟目录和替代 FTP 传输函数，不访问生产服务器。
