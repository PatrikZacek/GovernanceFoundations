[CmdletBinding()]
param(
    [string]$Model = $env:Ollama__Model,
    [string]$DataRoot,
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if (-not $DataRoot) {
    $DataRoot = Join-Path $repoRoot 'demo-data/pricedesk'
}
$DataRoot = [IO.Path]::GetFullPath($DataRoot)

if (-not $NoBuild) {
    foreach ($project in 'PriceDesk.Plain', 'PriceDesk.Governed') {
        & dotnet build (Join-Path $PSScriptRoot "$project/$project.csproj") -c Release
        if ($LASTEXITCODE -ne 0) { throw "Build failed for $project." }
    }
}

$processes = @()
try {
    foreach ($variant in @(
        @{ Name = 'Plain'; Directory = 'plain'; Port = 5081 },
        @{ Name = 'Governed'; Directory = 'governed'; Port = 5082 }
    )) {
        $dll = Join-Path $PSScriptRoot "PriceDesk.$($variant.Name)/bin/Release/net10.0/PriceDesk.$($variant.Name).dll"
        if (-not (Test-Path -LiteralPath $dll)) { throw "Missing build output: $dll" }
        $startInfo = [Diagnostics.ProcessStartInfo]::new('dotnet')
        $startInfo.WorkingDirectory = $repoRoot
        $startInfo.UseShellExecute = $false
        $startInfo.CreateNoWindow = $true
        foreach ($argument in @($dll, '--urls', "http://127.0.0.1:$($variant.Port)", '--DataPath',
            (Join-Path $DataRoot $variant.Directory), '--Logging:LogLevel:Default', 'Warning')) {
            $startInfo.ArgumentList.Add($argument)
        }
        if ($Model) {
            $startInfo.ArgumentList.Add('--Ollama:Model')
            $startInfo.ArgumentList.Add($Model)
        }
        $processes += [Diagnostics.Process]::Start($startInfo)
    }
    Write-Host "Without governance: http://127.0.0.1:5081"
    Write-Host "With governance:    http://127.0.0.1:5082"
    Write-Host "Persistent data:    $DataRoot"
    Write-Host "AI model:           $(if ($Model) { $Model } else { 'not configured; manual mode only' })"
    Write-Host 'Press Ctrl+C to stop both applications. Existing data is preserved.'
    while (-not ($processes | Where-Object HasExited)) { Start-Sleep -Milliseconds 500 }
    throw 'One of the applications exited. Check the port and application output.'
}
finally {
    foreach ($process in $processes) {
        if (-not $process.HasExited) { $process.Kill() }
        $process.Dispose()
    }
}
