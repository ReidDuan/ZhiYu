# 清除知屿的应用数据并重新启动，等待 WebView 调试端口就绪后转发到本机 9222。
param([int]$AppPidWaitSeconds = 9)
$ErrorActionPreference = 'Stop'
$pkg = 'com.zhiyulabs.zhiyu'
adb shell pm clear $pkg | Out-Null
adb shell monkey -p $pkg -c android.intent.category.LAUNCHER 1 2>&1 | Out-Null
Start-Sleep -Seconds $AppPidWaitSeconds
adb forward --remove-all | Out-Null
$sock = adb shell cat /proc/net/unix | Select-String -Pattern 'webview_devtools_remote' | Select-Object -Last 1
if (-not $sock) { throw 'WebView devtools socket not found' }
$wvPid = ($sock.ToString() -split '_')[-1].Trim()
adb forward tcp:9222 localabstract:webview_devtools_remote_$wvPid | Out-Null
Write-Output "ready wvPid=$wvPid"
