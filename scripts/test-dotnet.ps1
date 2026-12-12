$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$PSNativeCommandUseErrorActionPreference = $true
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $projects = @(if (Test-Path tests) { Get-ChildItem -Path tests -Filter '*.Tests.csproj' -Recurse | Sort-Object FullName })
    if ($projects.Count -eq 0) {
        $source = @(foreach ($directory in @('src', 'probes', 'tests')) {
            if (Test-Path $directory) { Get-ChildItem -Path $directory -Recurse -Include '*.cs', '*.csproj' }
        })
        if ($source.Count -gt 0) { throw 'Implementation exists but no .NET test projects were found.' }
        $message = '.NET tests NOT RUN: documentation/CI-only revision; no implementation is present.'
        Write-Host $message
        if ($env:GITHUB_STEP_SUMMARY) { Add-Content -Path $env:GITHUB_STEP_SUMMARY -Value "- $message" }
        return
    }
    foreach ($project in $projects) {
        dotnet restore $project.FullName --locked-mode --nologo
        dotnet test $project.FullName -c Release --no-restore --nologo `
            -p:ContinuousIntegrationBuild=true `
            --logger 'trx;LogFileName=tests.trx' `
            --results-directory (Join-Path $root "TestResults/$($project.BaseName)")
    }
    # Build only. Do not activate COM or assume a runner has Project installed.
    if (Test-Path probes/NativeMpp/NativeMpp.csproj) {
        dotnet build probes/NativeMpp/NativeMpp.csproj -c Release --nologo -p:ContinuousIntegrationBuild=true
    }
    if ((-not $IsWindows) -and (Test-Path probes/NativeMpp/NativeMpp.csproj)) {
        $PSNativeCommandUseErrorActionPreference = $false
        try {
            dotnet probes/NativeMpp/bin/Release/net10.0/NativeMpp.dll --interactive
            $guardExit = $LASTEXITCODE
        }
        finally { $PSNativeCommandUseErrorActionPreference = $true }
        if ($guardExit -ne 2) { throw "Non-Windows probe guard returned $guardExit instead of 2." }
    }
    # This also works on Windows without Project: the connector never calls COM.
    if (Test-Path src/LocalMcp/LocalMcp.csproj) {
        $outputDirectory = Join-Path ([IO.Path]::GetTempPath()) ("ims-mcp-demo-" + [Guid]::NewGuid().ToString('N'))
        dotnet src/LocalMcp/bin/Release/net10.0/LocalMcp.dll `
            --demo fixtures/labor-materials.json $outputDirectory
    }
}
finally { Pop-Location }
