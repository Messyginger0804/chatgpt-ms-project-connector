#!/bin/sh
set -eu
ROOT=$(CDPATH='' cd -- "$(dirname -- "$0")/.." && pwd)
INPUT=${1:-fixtures/labor-materials.json}
case "$INPUT" in
  /*) ;;
  *) INPUT="$ROOT/$INPUT" ;;
esac
if ! test -f "$INPUT"; then
  printf "Schedule input file not found.\n" >&2
  exit 2
fi
SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd
docker run --rm --name "diltz-preview-$$" \
  --mount "type=bind,src=$ROOT,dst=/source,readonly" \
  --mount "type=bind,src=$INPUT,dst=/input/schedule.json,readonly" \
  --tmpfs /work:rw,exec \
  -e DOTNET_CLI_HOME=/work/home -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  "$SDK_IMAGE" sh -ec '
    mkdir -p /work/src
    cp -R /source/contracts /work/
    cp -R /source/src/ScheduleValidation /work/src/
    dotnet restore /work/src/ScheduleValidation/ScheduleValidation.csproj --locked-mode --nologo >&2
    dotnet build /work/src/ScheduleValidation/ScheduleValidation.csproj -c Release --no-restore --nologo >&2
    dotnet /work/src/ScheduleValidation/bin/Release/net10.0/ScheduleValidation.dll --preview /input/schedule.json
  '
