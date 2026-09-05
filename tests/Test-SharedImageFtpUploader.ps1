param([string]$CompilerPath)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (-not $CompilerPath) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
    $CompilerPath = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild/**/Bin/Roslyn/csc.exe' | Select-Object -First 1
}
if (-not $CompilerPath) { throw '找不到 Roslyn csc.exe，请使用 -CompilerPath 指定。' }
$output = Join-Path $PSScriptRoot 'obj/SharedImageFtpUploader'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$executable = Join-Path $output 'SharedImageFtpUploaderTests.exe'
& $CompilerPath /nologo /langversion:10 "/out:$executable" /r:System.Core.dll `
    (Join-Path $repo 'MES/Manager/SharedImageFtpUploader.cs') `
    (Join-Path $repo 'MES/Settings/MesSetting.cs') `
    (Join-Path $repo 'MES/Settings/FtpSetting.cs') `
    (Join-Path $repo 'MES/Mes/Request/BaseModel.cs') `
    (Join-Path $repo 'MES/Mes/Request/FileUploadModel.cs') `
    (Join-Path $PSScriptRoot 'SharedImageFtpUploaderTests.cs')
if ($LASTEXITCODE -ne 0) { throw '测试编译失败' }
& $executable $output
if ($LASTEXITCODE -ne 0) { throw '测试失败' }
