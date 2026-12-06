# Copies the reference DLLs the build needs from your own game folder into lib\ (they are not part of this repository).
param([string]$GameDir = "D:\.stgames\Academia School Simulator v1.0.42")
$ErrorActionPreference = "Stop"
$lib = Join-Path $PSScriptRoot "lib"
New-Item -ItemType Directory -Force $lib | Out-Null
$managed = Join-Path $GameDir "Academia64_Data\Managed"
$melon = Join-Path $GameDir "MelonLoader\net35"
$fromManaged = "mscorlib.dll", "System.dll", "System.Core.dll", "netstandard.dll",
    "UnityEngine.dll", "UnityEngine.CoreModule.dll", "UnityEngine.IMGUIModule.dll", "UnityEngine.InputLegacyModule.dll",
    "UnityEngine.UI.dll", "UnityEngine.ImageConversionModule.dll", "UnityEngine.TextRenderingModule.dll",
    "UnityEngine.UIModule.dll", "UnityEngine.AnimationModule.dll"
foreach ($f in $fromManaged) { Copy-Item (Join-Path $managed $f) $lib -Force }
foreach ($f in "MelonLoader.dll", "0Harmony.dll") { Copy-Item (Join-Path $melon $f) $lib -Force }
Write-Host "lib\ ready."
