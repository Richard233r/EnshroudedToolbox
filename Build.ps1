param([switch]$Verify, [switch]$PrepareResourcesOnly, [switch]$Package, [string]$Version = '')
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$sourceDir = Join-Path $projectRoot 'src'
$outputDir = Join-Path $projectRoot 'bin'
New-Item -ItemType Directory -Path $outputDir -Force | Out-Null
# One version file drives the window title, about dialog, changelog and the package name.
$versionFile = Join-Path $projectRoot 'version.txt'
if (-not (Test-Path -LiteralPath $versionFile)) { Set-Content -LiteralPath $versionFile -Value '1.0.0' }
$version = if ($Version) { $Version } else { ((Get-Content -LiteralPath $versionFile -Raw).Trim()) }
if ($version -match '^v') { $version = $version.Substring(1) }
# 版本与功能严格对应：1.0.0 默认页与全部分栏；1.0.1 地图整页与缩放；1.0.2 地图标记与筛选；1.0.3 侧栏收起。
# 1.0.3 之后的版本号必须先与作者确认，未登记的功能组会直接报错，避免打出错版本。
$defines = @()
$known = @('1.0.0', '1.0.1', '1.0.2', '1.0.3', '1.0.4', '1.0.5')
if ($known -notcontains $version) { throw ('版本号 ' + $version + ' 尚未定义功能范围，请先与作者确认后再打包。') }
$fullMap = ($version -eq '1.0.2' -or $version -eq '1.0.3' -or $version -eq '1.0.4' -or $version -eq '1.0.5')
$navCollapse = ($version -eq '1.0.3' -or $version -eq '1.0.4' -or $version -eq '1.0.5')
if ($version -eq '1.0.0') { $defines += 'MAP_BASIC' }
elseif ($version -eq '1.0.1') { $defines += 'MAP_ZOOM' }
else { $defines += 'MAP_FULL'; $defines += 'MAP_SIDEBAR' }
if ($navCollapse) { $defines += 'NAV_COLLAPSE' }
$segments = ($version -split '\.').Count
$assemblyNumber = if ($segments -ge 3) { $version + '.0' } elseif ($segments -eq 2) { $version + '.0.0' } else { $version + '.0.0.0' }
$versionSource = Join-Path $sourceDir 'Version.g.cs'
$versionCode = @"
namespace ItemViewer
{
    internal static class AppVersion
    {
        internal const string Number = "$version";
        internal const string AssemblyNumber = "$assemblyNumber";
        internal static string Label(bool english) { return (english ? "Enshrouded Toolbox" : "雾锁王国工具箱") + " " + Number; }
        internal static string Label(string language) { return Label(language == "en-US"); }
    }
}
"@
[IO.File]::WriteAllText($versionSource, $versionCode, (New-Object System.Text.UTF8Encoding($false)))
Write-Host ('Version: V' + $version + '  features: ' + ($defines -join ','))
$compilerPath = Join-Path $projectRoot 'tools/roslyn/csc.exe'
$frameworkDir = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$wpfDir = Join-Path $frameworkDir 'WPF'
$exePath = Join-Path $outputDir '雾锁王国工具箱.exe'
$compilerArgs = @('/nologo', '/langversion:latest', '/nullable:enable', '/nowarn:CS8618,CS8622,CS8600,CS8601,CS8602,CS8603,CS8604,CS8625,CS8632', '/target:winexe', '/platform:anycpu', '/optimize+', '/utf8output', '/codepage:65001', '/main:ItemViewer.Bootstrap', ('/out:' + $exePath))
if ($defines.Count -gt 0) { $compilerArgs += ('/define:' + ($defines -join ';')) }
foreach ($assembly in @('PresentationFramework.dll', 'PresentationCore.dll', 'WindowsBase.dll')) { $compilerArgs += '/reference:' + (Join-Path $wpfDir $assembly) }
$compilerArgs += '/reference:' + (Join-Path $frameworkDir 'System.Xaml.dll')
$compilerArgs += '/reference:System.Xml.Linq.dll'
$compilerArgs += '/reference:System.Windows.Forms.dll'
$compilerArgs += '/reference:System.Drawing.dll'
$fontPath = Join-Path $projectRoot 'assets/MiSans-Regular.ttf'
$fontResources = Join-Path $projectRoot 'work/ItemViewer.g.resources'
New-Item -ItemType Directory -Path (Split-Path $fontResources) -Force | Out-Null
$writer = New-Object System.Resources.ResourceWriter($fontResources)
$fontStream = [IO.File]::OpenRead($fontPath)
try { $writer.AddResource('resources/fonts/misans-regular.ttf', $fontStream, $true); $writer.Generate() } finally { $writer.Dispose(); $fontStream.Dispose() }
$compilerArgs += '/resource:' + $fontResources + ',' + [IO.Path]::GetFileNameWithoutExtension($exePath) + '.g.resources'
$iconPath = Join-Path $projectRoot 'assets/AppIcon.ico'
$compilerArgs += '/win32icon:' + $iconPath
$compilerArgs += '/resource:' + $iconPath + ',Assets.AppIcon.ico'
$mapPath = Join-Path $projectRoot 'assets/maps/enshrouded-map.jpg'
if (Test-Path -LiteralPath $mapPath) { $compilerArgs += '/resource:' + $mapPath + ',Assets.maps.enshrouded-map.jpg' }
# Marker data and marker icons only belong to the full map release.
if ($fullMap) {
    $markerData = Join-Path $projectRoot 'assets/maps/markers.tsv'
    if (Test-Path -LiteralPath $markerData) { $compilerArgs += '/resource:' + $markerData + ',Assets.maps.markers.tsv' }
    $markerIconDir = Join-Path $projectRoot 'assets/icons/markers'
    if (Test-Path -LiteralPath $markerIconDir) {
        foreach ($png in Get-ChildItem -LiteralPath $markerIconDir -Filter '*.png') { $compilerArgs += '/resource:' + $png.FullName + ',Assets.icons.markers.' + $png.Name }
    }
}
foreach($notice in Get-ChildItem -LiteralPath (Join-Path $projectRoot 'licenses') -File){ $compilerArgs += '/resource:' + $notice.FullName + ',Licenses.' + $notice.Name }
foreach ($library in Get-ChildItem -LiteralPath (Join-Path $projectRoot 'lib') -Filter '*.dll') {
    $compilerArgs += '/reference:' + $library.FullName
    $compilerArgs += '/resource:' + $library.FullName + ',Dependencies.' + $library.Name
}
foreach ($file in @('MainWindow.xaml','Resources.xaml')) { $compilerArgs += '/resource:' + (Join-Path $sourceDir $file) + ',App.' + $file }
foreach ($page in Get-ChildItem -LiteralPath (Join-Path $sourceDir 'Pages') -Filter '*.xaml') { $compilerArgs += '/resource:' + $page.FullName + ',App.Pages.' + $page.Name }
foreach ($file in Get-ChildItem -LiteralPath $sourceDir -Filter '*.cs') { $compilerArgs += $file.FullName }
if ($PrepareResourcesOnly) { return }
& $compilerPath @compilerArgs
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Host ('Built: ' + $exePath)
if ($Verify) {
    $report = Join-Path $outputDir 'verification.txt'
    if(Test-Path -LiteralPath $report){ Remove-Item -LiteralPath $report }
    # 离屏自检：窗口不激活也不进任务栏，构建时不会打断前台操作。
    $process = Start-Process -FilePath $exePath -ArgumentList '--verify','--offscreen' -PassThru -WindowStyle Hidden
    if (-not $process.WaitForExit(30000)) { $process.Kill(); throw 'Verification timed out.' }
    if ($process.ExitCode -ne 0) { if(Test-Path -LiteralPath $report){Get-Content -LiteralPath $report}; $startupError = Join-Path ([IO.Path]::GetTempPath()) 'ItemViewer-startup-error.txt'; if(Test-Path -LiteralPath $startupError){Get-Content -LiteralPath $startupError}; throw ('Verification failed: ' + $process.ExitCode) }
    Get-Content -LiteralPath $report
}
if ($Package) {
    # Every release ships under its own display name: 雾锁王国工具箱 + 版本号, nothing else.
    $displayName = '雾锁王国工具箱 ' + $version
    $packageDir = if ($env:ITEMVIEWER_PACKAGE_DIR) { $env:ITEMVIEWER_PACKAGE_DIR } else { Join-Path $projectRoot 'dist' }
    New-Item -ItemType Directory -Path $packageDir -Force | Out-Null
    $stage = Join-Path $packageDir ('_stage/' + $displayName + ' 源码')
    if (Test-Path -LiteralPath (Join-Path $packageDir '_stage')) { Remove-Item -LiteralPath (Join-Path $packageDir '_stage') -Recurse -Force }
    New-Item -ItemType Directory -Path $stage -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $projectRoot 'src') -Destination $stage -Recurse -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'lib') -Destination $stage -Recurse -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'licenses') -Destination $stage -Recurse -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'tools') -Destination $stage -Recurse -Force
    # Assets carry only what this release actually uses.
    New-Item -ItemType Directory -Path (Join-Path $stage 'assets/maps') -Force | Out-Null
    Copy-Item -LiteralPath $mapPath -Destination (Join-Path $stage 'assets/maps/enshrouded-map.jpg') -Force
    if ($fullMap) {
        Copy-Item -LiteralPath $markerData -Destination (Join-Path $stage 'assets/maps/markers.tsv') -Force
        Copy-Item -LiteralPath $markerIconDir -Destination (Join-Path $stage 'assets/icons/markers') -Recurse -Force
    }
    $stageAssets = Join-Path $stage 'assets'
    New-Item -ItemType Directory -Path $stageAssets -Force | Out-Null
    foreach ($file in @('MiSans-Regular.ttf','AppIcon.ico')) {
        Copy-Item -LiteralPath (Join-Path $projectRoot ('assets/' + $file)) -Destination (Join-Path $stageAssets $file) -Force
    }
    New-Item -ItemType Directory -Path (Join-Path $stage 'bin') -Force | Out-Null
    Copy-Item -LiteralPath $exePath -Destination (Join-Path $stage ('bin/' + $displayName + '.exe')) -Force
    foreach ($file in @('Build.cmd','Build.ps1','Run.cmd','README.md','version.txt')) { Copy-Item -LiteralPath (Join-Path $projectRoot $file) -Destination $stage -Force }
    $zip = Join-Path $packageDir ($displayName + ' 源码.zip')
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal
    Remove-Item -LiteralPath (Join-Path $packageDir '_stage') -Recurse -Force
    Write-Host ('Packaged: ' + $zip)
    # Standalone build: one EXE alone in its own versioned folder, nothing else inside.
    $standaloneDir = Join-Path $packageDir $displayName
    if (Test-Path -LiteralPath $standaloneDir) { Remove-Item -LiteralPath $standaloneDir -Recurse -Force }
    New-Item -ItemType Directory -Path $standaloneDir -Force | Out-Null
    Copy-Item -LiteralPath $exePath -Destination (Join-Path $standaloneDir ($displayName + '.exe')) -Force
    $featureText = if ($version -eq '1.0.4' -or $version -eq '1.0.5') { '默认页与全部分栏、地图标记与左侧筛选（分段整段勾选开关）、原生像素清晰缩放、点标记改名并回车保存、侧栏收起；全局图标更换为雾锁王国场景图，托盘图标统一' } elseif ($navCollapse) { '默认页与全部分栏、地图标记与筛选、地图缩放平移、侧栏收起' } elseif ($fullMap) { '默认页与全部分栏、地图标记与筛选、地图缩放平移' } elseif ($version -eq '1.0.1') { '默认页与全部分栏、地图整页底图与缩放平移' } else { '默认页与全部分栏、地图整页底图' }
    $guide = @"
$displayName

1. 本文件夹里只有 $displayName.exe，双击即可运行，不需要安装。
2. 界面库、依赖与 MiSans 字体全部内嵌在 EXE 内，同目录不需要任何 DLL、配置或字体。
3. 运行需要 Windows 自带的 .NET Framework 4.8（Windows 10 1803 及以上默认自带）。
4. 设置保存在 %LOCALAPPDATA%\ItemViewer\settings.xml，与 EXE 所在位置无关，换文件夹不影响已有设置。
5. 本版本包含：$featureText
6. 作者：Richard阿辰

版权归属：本作归属 Richard阿辰，最终解释权归作者所有，任何人不得随意修改、转发或魔改。

哔哩哔哩：https://space.bilibili.com/17479419
"@
    [IO.File]::WriteAllText((Join-Path $standaloneDir '使用说明.txt'), $guide, (New-Object System.Text.UTF8Encoding($true)))
    Write-Host ('Standalone: ' + $standaloneDir)
}


