param(
    [string]$Output = (Join-Path (Split-Path $PSScriptRoot -Parent) 'build\桌面暖喵.exe')
)
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path $PSScriptRoot -Parent) 'toolchain.ps1')

$framework = Get-KeycatFrameworkDirectory
$outputPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
[void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($outputPath))
$references = foreach ($name in 'PresentationCore', 'PresentationFramework', 'WindowsBase') {
    '/reference:' + (Join-Path $framework "WPF\$name.dll")
}
$references += foreach ($name in 'System.Net.Http', 'System.Web.Extensions', 'System.Security') {
    '/reference:' + (Join-Path $framework "$name.dll")
}
$sources = (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name).FullName
$assets = foreach ($name in 'nuannuan-idle.svg','nuannuan-typing.svg','nuannuan-mouse.svg','nuannuan-fast.svg','nuannuan-reminder.svg','nuannuan-reminder-bubble.svg','daming.svg','pink-keyboard.svg','nikki-flat-keyboard.svg','pink-rabbit-mouse.svg','nikki-flat-mouse.svg','pink-notebook.svg','nuannuan-role.txt','nuannuan-library.txt') {
    '/resource:' + (Join-Path $PSScriptRoot ('assets\' + $name)) + ',KeycatDesktop.Assets.' + $name
}
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /utf8output /reference:System.Xaml.dll `
    ('/win32manifest:' + (Join-Path $PSScriptRoot 'desktop.manifest')) `
    ('/win32icon:' + (Join-Path $PSScriptRoot 'nikki.ico')) ('/out:' + $outputPath) @references @sources @assets
if ($LASTEXITCODE -ne 0) { throw "Application build failed ($LASTEXITCODE)." }
$fontDirectory = Join-Path ([IO.Path]::GetDirectoryName($outputPath)) 'Fonts'
[void][IO.Directory]::CreateDirectory($fontDirectory)
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'assets\GongFanLeTao.ttf') -Destination (Join-Path $fontDirectory 'GongFanLeTao.ttf') -Force
Get-Item -LiteralPath $outputPath

foreach ($assetFont in @("CutePanda.ttf","SourceHanSansCN-Medium.otf")) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot ("assets\" + $assetFont)) -Destination (Join-Path $fontDirectory $assetFont) -Force }
