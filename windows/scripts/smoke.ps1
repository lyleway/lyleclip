<#
.SYNOPSIS
    启动发布出来的程序一次,确认它在这台机器的处理器架构上能起来、并在监听命令,然后关掉。
    x64 上由 PublishedProductTests 做更完整的检查;没有可交互桌面的 arm64 runner 只能做这一项。
#>
param([Parameter(Mandatory)][string]$Exe)

$ErrorActionPreference = 'Stop'

# 管道名的组成与 SingleInstance.PipeName 一致:实例名、登录会话、用户标识
$session = (Get-Process -Id $PID).SessionId
$user = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$pipeName = "LyleClip.$session.$user"

$data = Join-Path ([IO.Path]::GetTempPath()) "lyleclip-smoke-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $data | Out-Null
# 欢迎窗口是全新安装的第一件事;这里只关心程序能不能起来
New-Item -ItemType File -Path (Join-Path $data 'welcomed') | Out-Null
$env:LYLECLIP_DATA_DIR = $data

$program = Start-Process -FilePath $Exe -PassThru
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(60)
    while ($true) {
        if ($program.HasExited) { throw "LyleClip exited with code $($program.ExitCode) while starting" }
        $client = [IO.Pipes.NamedPipeClientStream]::new('.', $pipeName, [IO.Pipes.PipeDirection]::Out, [IO.Pipes.PipeOptions]::CurrentUserOnly)
        try {
            # 空命令什么也不做:连得上,就说明程序已经在监听
            $client.Connect(500)
            break
        }
        catch [TimeoutException] {
            if ([DateTime]::UtcNow -gt $deadline) { throw 'LyleClip did not start listening within 60 seconds' }
        }
        finally { $client.Dispose() }
    }
    Write-Host "$Exe is running and listening (architecture: $([Runtime.InteropServices.RuntimeInformation]::OSArchitecture))"
}
catch {
    $log = Join-Path $data 'lyleclip.log'
    if (Test-Path $log) { Write-Host '--- program log ---'; Get-Content $log }
    throw
}
finally {
    if (-not $program.HasExited) { $program.Kill($true) }
    $program.WaitForExit()
    Remove-Item -Recurse -Force $data -ErrorAction SilentlyContinue
}
