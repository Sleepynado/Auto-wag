$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
dotnet build .\plugin\AutoTailWag.csproj -c Release --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$pluginOut = Join-Path $PSScriptRoot "plugin\bin\Release"
foreach ($needed in @("AutoTailWag.dll", "AutoTailWag.json", "Penumbra.Api.dll", "Luna.dll")) {
    $path = Join-Path $pluginOut $needed
    if (-not (Test-Path $path)) {
        Write-Error "Missing plugin file: $path"
        exit 1
    }
}

$publishDir = Join-Path $PSScriptRoot "plugins\AutoTailWag"
New-Item -ItemType Directory -Force -Path $publishDir | Out-Null
Copy-Item (Join-Path $pluginOut "AutoTailWag\latest.zip") (Join-Path $publishDir "latest.zip") -Force

$modDir = Join-Path $PSScriptRoot "Auto tail wag"
$pmp = Join-Path $PSScriptRoot "Auto tail wag.pmp"
if (Test-Path $pmp) { Remove-Item $pmp -Force }
$zip = Join-Path $PSScriptRoot "Auto tail wag.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $modDir "*") -DestinationPath $zip -Force
Move-Item $zip $pmp -Force

Write-Host ""
Write-Host "Penumbra mod folder:"
Write-Host (Resolve-Path $modDir)
Write-Host "Penumbra package:"
Write-Host (Resolve-Path $pmp)
Write-Host "Dalamud dev plugin folder:"
Write-Host (Resolve-Path ".\plugin\bin\Release")
