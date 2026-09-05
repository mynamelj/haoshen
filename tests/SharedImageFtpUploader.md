# 共享图片 FTP 上传

## 目录与配置

- 原图片地址：`\\192.168.100.1\Image`。
- 图片平铺在 `\\192.168.100.1\Image\OK` 和 `\\192.168.100.1\Image\NG`。
- 站名、机台编号：使用当前工站的 StationID、MachineID，并与文件名对应字段精确匹配。共享目录中的其他工站图片会被忽略。
- 相机序号：新命名不包含独立相机号，不参与筛选。
- 已上传图片地址：上位机本地绝对路径；留空使用程序目录下 `image-upload-cache/archive`。
- FTP：沿用 `configs/ftpconfig.json`，账号密码不硬编码。

## 文件名规则

`yyyyMMdd_StationID_[CCD_]OK或NG_SN_MMdd_HHmmss_MachineID_穴位_Original或Detection或Compressed_序号[_型号].jpg`

方括号表示可选字段：CCD 标记可省略，末尾型号可省略；如果带型号，型号须为非空且不含下划线的单个字段。

例如：

`20260821_OP4020Assy_NG_1033115DJ10100059H946640_0821_142644_L2-OP4020Assy_01_Detection_1.jpg`

现场命名示例（也支持去掉末尾 `_QR006`）：

`20260905_OP1071WC_CCD_OK_WCL12609050001_0905_125350_Stator-01-WCC-01_01_Compressed_1_QR006.jpg`

校验内容：不带 CCD 为 10 或 11 段，带 CCD 为 11 或 12 段；字段非空、两个日期字段一致、时间有效、文件名结果与 OK/NG 文件夹一致、站名和机台匹配、图片类型为 Original/Detection/Compressed、穴位为非负整数、序号为正整数。

图片保持原文件名；目标路径保持为：

`ftp://{Host}/Stator/{上传当天yyyyMM}/{上传当天dd}/FA01/{StationID}/{MachineID}/{OK或NG}/{原文件名}`

源文件始终保留。程序先复制到本地暂存，FTP 成功后本地归档并保存完成标记；失败后重试，重启后跳过已完成文件。本地清理不删除共享源图。

## MES 图片登记

FTP 成功记录保存完整远端地址，随后调用当前工站的 `StandAlone/SN_FileUpload`（使用现有 API 配置）。请求包含配置中的 Line、StationID、MachineID、OPID，以及从文件名提取的 SN。

- `FileName`：FTP 图片完整原文件名，保留可选型号。
- `FilePath`：实际 FTP 目录，以 `/` 结尾，例如 `ftp://服务器/Stator/202609/05/FA01/OP1071WC/Stator-01-WCC-01/OK/`，不含用户名密码。
- FTP 成功记录为 `receipts/*.done`；MES 成功后另存 `*.mesdone`。已有 FTP 成功记录也会补报 MES。
- MES 失败或异常时，下轮仅重试 MES；源图删除或共享目录不可访问时仍可根据记录补报。
- `targets/*.target` 固定首次选择的 FTP 目标，跨天重试不会改成新日期目录。

MES 请求超时或响应成功后本地记录写入失败，可能产生重复登记；接口端需要按 SN 和完整文件地址去重。测试使用替代 FTP/MES 回调，现场接口是否接受 FTP URL 需联调验证。

## 验证

运行 `powershell -File tests/Test-SharedImageFtpUploader.ps1`。测试使用模拟目录和替代 FTP 传输函数，不访问生产服务器。
