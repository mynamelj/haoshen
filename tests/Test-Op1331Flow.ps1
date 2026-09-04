param([string]$CompilerPath)
$ErrorActionPreference = 'Stop'
if (-not $CompilerPath) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
    $CompilerPath = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild/**/Bin/Roslyn/csc.exe' | Select-Object -First 1
}
if (-not $CompilerPath) { throw '找不到 Roslyn csc.exe，请使用 -CompilerPath 指定。' }
$output = Join-Path $PSScriptRoot 'obj/Op1331Flow'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$executable = Join-Path $output 'Op1331FlowTests.exe'
& $CompilerPath /nologo /langversion:10 "/out:$executable" `
    (Join-Path (Split-Path -Parent $PSScriptRoot) 'MES/Manager/DataManager/OP1331流向判定.cs') `
    (Join-Path $PSScriptRoot 'Op1331FlowTests.cs')
if ($LASTEXITCODE -ne 0) { throw '流向测试编译失败' }
& $executable
if ($LASTEXITCODE -ne 0) { throw '流向测试失败' }
