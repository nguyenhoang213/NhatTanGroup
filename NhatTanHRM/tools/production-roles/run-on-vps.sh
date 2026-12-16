#!/usr/bin/env bash
set -euo pipefail
umask 077
[[ $EUID == 0 ]] || { echo 'Run with sudo on the VPS.' >&2; exit 1; }
case "${1:---check}" in --check|--apply|--diagnose-copy) ;; *) echo 'Usage: run-on-vps.sh --check | --apply [--backup-login SQL_LOGIN] | --diagnose-copy LOGIN' >&2; exit 1;; esac
tool_dir=$(cd -- "$(dirname -- "$0")" && pwd)
[[ -f "$tool_dir/ProductionRoles.dll" && -f /etc/nhattangroup/hrm/common.env ]] || { echo 'Missing tool or existing Production configuration.' >&2; exit 1; }
id hrm >/dev/null
# Let systemd parse its existing private environment files. Never source them as shell code.
# The transient tool does not modify/start/stop the application services or Docker.
systemd-run --quiet --wait --pty --collect --uid=hrm --gid=hrm \
    -p EnvironmentFile=/etc/nhattangroup/hrm/common.env \
    -p EnvironmentFile=/etc/nhattangroup/hrm/web.env \
    -p UMask=0077 -p WorkingDirectory=/opt/nhattangroup/hrm/web \
    -p NoNewPrivileges=true -p PrivateTmp=true \
    /usr/bin/dotnet "$tool_dir/ProductionRoles.dll" "$@" --web-root /opt/nhattangroup/hrm/web
