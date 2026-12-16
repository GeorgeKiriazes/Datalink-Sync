# Builds everything for a release into the "artifacts" folder: the app as installer and zip, the Pico firmware and the
# enclosure files.   Usage:  installer\package.ps1 -Version 1.0.0 [-InnoSetup <path to ISCC.exe>]
param(
    [Parameter(Mandatory)][string]$Version,
    [string]$InnoSetup = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot
$out = Join-Path $root "artifacts"
$name = "Datalink-Sync-$Version"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory $out | Out-Null

# The app, with .NET included
$folder = Join-Path $out "app"
dotnet publish "$root\src\Datalink.App" -c Release -r win-x64 --self-contained -p:Version=$Version `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none `
    --artifacts-path (Join-Path $out "build") -o $folder
if ($LASTEXITCODE -ne 0) { throw "The app did not build." }
Copy-Item "$root\LICENSE.txt", "$root\THIRD-PARTY-NOTICES.txt" $folder

Compress-Archive "$folder\*" (Join-Path $out "$name-portable.zip")
& $InnoSetup /Q "/DVersion=$Version" "/DOut=$out" "/DName=$name-Setup" "/DSource=$folder" "$PSScriptRoot\setup.iss"
if ($LASTEXITCODE -ne 0) { throw "The installer did not build." }
Remove-Item $folder, (Join-Path $out "build") -Recurse -Force

Copy-Item "$root\firmware\*.uf2" $out

# The enclosure's instructions show pictures from the docs folder, so those go along
$case = Join-Path $out "case"
New-Item -ItemType Directory "$case\images" | Out-Null
Copy-Item "$root\enclosure\*" $case
Copy-Item "$root\docs\images\enclosure*.png" "$case\images"
$readme = [IO.File]::ReadAllText("$case\README.md").Replace("../docs/images/", "images/")
[IO.File]::WriteAllText("$case\README.md", $readme)
Compress-Archive "$case\*" (Join-Path $out "Enclosure-$Version.zip")
Remove-Item $case -Recurse -Force

# The newest section of the release notes
$notes = (Get-Content "$root\CHANGELOG.md" -Raw -Encoding utf8) -split '(?m)^## ' | Where-Object { $_ -match "^$([regex]::Escape($Version))\s" }
if (-not $notes) { throw "CHANGELOG.md has no section for $Version." }
Set-Content "$out\notes.md" (($notes -split "`n", 2)[1].Trim()) -Encoding utf8
Get-ChildItem $out | Select-Object Name, @{ n = "MB"; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table
