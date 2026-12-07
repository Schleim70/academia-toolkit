# Builds each Academia mod as its own DLL, without the .NET SDK (uses csc.exe from .NET Framework 4, C# 5).
#   .\build.ps1             all DLLs into bin\
#   .\build.ps1 -Package    also one ZIP per mod plus a bundle ZIP into release\
#   .\build.ps1 -Install    copy the DLLs into the game's Mods folder (the game must be closed)
param(
    [switch]$Install,
    [switch]$Package,
    [string]$GameDir = "D:\.stgames\Academia School Simulator v1.0.42"
)
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$lib  = Join-Path $root "lib"
$out  = Join-Path $root "bin"
$png  = Join-Path $root "logos\png"
New-Item -ItemType Directory -Force $out | Out-Null

# DLL name -> source folder. Core, Ui, Menu and Lang go into every DLL, Funds only where money is needed.
$mods = @(
    @{ Name = "AcademiaFastForward"; Dir = "FastForward" },
    @{ Name = "AcademiaQOL";         Dir = "QOL";    Funds = $true },
    @{ Name = "AcademiaCheats";      Dir = "Cheats"; Funds = $true }
)
$bundleName = "AcademiaToolkit"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$refs = @(
    "mscorlib.dll", "System.dll", "System.Core.dll", "netstandard.dll",
    "MelonLoader.dll", "0Harmony.dll",
    "UnityEngine.dll", "UnityEngine.CoreModule.dll", "UnityEngine.IMGUIModule.dll",
    "UnityEngine.InputLegacyModule.dll", "UnityEngine.UI.dll", "UnityEngine.ImageConversionModule.dll",
    "UnityEngine.TextRenderingModule.dll", "UnityEngine.UIModule.dll", "UnityEngine.AnimationModule.dll"
) | ForEach-Object { "/r:" + (Join-Path $lib $_) }

foreach ($m in $mods) {
    $src = @("Core\Core.cs", "Core\Ui.cs", "Core\Menu.cs", "Core\Lang.cs", "Core\ModList.cs", "Core\Hotkeys.cs", "$($m.Dir)\*.cs")
    if ($m.Funds) { $src += "Core\Funds.cs" }
    $src = $src | ForEach-Object { Join-Path $root "src\$_" }
    & $csc /nologo /noconfig /nostdlib+ /target:library /optimize+ /codepage:65001 `
        "/out:$(Join-Path $out ($m.Name + '.dll'))" `
        "/resource:$(Join-Path $png ($m.Name + '-128.png')),icon.png" `
        "/resource:$(Join-Path $png 'button-128.png'),button.png" @refs $src
    if ($LASTEXITCODE -ne 0) { throw "Build failed: $($m.Name)" }
    Write-Host "OK -> bin\$($m.Name).dll"
}

if ($Package) {
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $rel = Join-Path $root "release"
    New-Item -ItemType Directory -Force $rel | Out-Null
    # The ZIP holds a Mods folder: just extract it into the game folder.
    # (Not Compress-Archive: under PowerShell 5 it writes backslashes into the ZIP.)
    function New-ModZip($zipPath, $names) {
        if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
        $z = [IO.Compression.ZipFile]::Open($zipPath, "Create")
        try {
            foreach ($n in $names) {
                [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, (Join-Path $out "$n.dll"), "Mods/$n.dll") | Out-Null
            }
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, (Join-Path $root "LICENSE"), "Mods/AcademiaToolkit-LICENSE.txt") | Out-Null
        }
        finally { $z.Dispose() }
    }
    foreach ($m in $mods) {
        New-ModZip (Join-Path $rel "$($m.Name)-1.2.0.zip") @($m.Name)
        Copy-Item (Join-Path $png "$($m.Name)-512.png") (Join-Path $rel "$($m.Name).png") -Force
    }
    New-ModZip (Join-Path $rel "$bundleName-1.2.0.zip") ($mods | ForEach-Object { $_.Name })
    Copy-Item (Join-Path $png "$bundleName-512.png") (Join-Path $rel "$bundleName.png") -Force
    Write-Host "Packages -> release\"
}

if ($Install) {
    if (Get-Process Academia64 -ErrorAction SilentlyContinue) { throw "The game is still running. Close it first." }
    $dir = Join-Path $GameDir "Mods"
    if (-not (Test-Path $dir)) { throw "Mods folder not found: $dir (is MelonLoader installed?)" }
    # Old DLLs must go, otherwise everything would run twice
    $olds = "AcademiaMegaMod.dll", "AcademiaSpeedMod.dll", "AcademiaSpeed.dll", "AcademiaAutoEvents.dll",
            "AcademiaFastLoading.dll", "AcademiaMoney.dll", "AcademiaRepairAll.dll"
    foreach ($old in $olds) {
        $p = Join-Path $dir $old
        if (Test-Path $p) { Remove-Item $p -Force; Write-Host "Removed old $old" }
    }
    foreach ($m in $mods) { Copy-Item (Join-Path $out "$($m.Name).dll") $dir -Force }
    Write-Host "Installed to $dir"
}
