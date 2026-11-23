# Windows: uruchamia testy headless. Wymaga zmiennej GODOT_BIN
# wskazującej na Godot w wersji z pliku .godot-version.
param([string]$Target = "res://tests")
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")
if (-not $env:GODOT_BIN) { throw "Ustaw GODOT_BIN, np. `$env:GODOT_BIN='C:\Godot\Godot_v4.7.2-stable_win64_console.exe'" }
& $env:GODOT_BIN --headless --path . --import | Out-Null
& $env:GODOT_BIN --headless --path . -s -d res://addons/gdUnit4/bin/GdUnitCmdTool.gd -a $Target --ignoreHeadlessMode -rd reports -rc 5
exit $LASTEXITCODE
