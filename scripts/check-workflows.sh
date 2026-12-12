#!/bin/sh
set -eu
ROOT=$(CDPATH='' cd -- "$(dirname -- "$0")/.." && pwd)
if [ "$(uname -s)" != Linux ] || [ "$(uname -m)" != x86_64 ]; then
  printf '%s\n' 'The pinned workflow linter requires Linux x86_64.' >&2
  exit 2
fi
CACHE=${RUNNER_TEMP:-${XDG_CACHE_HOME:-$HOME/.cache}/ims-connector-tools}
mkdir -p "$CACHE"
DIRECTORY=$(mktemp -d "$CACHE/actionlint.XXXXXX")
trap 'rm -f "$DIRECTORY/actionlint.tar.gz" "$DIRECTORY/actionlint"; rmdir "$DIRECTORY"' EXIT HUP INT TERM
curl --fail --silent --show-error --location --proto '=https' --tlsv1.2 \
  --output "$DIRECTORY/actionlint.tar.gz" \
  https://github.com/rhysd/actionlint/releases/download/v1.7.12/actionlint_1.7.12_linux_amd64.tar.gz
printf '%s  %s\n' \
  8aca8db96f1b94770f1b0d72b6dddcb1ebb8123cb3712530b08cc387b349a3d8 \
  "$DIRECTORY/actionlint.tar.gz" | sha256sum --check --status
tar -xzf "$DIRECTORY/actionlint.tar.gz" -C "$DIRECTORY" actionlint
cd "$ROOT"
"$DIRECTORY/actionlint" .github/workflows/*.yml
