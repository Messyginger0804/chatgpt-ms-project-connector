$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$PSNativeCommandUseErrorActionPreference = $true
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    # Verify the local lab/preview scope without reformatting unrelated baseline code.
    dotnet format whitespace tests/PlanningLab.Tests/PlanningLab.Tests.csproj --verify-no-changes --no-restore `
        --include src/PlanningLab tests/PlanningLab.Tests
    dotnet format whitespace tests/ScheduleValidation.Tests/ScheduleValidation.Tests.csproj --verify-no-changes --no-restore `
        --include src/ScheduleValidation/Program.cs src/ScheduleValidation/SchedulePreview.cs `
        src/ScheduleValidation/PreviewBranding.cs tests/ScheduleValidation.Tests/PreviewTests.cs
}
finally { Pop-Location }
