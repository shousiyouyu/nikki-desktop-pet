param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'build'),
    [switch]$LocalUpdate
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'toolchain.ps1')

$project = Split-Path $PSScriptRoot -Parent
$output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
[void][IO.Directory]::CreateDirectory($output)
$framework = Get-KeycatFrameworkDirectory
$compiler = Join-Path $framework 'csc.exe'
$installerSources = Join-Path $PSScriptRoot 'installer'
$icon = Join-Path $PSScriptRoot 'app\nikki.ico'
$avatar = Join-Path $PSScriptRoot 'app\assets\warmwarm-avatar.svg'
$guide = Join-Path $PSScriptRoot '安装指南.md'
$temp = Join-Path $output '.installer-build'
[void][IO.Directory]::CreateDirectory($temp)

try {
    $renderer = Join-Path $temp 'IconRenderer.exe'
    $rendererRefs = foreach ($name in 'PresentationCore', 'PresentationFramework', 'WindowsBase') {
        '/reference:' + (Join-Path $framework ('WPF\' + $name + '.dll'))
    }
    $rendererRefs += '/reference:' + (Join-Path $framework 'System.Drawing.dll')
    $rendererRefs += '/reference:' + (Join-Path $framework 'System.Xaml.dll')
    $rendererResources = '/resource:' + $avatar + ',KeycatDesktop.Assets.warmwarm-avatar.svg'
    & $compiler /nologo /target:exe /platform:anycpu /optimize+ /codepage:65001 /utf8output `
        ('/out:' + $renderer) @rendererRefs $rendererResources `
        (Join-Path $PSScriptRoot 'app\SvgArtwork.cs') (Join-Path $installerSources 'IconRenderer.cs')
    if ($LASTEXITCODE -ne 0) { throw "Avatar icon renderer build failed ($LASTEXITCODE)." }
    & $renderer $icon
    if ($LASTEXITCODE -ne 0) { throw 'Could not render the avatar icon.' }

    $appPayload = Join-Path $output '桌面暖喵.exe'
    & (Join-Path $PSScriptRoot 'app\build.ps1') -Output $appPayload
    if ($LASTEXITCODE -ne 0) { throw "Application build failed ($LASTEXITCODE)." }

    $uninstaller = Join-Path $temp 'DeskWarmUninstaller.exe'
    & $compiler /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /utf8output `
        ('/win32icon:' + $icon) ('/win32manifest:' + (Join-Path $PSScriptRoot 'app\desktop.manifest')) `
        ('/out:' + $uninstaller) '/reference:System.Windows.Forms.dll' '/reference:System.Drawing.dll' `
        (Join-Path $installerSources 'PortableUninstaller.cs')
    if ($LASTEXITCODE -ne 0) { throw "Uninstaller build failed ($LASTEXITCODE)." }

    $installer = Join-Path $output $(if($LocalUpdate){'LocalUpdate.exe'}else{'桌面暖喵安装程序.exe'})
    $font = Join-Path $PSScriptRoot 'app\assets\GongFanLeTao.ttf'
    $installerResources = @(
        ('/resource:' + $appPayload + ',DeskWarmInstaller.app.exe'),
        ('/resource:' + $font + ',DeskWarmInstaller.gongfan.ttf'),
        ('/resource:' + (Join-Path $PSScriptRoot 'app\assets\CutePanda.ttf') + ',DeskWarmInstaller.panda'),
        ('/resource:' + (Join-Path $PSScriptRoot 'app\assets\SourceHanSansCN-Medium.otf') + ',DeskWarmInstaller.sourcehan'),
        ('/resource:' + $uninstaller + ',DeskWarmInstaller.uninstaller.exe')
    )
    & $compiler /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /utf8output `
        ('/win32icon:' + $icon) ('/win32manifest:' + (Join-Path $PSScriptRoot 'app\desktop.manifest')) `
        ('/out:' + $installer) '/reference:System.Windows.Forms.dll' '/reference:System.Drawing.dll' `
        @installerResources (Join-Path $installerSources 'PortableSetup.cs') (Join-Path $installerSources 'InstallRollback.cs')
    if ($LASTEXITCODE -ne 0) { throw "Installer build failed ($LASTEXITCODE)." }

    if ($LocalUpdate) { Get-Item -LiteralPath $installer; return }
    $guideCopy = Join-Path $output '安装指南.md'
    if ([IO.Path]::GetFullPath($guide) -ne [IO.Path]::GetFullPath($guideCopy)) { Copy-Item -LiteralPath $guide -Destination $guideCopy -Force }
    $textGuide = Join-Path $output '安装指南.txt'
    $plainGuide = [IO.File]::ReadAllText($guide) -replace '(?m)^#{1,6}\s+', '' -replace '`', ''
    [IO.File]::WriteAllText($textGuide, $plainGuide, [Text.UTF8Encoding]::new($true))
    $version = [Diagnostics.FileVersionInfo]::GetVersionInfo($appPayload).FileVersion
    $releaseVersion = ([Version]$version).ToString(3)
    $zip = Join-Path $output ('桌面暖喵-' + $releaseVersion + '-安装包.zip')
    Compress-Archive -LiteralPath $installer, $guideCopy, $textGuide -DestinationPath $zip -CompressionLevel Optimal -Force
    Get-Item -LiteralPath $installer, $zip | Select-Object FullName, Length, LastWriteTime
}
finally {
    $resolvedOutput = (Resolve-Path -LiteralPath $output).Path
    if ((Test-Path -LiteralPath $temp) -and (Resolve-Path -LiteralPath $temp).Path.StartsWith($resolvedOutput, [StringComparison]::OrdinalIgnoreCase)) {
        Remove-Item -LiteralPath $temp -Recurse -Force
    }
}
