param([string]$IsccPath = (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'))
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $IsccPath)) { throw 'Inno Setup 6 compiler not found. Install it or supply -IsccPath.' }
& (Join-Path $PSScriptRoot 'build.ps1')
if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
[xml]$project = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'src\Panel.Desktop\Panel.Desktop.csproj')
$version = @($project.Project.PropertyGroup | Where-Object Version)[0].Version
& $IsccPath "/DAppVersion=$version" (Join-Path $PSScriptRoot 'installer\LCDPanelStudio.iss')
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
Get-FileHash -LiteralPath (Join-Path $PSScriptRoot "artifacts\LCDPanelStudio-Setup-$version.exe")
