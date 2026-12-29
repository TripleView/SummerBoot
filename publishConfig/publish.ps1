<#
.SYNOPSIS
    一键发布 SummerBoot 系列包到 NuGet（Windows PowerShell 5.1 / PowerShell Core 跨平台）。

.DESCRIPTION
    打包 publishConfig/projects.txt 中列出的项目并推送到 NuGet。
    API key 默认从环境变量 NUGET_API_KEY 读取，推送源默认从 NUGET_SOURCE 读取。
    参数写法与 publish.sh 完全一致（--xxx 与 -Xxx 均可）。

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File publish.ps1
.EXAMPLE
    pwsh ./publish.ps1 --version 3.0.2 --dry-run
#>

$ErrorActionPreference = "Stop"

function Show-Usage {
    Write-Host @'
usage: publish.ps1 [options]

options:
  --api-key <key>        NuGet API key (default: env NUGET_API_KEY)
  --source <url>         push source (default: env NUGET_SOURCE, else nuget.org)
  --version <x.y.z>      override package version (default: LatesVersion in Directory.Build.props)
  --configuration <cfg>  build configuration (default: Release)
  --dry-run              pack only, skip push
  -h, --help             show help

single-dash forms like -ApiKey / -DryRun are also accepted.
'@
}

# ---- 参数解析（兼容 --xxx 与 -Xxx 两种写法，与 publish.sh 一致）-----------
$ApiKey = $env:NUGET_API_KEY
$Source = $env:NUGET_SOURCE
$Version = ""
$Configuration = "Release"
$DryRun = $false

$ArgList = @($args)
for ($i = 0; $i -lt $ArgList.Count; $i++) {
    $arg = $ArgList[$i]

    if ($arg -eq "--api-key" -or $arg -eq "-ApiKey") {
        $i++
        if ($i -ge $ArgList.Count) { throw "missing value for $arg" }
        $ApiKey = $ArgList[$i]
    }
    elseif ($arg -eq "--source" -or $arg -eq "-Source") {
        $i++
        if ($i -ge $ArgList.Count) { throw "missing value for $arg" }
        $Source = $ArgList[$i]
    }
    elseif ($arg -eq "--version" -or $arg -eq "-Version") {
        $i++
        if ($i -ge $ArgList.Count) { throw "missing value for $arg" }
        $Version = $ArgList[$i]
    }
    elseif ($arg -eq "--configuration" -or $arg -eq "-Configuration") {
        $i++
        if ($i -ge $ArgList.Count) { throw "missing value for $arg" }
        $Configuration = $ArgList[$i]
    }
    elseif ($arg -eq "--dry-run" -or $arg -eq "-DryRun") {
        $DryRun = $true
    }
    elseif ($arg -eq "-h" -or $arg -eq "--help") {
        Show-Usage
        exit 0
    }
    else {
        Write-Host "error: unknown option: $arg" -ForegroundColor Red
        Show-Usage
        exit 1
    }
}

if ([string]::IsNullOrWhiteSpace($Source)) {
    $Source = "https://api.nuget.org/v3/index.json"
}

$ScriptDir = $PSScriptRoot
$RepoRoot = Split-Path -Parent $ScriptDir
$ProjectsFile = Join-Path $ScriptDir "projects.txt"
$ArtifactsDir = Join-Path $ScriptDir "artifacts"

# ---- 前置检查 -------------------------------------------------------------
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "dotnet SDK not found, please install it first"
}

if (-not (Test-Path $ProjectsFile)) {
    throw "projects file not found: $ProjectsFile"
}

# ---- 打包 -----------------------------------------------------------------
if (Test-Path $ArtifactsDir) {
    Remove-Item $ArtifactsDir -Recurse -Force
}
New-Item -ItemType Directory -Path $ArtifactsDir | Out-Null

$packArgs = @("pack", "-c", $Configuration, "-o", $ArtifactsDir)
if ($Version) {
    # 版本号属性名沿用 Directory.Build.props 的拼写 LatesVersion
    $packArgs += "-p:LatesVersion=$Version"
}

$projectLines = Get-Content $ProjectsFile |
    ForEach-Object { $_.Trim() } |
    Where-Object { $_ -and -not $_.StartsWith("#") }

if (-not $projectLines) {
    throw "no projects listed in $ProjectsFile"
}

foreach ($line in $projectLines) {
    $projPath = Join-Path $RepoRoot $line
    if (-not (Test-Path $projPath)) {
        throw "project not found: $projPath"
    }

    # 先显式构建再打包：dotnet pack 的增量构建可能不生成各 TFM 的卫星资源程序集（NU5026）
    Write-Host "==> build $line" -ForegroundColor Cyan
    & dotnet build $projPath -c $Configuration --nologo -v q
    if ($LASTEXITCODE -ne 0) {
        throw "build failed: $line (exit code $LASTEXITCODE)"
    }

    Write-Host "==> pack $line" -ForegroundColor Cyan
    & dotnet @packArgs $projPath
    if ($LASTEXITCODE -ne 0) {
        throw "pack failed: $line (exit code $LASTEXITCODE)"
    }
}

# 汇总打包结果
$packages = Get-ChildItem $ArtifactsDir -Filter *.nupkg |
    Where-Object { $_.Name -notlike "*.symbols.nupkg" }

if (-not $packages) {
    throw "no .nupkg produced in $ArtifactsDir"
}

Write-Host ""
Write-Host "packed packages:"
foreach ($pkg in $packages) {
    Write-Host "    $($pkg.Name)"
}

if ($DryRun) {
    Write-Host ""
    Write-Host "dry-run mode: packages are in $ArtifactsDir, push skipped"
    exit 0
}

# ---- 推送 -----------------------------------------------------------------
if ([string]::IsNullOrWhiteSpace($ApiKey)) {
    throw "NuGet api key is empty, set env NUGET_API_KEY or pass --api-key"
}

foreach ($pkg in $packages) {
    Write-Host "==> push $($pkg.Name) -> $Source" -ForegroundColor Cyan
    & dotnet nuget push $pkg.FullName --api-key $ApiKey --source $Source --skip-duplicate
    if ($LASTEXITCODE -ne 0) {
        throw "push failed: $($pkg.Name) (exit code $LASTEXITCODE)"
    }
}

Write-Host ""
Write-Host "publish done."
