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
    if (Test-Path scripts/check-dotnet-style.ps1) {
        & ./scripts/check-dotnet-style.ps1
    }
    # Build only. Do not activate COM or assume a runner has Project installed.
    if (Test-Path probes/NativeMpp/NativeMpp.csproj) {
        dotnet build probes/NativeMpp/NativeMpp.csproj -c Release --nologo -p:ContinuousIntegrationBuild=true
    }
    if ((-not $IsWindows) -and (Test-Path probes/NativeMpp/NativeMpp.csproj)) {
        # Capture the expected refusal without setting PowerShell's native
        # LASTEXITCODE, which GitHub's shell wrapper uses as the whole job exit.
        $start = [Diagnostics.ProcessStartInfo]::new('dotnet')
        $start.UseShellExecute = $false
        $start.ArgumentList.Add((Join-Path $root 'probes/NativeMpp/bin/Release/net10.0/NativeMpp.dll'))
        $start.ArgumentList.Add('--interactive')
        $probe = [Diagnostics.Process]::Start($start)
        try {
            if (-not $probe.WaitForExit(15000)) {
                $probe.Kill()
                throw 'The owned non-Windows guard probe exceeded 15 seconds.'
            }
            $guardExit = $probe.ExitCode
        }
        finally { $probe.Dispose() }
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
