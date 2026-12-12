#!/bin/sh
set -eu
ROOT=$(CDPATH='' cd -- "$(dirname -- "$0")/.." && pwd)
SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd
docker run --rm --name "diltz-validation-check-$$" \
  --mount "type=bind,src=$ROOT,dst=/source,readonly" \
  --tmpfs /work:rw,exec \
  -e DOTNET_CLI_HOME=/work/home -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  "$SDK_IMAGE" sh -ec '
    for directory in contracts fixtures src tests probes scripts; do
      if test -d "/source/$directory"; then
        cp -R "/source/$directory" /work/
      fi
    done
    pwsh -NoProfile -Command ". /work/scripts/test-dotnet.ps1; if (Test-Path -LiteralPath variable:\LASTEXITCODE) { exit \$LASTEXITCODE }"
    if ! test -f /work/src/ScheduleValidation/bin/Release/net10.0/ScheduleValidation.dll; then
      printf "Validator CLI checks NOT RUN: component is not present in this revision.\n"
      exit 0
    fi
    dotnet /work/src/ScheduleValidation/bin/Release/net10.0/ScheduleValidation.dll /work/fixtures/basic.json
    dotnet /work/src/ScheduleValidation/bin/Release/net10.0/ScheduleValidation.dll /work/fixtures/labor-materials.json
    printf "%s\n" "{\"schemaVersion\":\"unsupported\"}" > /work/invalid.json
    if dotnet /work/src/ScheduleValidation/bin/Release/net10.0/ScheduleValidation.dll /work/invalid.json > /work/invalid-report.json; then
      exit 1
    else
      test "$?" -eq 1
    fi
    if dotnet /work/src/ScheduleValidation/bin/Release/net10.0/ScheduleValidation.dll; then
      exit 1
    else
      test "$?" -eq 2
    fi
    printf "PASS: CLI positive, rejection and usage exit codes.\n"
  '
