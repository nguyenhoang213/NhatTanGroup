#!/usr/bin/env bash
# Adapted from install-layout.sh. Existing SQL/Docker are intentionally not managed here.
set -euo pipefail
[[ $EUID == 0 ]] || { echo 'Run with sudo.' >&2; exit 1; }
. /etc/os-release
[[ $ID == ubuntu && $VERSION_ID == 24.04 && $(uname -m) == x86_64 ]] || exit 1
source_dir=$(cd -- "$(dirname -- "$0")" && pwd)
bundle=$(dirname -- "$source_dir")
id hrm >/dev/null
[[ $(id -u hrm) != 0 ]] || exit 1
for app in web worker; do
    if systemctl is-active --quiet "nhattangroup-hrm-$app"; then echo 'Initial layout requires target apps stopped; use publish.sh for updates.' >&2; exit 1; fi
    unit="/etc/systemd/system/nhattangroup-hrm-$app.service"
    if [[ -e $unit ]] && ! cmp -s "$unit" "$source_dir/nhattangroup-hrm-$app.service"; then
        echo "Existing unit differs: $unit. Review it against the bundled unit before installation; nothing overwritten." >&2
        exit 1
    fi
done
for root in /opt/nhattangroup/hrm /etc/nhattangroup/hrm /var/lib/nhattangroup/hrm; do
    [[ $(realpath -m -- "$root") == "$root" ]] || { echo 'Unexpected root symlink.' >&2; exit 1; }
done
install -d -o root -g root -m 0755 /opt/nhattangroup/hrm{,/web,/worker,/native-sdk}
install -d -o root -g hrm -m 0750 /etc/nhattangroup/hrm
for part in '' data data/PrivateUploads data/App_Data data/uploads keys spool ipc state; do
    install -d -o hrm -g hrm -m 0700 "/var/lib/nhattangroup/hrm/$part"
done
for app in common web worker; do
    target="/etc/nhattangroup/hrm/$app.env"
    [[ -e $target ]] || install -o root -g hrm -m 0640 "$source_dir/$app.env.example" "$target"
done
for app in web worker; do
    target="/etc/systemd/system/nhattangroup-hrm-$app.service"
    [[ -e $target ]] || install -m 0644 "$source_dir/nhattangroup-hrm-$app.service" "$target"
done
[[ -e /etc/nginx/sites-available/nhattangroup-hrm ]] || install -m 0644 "$source_dir/nginx.conf" /etc/nginx/sites-available/nhattangroup-hrm
[[ -e /etc/nginx/sites-available/nhattangroup-hrm-http ]] || install -m 0644 "$source_dir/nginx-http.conf" /etc/nginx/sites-available/nhattangroup-hrm-http
# Keep SDK read-only; diagnostics use XDG_DATA_HOME in the shared writable state directory.
rsync -a --chown=root:root --chmod=D755,F644 "$bundle/native-sdk/" /opt/nhattangroup/hrm/native-sdk/
systemctl daemon-reload
echo 'Application layout ready. No SQL, service enable/start, Nginx reload, migration or device operation performed.'
