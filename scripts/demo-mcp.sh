#!/bin/sh
set -eu
ROOT=$(CDPATH='' cd -- "$(dirname -- "$0")/.." && pwd)
SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd
mkdir -p "$ROOT/.local-artifacts"
OUTPUT_DIR=$(mktemp -d "$ROOT/.local-artifacts/mcp-demo.XXXXXX")
docker run --rm --name "diltz-mcp-demo-$$" --user "$(id -u):$(id -g)" \
  --mount "type=bind,src=$ROOT,dst=/source,readonly" \
  --mount "type=bind,src=$OUTPUT_DIR,dst=/output" \
  --tmpfs /work:rw,exec,mode=1777 \
  -e HOME=/work/home -e DOTNET_CLI_HOME=/work/home -e NUGET_PACKAGES=/work/packages \
  -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  "$SDK_IMAGE" sh -ec '
    cp -R /source/contracts /source/fixtures /source/src /work/
    dotnet restore /work/src/LocalMcp/LocalMcp.csproj --locked-mode --nologo
    dotnet build /work/src/LocalMcp/LocalMcp.csproj -c Release --no-restore --nologo
    dotnet /work/src/LocalMcp/bin/Release/net10.0/LocalMcp.dll --demo /work/fixtures/labor-materials.json /output
  '
printf 'Saved locally: %s/connector-test.txt\n' "$OUTPUT_DIR"
