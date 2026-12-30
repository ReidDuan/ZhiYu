<#
.SYNOPSIS
  Restricted-sandbox fallback for DocParserProbe.

.DESCRIPTION
  On some Windows sandboxes `dotnet build/run` fails in CoreCompile because the MSBuild
  Csc task cannot create its named pipe. This script restores through MSBuild, then runs
  Roslyn csc.dll directly and executes the probe with `dotnet DocParserProbe.dll`.
  On a normal machine simply use:
    dotnet run --project tests\DocParserProbe\DocParserProbe.csproj
#>
param(
    [switch]$Run,
    [switch]$Restore
)

$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = (Resolve-Path (Join-Path $here '..\..')).Path
$project = Join-Path $here 'DocParserProbe.csproj'
$fixtures = Join-Path $root 'tests\fixtures\docs'

$command = Get-Command dotnet -ErrorAction SilentlyContinue
$dotnetExe = if ($command) { $command.Source } else { Join-Path $env:DOTNET_ROOT 'dotnet.exe' }
$dotnetRoot = if ($env:DOTNET_ROOT) { $env:DOTNET_ROOT } else { Split-Path -Parent $dotnetExe }
if (-not (Test-Path (Join-Path $dotnetRoot 'sdk'))) {
    $dotnetRoot = 'E:\APP\Coding WORK\Toolchains\dotnet'
    $dotnetExe = Join-Path $dotnetRoot 'dotnet.exe'
}
$env:DOTNET_ROOT = $dotnetRoot
$env:DOTNET_HOST_PATH = $dotnetExe
$env:PATH = "$dotnetRoot;$env:PATH"
$sdkDir = Get-ChildItem (Join-Path $dotnetRoot 'sdk') -Directory | Sort-Object Name -Descending | Select-Object -First 1
$sdk = $sdkDir.FullName
$nugetRoot = Join-Path $root '.nuget-packages'
$env:NUGET_PACKAGES = $nugetRoot

$pdfPigDir = Get-ChildItem (Join-Path $nugetRoot 'pdfpig') -Directory -ErrorAction SilentlyContinue |
    Sort-Object Name -Descending | ForEach-Object { Join-Path $_.FullName 'lib\net9.0' } |
    Where-Object { Test-Path $_ } | Select-Object -First 1

if ($Restore -or -not $pdfPigDir) {
    Write-Host 'Restoring (MSBuild.exe -restore)...'
    & (Join-Path $sdk 'MSBuild.exe') -nologo -nr:false -m:1 -tl:off -restore $project
    if ($LASTEXITCODE -ne 0) { throw "restore failed ($LASTEXITCODE)" }
    $pdfPigDir = Get-ChildItem (Join-Path $nugetRoot 'pdfpig') -Directory |
        Sort-Object Name -Descending | ForEach-Object { Join-Path $_.FullName 'lib\net9.0' } |
        Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $pdfPigDir) { throw "PdfPig is not restored under $nugetRoot" }

$refPackRoot = Join-Path $dotnetRoot 'packs\Microsoft.NETCore.App.Ref'
$refPack = Get-ChildItem $refPackRoot -Directory | Sort-Object Name -Descending | Select-Object -First 1
$refDir = Join-Path $refPack.FullName 'ref\net11.0'
if (-not (Test-Path $refDir)) { $refDir = (Get-ChildItem (Join-Path $refPack.FullName 'ref') -Directory | Select-Object -First 1).FullName }
$runtimeDir = Get-ChildItem (Join-Path $dotnetRoot 'shared\Microsoft.NETCore.App') -Directory | Sort-Object Name -Descending | Select-Object -First 1
$runtimeVersion = $runtimeDir.Name

$outDir = Join-Path $here 'bin\local-build'
if (Test-Path $outDir) { Remove-Item -Recurse -Force $outDir }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$globalUsings = Join-Path $outDir 'ProbeGlobalUsings.g.cs'
@'
global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
global using System.Net.Http;
global using System.Threading;
global using System.Threading.Tasks;
'@ | Set-Content -Encoding UTF8 $globalUsings

$refs = @()
$refs += Get-ChildItem $refDir -Filter '*.dll' | ForEach-Object { $_.FullName }
$refs += Get-ChildItem $pdfPigDir -Filter '*.dll' | ForEach-Object { $_.FullName }
Copy-Item (Join-Path $pdfPigDir '*.dll') $outDir -Force

$sources = @()
$sources += Get-ChildItem $here -Filter '*.cs' | ForEach-Object { $_.FullName }
$sources += Get-ChildItem (Join-Path $root 'app\ZhiYu\Services\Documents') -Filter '*.cs' | ForEach-Object { $_.FullName }

$cscArgs = @('-nologo', '-nullable:enable', '-langversion:latest', '-nowarn:1701,1702', '-target:exe', "-out:$outDir\DocParserProbe.dll")
$cscArgs += $refs | ForEach-Object { "-r:$_" }
$cscArgs += $sources
$cscArgs += $globalUsings

& $dotnetExe (Join-Path $sdk 'Roslyn\bincore\csc.dll') @cscArgs
if ($LASTEXITCODE -ne 0) { throw "csc failed ($LASTEXITCODE)" }

$runtimeConfig = @{
    runtimeOptions = @{
        tfm = 'net11.0'
        framework = @{ name = 'Microsoft.NETCore.App'; version = $runtimeVersion }
    }
} | ConvertTo-Json -Depth 5
Set-Content -Encoding UTF8 (Join-Path $outDir 'DocParserProbe.runtimeconfig.json') $runtimeConfig

if ($Run) {
    & $dotnetExe (Join-Path $outDir 'DocParserProbe.dll') $fixtures
    exit $LASTEXITCODE
}
Write-Host "Built: $outDir\DocParserProbe.dll"
