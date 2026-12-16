#!/usr/bin/env bash
set -euo pipefail
[[ $EUID == 0 ]] || exit 1
source_dir=$(cd -- "$(dirname -- "$0")" && pwd)
bundle=$(dirname -- "$source_dir")
# systemd reads the private env file; never shell-source systemd configuration.
systemd-run --quiet --wait --pipe --collect --uid=hrm --gid=hrm \
    -p EnvironmentFile=/etc/nhattangroup/hrm/common.env \
    -p UMask=0077 -p PrivateTmp=false \
    /usr/bin/dotnet "$bundle/tools/portable-keys/linux/PortableKeys.dll" verify /etc/nhattangroup/hrm/key-transfer-probe.txt
