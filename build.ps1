$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$desktopProject = Join-Path $projectRoot 'src\Panel.Desktop\Panel.Desktop.csproj'
$testProject = Join-Path $projectRoot 'tests\Panel.Tests\Panel.Tests.csproj'
$outputFolder = Join-Path $projectRoot 'artifacts\LCDPanelStudio-win-x64'
dotnet run --project $testProject -c Release
if ($LASTEXITCODE -ne 0) { throw 'Checks failed.' }
dotnet publish $desktopProject -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o $outputFolder
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
Copy-Item -LiteralPath (Join-Path $projectRoot 'README.md') -Destination $outputFolder
Copy-Item -LiteralPath (Join-Path $projectRoot 'docs') -Destination $outputFolder -Recurse -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'samples') -Destination $outputFolder -Recurse -Force
$zipPath = Join-Path $projectRoot 'artifacts\LCDPanelStudio-win-x64.zip'
Compress-Archive -Path (Join-Path $outputFolder '*') -DestinationPath $zipPath -Force
Get-FileHash -LiteralPath $zipPath | Format-List
