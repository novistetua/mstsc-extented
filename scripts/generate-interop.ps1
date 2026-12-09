<#
.SYNOPSIS
    Генерирует управляемые interop-сборки (Interop.MSTSCLib.dll, AxInterop.MSTSCLib.dll)
    из системного mstscax.dll — того же ActiveX-контрола, который использует mstsc.exe.

    mstscax.dll — часть самой Windows (устанавливается вместе с "Remote Desktop Connection"),
    поэтому эти сборки нельзя получить через NuGet: их нужно сгенерировать на машине,
    где собирается проект (tlbimp.exe/aximp.exe входят в Windows SDK / .NET Framework
    Developer Pack, которые уже есть на GitHub-раннере windows-latest).

.PARAMETER OutputDir
    Папка, куда положить сгенерированные сборки (обычно src/RdpClientPro/interop).
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$OutputDir
)

$ErrorActionPreference = "Stop"

function Find-Tool([string]$toolName) {
    $candidateRoots = @(
        "C:\Program Files (x86)\Microsoft SDKs\Windows",
        "C:\Program Files (x86)\Windows Kits",
        "C:\Program Files\Microsoft Visual Studio",
        "C:\Program Files (x86)\Microsoft Visual Studio"
    ) | Where-Object { Test-Path $_ }

    foreach ($root in $candidateRoots) {
        $found = Get-ChildItem -Path $root -Filter $toolName -Recurse -ErrorAction SilentlyContinue |
                 Sort-Object FullName -Descending | Select-Object -First 1
        if ($found) { return $found.FullName }
    }

    # Фоллбэк: ищем по всему диску (медленно, но последняя надежда).
    $found = Get-ChildItem -Path "C:\" -Filter $toolName -Recurse -ErrorAction SilentlyContinue -Depth 6 |
             Select-Object -First 1
    if ($found) { return $found.FullName }

    throw "Не удалось найти $toolName. Убедитесь, что установлен .NET Framework 4.8 Developer Pack / Windows SDK."
}

$mstscax = Join-Path $env:SystemRoot "System32\mstscax.dll"
if (-not (Test-Path $mstscax)) {
    throw "Не найден $mstscax — похоже, это не Windows или компонент RDP-клиента не установлен."
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$interopDll = Join-Path $OutputDir "Interop.MSTSCLib.dll"
$axInteropDll = Join-Path $OutputDir "AxInterop.MSTSCLib.dll"

if ((Test-Path $interopDll) -and (Test-Path $axInteropDll)) {
    Write-Host "Interop-сборки уже сгенерированы, пропускаю."
    exit 0
}

Write-Host "Ищу tlbimp.exe и aximp.exe..."
$tlbimp = Find-Tool "tlbimp.exe"
$aximp = Find-Tool "aximp.exe"
Write-Host "tlbimp: $tlbimp"
Write-Host "aximp:  $aximp"

Write-Host "Генерирую Interop.MSTSCLib.dll из $mstscax ..."
& $tlbimp $mstscax /out:$interopDll /namespace:MSTSCLib
if ($LASTEXITCODE -ne 0) { throw "tlbimp.exe завершился с кодом $LASTEXITCODE" }

Write-Host "Генерирую AxInterop.MSTSCLib.dll ..."
& $aximp $mstscax /rcw:$interopDll /out:$axInteropDll
if ($LASTEXITCODE -ne 0) { throw "aximp.exe завершился с кодом $LASTEXITCODE" }

Write-Host "Готово: $interopDll, $axInteropDll"
