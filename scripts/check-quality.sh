#!/bin/sh
set -eu
ROOT=$(CDPATH='' cd -- "$(dirname -- "$0")/.." && pwd)
cd "$ROOT"
npm run lint
npm run quality:dead-code
shellcheck scripts/*.sh
SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd
docker run --rm --name "diltz-style-check-$$" \
  --mount "type=bind,src=$ROOT,dst=/source,readonly" \
  --tmpfs /work:rw,exec \
  -e DOTNET_CLI_HOME=/work/home -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  "$SDK_IMAGE" sh -ec '
    cp -R /source/src /source/tests /source/contracts /source/fixtures /source/scripts /work/
    cp /source/.editorconfig /work/
    dotnet restore /work/tests/PlanningLab.Tests/PlanningLab.Tests.csproj --locked-mode --nologo
    dotnet restore /work/tests/ScheduleValidation.Tests/ScheduleValidation.Tests.csproj --locked-mode --nologo
    pwsh -NoProfile -File /work/scripts/check-dotnet-style.ps1
  '
