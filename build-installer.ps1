param(
    [switch]$SkipLite,
    [switch]$SkipStandalone
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$browserProj = Join-Path $root "VeloBrowser\VeloBrowser.csproj"
$installerProj = Join-Path $root "VeloBrowser.Installer\VeloBrowser.Installer.csproj"
$installerOut = Join-Path $root "installer"

New-Item -ItemType Directory -Force -Path $installerOut | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Build-Package {
    param(
        [bool]$SelfContained,
        [string]$OutputName
    )

    $runId = [Guid]::NewGuid().ToString("N").Substring(0, 8)
    $publishTemp = Join-Path $env:TEMP "VeloStage_$runId"
    $buildOut = Join-Path $env:TEMP "VeloBuild_$runId"
    $payloadZip = Join-Path $env:TEMP "VeloPayload_$runId.zip"

    $scFlag = if ($SelfContained) { "true" } else { "false" }
    Write-Host "Publishing VeloBrowser (win-x64, self-contained=$scFlag)..."
    dotnet publish $browserProj -c Release -r win-x64 --self-contained $scFlag -o $publishTemp --disable-build-servers --verbosity minimal
    if ($LASTEXITCODE -ne 0) {
        $localCache = Join-Path $env:USERPROFILE ".nuget\packages"
        $rtPackDir = Join-Path $localCache "microsoft.windowsdesktop.app.runtime.win-x64"
        $cachedVer = if (Test-Path $rtPackDir) {
            Get-ChildItem $rtPackDir -Directory | Sort-Object Name -Descending | Select-Object -First 1 -ExpandProperty Name
        } else { $null }

        if ($cachedVer) {
            Write-Host "Online restore unavailable; retrying publish from local cache (runtime $cachedVer)..."
            dotnet publish $browserProj -c Release -r win-x64 --self-contained $scFlag -o $publishTemp --disable-build-servers --source $localCache "-p:OfflineCachedRuntimeVersion=$cachedVer" --verbosity minimal
        }

        if ($LASTEXITCODE -ne 0) {
            throw "dotnet publish failed with exit code $LASTEXITCODE."
        }
    }

    Get-ChildItem $publishTemp -Recurse -Filter "*.pdb" | Remove-Item -Force -ErrorAction SilentlyContinue

    Write-Host "Compressing payload -> $payloadZip"
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $publishTemp,
        $payloadZip,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $false)

    Write-Host "Building $OutputName..."
    dotnet build $installerProj -c Release -o $buildOut --no-incremental --disable-build-servers -p:PayloadZipPath="$payloadZip" --verbosity minimal
    if ($LASTEXITCODE -ne 0) {
        $localCache = Join-Path $env:USERPROFILE ".nuget\packages"
        dotnet build $installerProj -c Release -o $buildOut --no-incremental --disable-build-servers --source $localCache -p:PayloadZipPath="$payloadZip" --verbosity minimal
        if ($LASTEXITCODE -ne 0) { throw "dotnet build installer failed with exit code $LASTEXITCODE." }
    }

    $builtExe = Join-Path $buildOut "VeloBrowserSetup.exe"
    $finalExe = Join-Path $installerOut $OutputName
    Copy-Item $builtExe $finalExe -Force

    $zipLen = (Get-Item $payloadZip).Length
    $exeLen = (Get-Item $finalExe).Length
    if ($exeLen -le $zipLen) {
        throw "Installer size ($exeLen) is not larger than payload zip ($zipLen); embedded payload missing!"
    }

    Remove-Item $publishTemp -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item $buildOut -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item $payloadZip -Force -ErrorAction SilentlyContinue

    $info = Get-Item $finalExe
    Write-Host ("Built {0} ({1:F2} MB, payload zip {2:F2} MB)" -f $info.FullName, ($info.Length / 1MB), ($zipLen / 1MB))
}

if (-not $SkipStandalone) {
    Build-Package -SelfContained $true -OutputName "VeloBrowserSetup.exe"
}

if (-not $SkipLite) {
    Build-Package -SelfContained $false -OutputName "VeloBrowserSetup-Lite.exe"
}
