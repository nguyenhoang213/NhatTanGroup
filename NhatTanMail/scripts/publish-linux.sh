#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
target="${1:-$root/artifacts/publish/linux-x64}"
dotnet publish "$root/src/NhatTanMail.Web/NhatTanMail.csproj" \
    --configuration Release --runtime linux-x64 --self-contained false --output "$target"
