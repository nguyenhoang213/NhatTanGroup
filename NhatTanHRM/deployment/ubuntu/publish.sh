#!/usr/bin/env bash
# Update only the requested application. No SQL/Docker commands and no data deletion.
set -euo pipefail
[[ ${EUID} == 0 && $# == 2 ]] || { echo 'Usage: sudo bash publish.sh web|worker /absolute/publish-output' >&2; exit 1; }
app=$1
case "$app" in
    web) assembly=NhatTanHRM ;;
    worker) assembly=NhatTanHRM.ISUP.Worker ;;
    *) echo 'Select web or worker.' >&2; exit 1 ;;
esac
source_path=$(realpath -e -- "$2")
target_path="/opt/quanlynhansu/$app"
[[ $(realpath -e -- "$target_path") == "$target_path" ]] || { echo 'Unexpected/symlink publish target.' >&2; exit 1; }
[[ $source_path != / && $source_path != /opt/quanlynhansu && $source_path != /var/lib/quanlynhansu && $source_path != "$target_path" && $source_path != "$target_path/"* && $target_path != "$source_path/"* ]] || exit 1
for suffix in dll deps.json runtimeconfig.json; do
    [[ -s $source_path/$assembly.$suffix ]] || { echo "Incomplete publish output: $assembly.$suffix" >&2; exit 1; }
done
python3 - "$source_path/$assembly.runtimeconfig.json" <<'PY'
import json,sys
config=json.load(open(sys.argv[1]))['runtimeOptions']
if config.get('tfm') != 'net10.0': raise SystemExit('Expected .NET 10 publish output')
PY
for directory in PrivateUploads App_Data wwwroot/uploads; do
    if [[ -e $source_path/$directory || -L $source_path/$directory ]]; then
        echo "Publish source contains business storage: $directory. Publish clean binaries first." >&2; exit 1
    fi
done
if [[ $app == web ]]; then
    [[ -s $source_path/NhatTanHRM.staticwebassets.endpoints.json ]] || { echo 'Missing published static assets manifest.' >&2; exit 1; }
fi
for pair in 'PrivateUploads:data/PrivateUploads' 'App_Data:data/App_Data' 'wwwroot/uploads:data/uploads'; do
    link=${pair%%:*}; destination="/var/lib/quanlynhansu/${pair#*:}"
    [[ -d $destination ]] || { echo "Missing persistent storage: $destination" >&2; exit 1; }
    if [[ -L $target_path/$link ]]; then
        [[ $(realpath -e -- "$target_path/$link") == "$destination" ]] || { echo "Unexpected link: $link" >&2; exit 1; }
    elif [[ -e $target_path/$link ]]; then
        echo "Existing business directory requires deliberate transfer: $link" >&2; exit 1
    fi
done
# Prevent simultaneous updates of the same app; independent app updates remain possible.
exec 9>"/run/lock/quanlynhansu-$app-publish.lock"
flock -n 9 || { echo 'Another publish is active for this app.' >&2; exit 1; }
was_active=false
if systemctl is-active --quiet "quanlynhansu-$app.service"; then
    was_active=true
    systemctl stop "quanlynhansu-$app.service"
fi
# Target has been resolved and checked above; exclude every persistent link.
extra_excludes=()
[[ $app != worker ]] || extra_excludes+=(--exclude='/wwwroot')
rsync -a --ignore-times --delete --chown=root:root --chmod=D755,F644 \
    --exclude='/PrivateUploads' --exclude='/App_Data' --exclude='/wwwroot/uploads' \
    --exclude='/appsettings.Production.json' --exclude='/appsettings.Development.json' \
    "${extra_excludes[@]}" "$source_path/" "$target_path/"
for pair in 'PrivateUploads:data/PrivateUploads' 'App_Data:data/App_Data' 'wwwroot/uploads:data/uploads'; do
    link=${pair%%:*}; destination="/var/lib/quanlynhansu/${pair#*:}"
    install -d -m 0755 "$(dirname -- "$target_path/$link")"
    [[ -L $target_path/$link ]] || ln -s -- "$destination" "$target_path/$link"
done
if [[ $was_active == true ]]; then
    systemctl start "quanlynhansu-$app.service"
    systemctl is-active --quiet "quanlynhansu-$app.service"
fi
echo "Updated $app only; restarted only if previously running. Review its journal and response."
