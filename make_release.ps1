# Builds the tool and makes the .zip for Releases. Use: .\make_release.ps1 [-Out folder]
param([string]$Out = (Join-Path $PSScriptRoot 'bin\release'))
$ErrorActionPreference = 'Stop'
$version = ([xml](Get-Content (Join-Path $PSScriptRoot 'src\UsmModTool.csproj'))).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$folder = Join-Path $Out "UsmModTool-$version"
dotnet build (Join-Path $PSScriptRoot 'src') -c Release -o (Join-Path $Out 'build') -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'It does not build' }
New-Item -ItemType Directory -Force $folder | Out-Null
Copy-Item (Join-Path $Out 'build\UsmModTool.exe'), (Join-Path $Out 'build\UsmModTool.exe.config'), (Join-Path $Out 'build\usm_anim.dll'), (Join-Path $PSScriptRoot 'README.md'), (Join-Path $PSScriptRoot 'README.es.md'), (Join-Path $PSScriptRoot 'LICENSE') $folder -Force
Copy-Item (Join-Path $PSScriptRoot 'example') $folder -Recurse -Force
Compress-Archive $folder "$folder.zip" -Force
"$folder.zip"
