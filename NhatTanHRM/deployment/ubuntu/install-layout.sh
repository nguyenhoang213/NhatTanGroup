#!/usr/bin/env bash
# Prepare paths/configuration only. Does not start/enable apps, SQL, restore or migrate.
set -euo pipefail
[[ ${EUID} == 0 ]] || { echo 'Run as root to install service ownership.' >&2; exit 1; }
. /etc/os-release
[[ $ID == ubuntu && $VERSION_ID == 24.04 && $(uname -m) == x86_64 ]] || {
    echo 'Requires Ubuntu 24.04 x64.' >&2; exit 1;
}
source_dir=$(cd -- "$(dirname -- "$0")" && pwd)
if ! id quanlynhansu >/dev/null 2>&1; then
    useradd --system --user-group --home-dir /var/lib/quanlynhansu --shell /usr/sbin/nologin quanlynhansu
fi
[[ $(id -u quanlynhansu) != 0 ]] || exit 1
install -d -o root -g root -m 0755 /opt/quanlynhansu /opt/quanlynhansu/web /opt/quanlynhansu/worker /opt/quanlynhansu/native-sdk
install -d -o root -g quanlynhansu -m 0750 /etc/quanlynhansu
for directory in '' data data/PrivateUploads data/App_Data data/uploads keys spool ipc state; do
    install -d -o quanlynhansu -g quanlynhansu -m 0700 "/var/lib/quanlynhansu/$directory"
done
for app in common web worker; do
    if [[ ! -e /etc/quanlynhansu/$app.env ]]; then
        install -o root -g quanlynhansu -m 0640 "$source_dir/$app.env.example" "/etc/quanlynhansu/$app.env"
    fi
done
if [[ ! -e /etc/quanlynhansu/sql.env ]]; then
    install -o root -g root -m 0600 "$source_dir/sql.env.example" /etc/quanlynhansu/sql.env
fi
install -m 0644 "$source_dir/compose.sql.yml" /etc/quanlynhansu/compose.sql.yml
install -m 0644 "$source_dir/quanlynhansu-web.service" "$source_dir/quanlynhansu-worker.service" /etc/systemd/system/
install -m 0644 "$source_dir/nginx.conf" /etc/nginx/sites-available/quanlynhansu
systemctl daemon-reload
echo 'Layout installed. No app/SQL service was started; fill private config and commission explicitly.'
