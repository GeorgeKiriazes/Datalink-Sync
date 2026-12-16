# Makes all STL files.  Usage:  .\build.ps1 [-OpenScad <path to openscad.com>]
param([string]$OpenScad = "openscad.com")
$source = Join-Path $PSScriptRoot "datalink-adapter.scad"
$parts = @(
    @("base-for-pico-with-headers", 0, "true", "false"), @("base-slim-for-pico-without-headers", 0, "false", "false"),
    @("lid", 1, "true", "false"), @("lid-with-text", 1, "true", "true"), @("light-pipe", 2, "true", "false"),
    @("lid-for-3mm-led", 3, "true", "false")
)
foreach ($p in $parts) {
    & $OpenScad -D "part=stl[$($p[1])]" -D "headers=$($p[2])" -D "lettering=$($p[3])" -o (Join-Path $PSScriptRoot "$($p[0]).stl") $source
    if ($LASTEXITCODE -ne 0) { throw "OpenSCAD failed on $($p[0])" }
}
