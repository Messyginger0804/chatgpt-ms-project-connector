#!/bin/sh
set -eu
umask 077
ROOT=$(CDPATH='' cd -- "$(dirname -- "$0")/.." && pwd)
PORT=${PORT:-8786}
python3 - "$PORT" <<'PY'
import socket
import sys

try:
    port = int(sys.argv[1])
    if not 1 <= port <= 65535:
        raise ValueError("Port must be between 1 and 65535.")
    with socket.socket() as check:
        check.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        check.bind(("0.0.0.0", port))
except (ValueError, OSError) as error:
    sys.exit(f"Cannot start local planning lab: {error}")
PY
STATE="$ROOT/.local-artifacts/planning-lab"
mkdir -p "$STATE"
TOKEN=$(python3 -c 'import secrets; print(secrets.token_urlsafe(32))')
printf "PLANNING_LAB_TOKEN=%s\n" "$TOKEN" > "$STATE/session.env"
printf "%s\n" "$TOKEN" > "$STATE/access-code"
printf "Local single-user lab (HTTP; trusted local/tailnet network only).\n"
printf "Open http://localhost:%s/#access=%s\n" "$PORT" "$TOKEN"
printf "Private access code saved in .local-artifacts/planning-lab/access-code\n"
printf "Building in a disposable container; keep this command running.\n"
SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd
exec docker run --rm --name "diltz-planning-lab-$$" \
  --mount "type=bind,src=$ROOT,dst=/source,readonly" \
  --tmpfs /work:rw,exec \
  --env-file "$STATE/session.env" \
  -e DOTNET_CLI_HOME=/work/home -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  -e ASPNETCORE_URLS=http://0.0.0.0:8080 \
  -p "$PORT:8080" \
  "$SDK_IMAGE" sh -ec '
    mkdir -p /work/src
    cp -R /source/contracts /source/fixtures /work/
    cp -R /source/src/PlanningLab /source/src/ScheduleValidation /work/src/
    dotnet restore /work/src/PlanningLab/PlanningLab.csproj --locked-mode --nologo
    dotnet build /work/src/PlanningLab/PlanningLab.csproj -c Release --no-restore --nologo
    exec dotnet /work/src/PlanningLab/bin/Release/net10.0/PlanningLab.dll
  '
