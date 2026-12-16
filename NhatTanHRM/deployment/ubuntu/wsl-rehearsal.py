"""Run ONLY in the dedicated Ubuntu-24.04 WSL lab. No HRM_DB copy/restore or device writes.

Uses real systemd units, native SDK, named pipes, Docker Express and publish.sh.
The application units are temporarily overridden with the existing Linux test
runner and EF InMemory. Never run this helper on a VPS/production host.
"""
import http.server
import json
import os
from pathlib import Path
import secrets
import shutil
import ssl
import subprocess
import sys
import threading
import time
import urllib.request

REPO = Path(__file__).resolve().parents[2]
SOURCE = Path(__file__).resolve().parent
BUILD = REPO / "artifacts/linux-production"
REPORT = BUILD / "wsl-rehearsal.json"
ROOT = Path("/var/lib/quanlynhansu")
APP = Path("/opt/quanlynhansu")
COMPOSE = ["docker", "compose", "-f", "/etc/quanlynhansu/compose.sql.yml"]
CHECKS = []


def run(args, **kwargs):
    return subprocess.run([str(a) for a in args], check=True, **kwargs)


def output(args):
    return run(args, capture_output=True, text=True).stdout.strip()


def check(ok, name):
    CHECKS.append({"check": name, "passed": bool(ok)})
    REPORT.write_text(json.dumps(CHECKS, ensure_ascii=False, indent=2), encoding="utf-8")
    print(("PASS " if ok else "FAIL ") + name, flush=True)
    if not ok:
        raise RuntimeError(name)


def wait_for_native():
    deadline = time.monotonic() + 30
    while time.monotonic() < deadline:
        listeners = output(["ss", "-Hlnt"])
        if all(f"127.0.0.1:{port} " in listeners for port in (7660, 7661)):
            return
        time.sleep(0.25)
    raise RuntimeError("Native loopback listeners did not start; inspect fixture Worker journal.")


def sql(query):
    # Credential stays in the container environment, never in command arguments/logs.
    return output(COMPOSE + ["exec", "-T", "sql", "bash", "-c",
        'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -h -1 -W -Q "$1"',
        "fixture", query])


def main():
    if os.geteuid() != 0 or "microsoft" not in Path("/proc/sys/kernel/osrelease").read_text().lower():
        raise SystemExit("Dedicated WSL lab only; never run on a VPS.")
    if 'VERSION_ID="24.04"' not in Path("/etc/os-release").read_text():
        raise SystemExit("Requires the dedicated Ubuntu-24.04 WSL distro.")
    for app in ("web", "worker"):
        if subprocess.run(["systemctl", "is-active", "--quiet", f"quanlynhansu-{app}" ]).returncode == 0:
            raise SystemExit("An application service is already active; inspect it before rehearsing.")
    resume = sys.argv[1:] == ["--resume-empty-fixture"]
    existing = subprocess.run(COMPOSE + ["ps", "-q", "sql"], capture_output=True).stdout.strip()
    if existing and not resume:
        raise SystemExit("SQL fixture already exists; inspect and use --resume-empty-fixture only for this empty lab.")
    if existing and sql("SET NOCOUNT ON; SELECT COUNT(*) FROM sys.databases WHERE database_id>4;") != "0":
        raise SystemExit("User databases detected; this helper cannot run.")
    run(["bash", SOURCE / "install-layout.sh"])
    for script in ("install-layout.sh", "publish.sh"):
        run(["bash", "-n", SOURCE / script])
    run(["systemd-analyze", "verify", "/etc/systemd/system/quanlynhansu-web.service", "/etc/systemd/system/quanlynhansu-worker.service"])
    check(True, "Ubuntu 24.04 x64 layout and independent systemd unit syntax")
    sdk = REPO / "artifacts/isup-linux-probe/package/runtimes/linux-x64/native"
    run(["rsync", "-a", "--chown=root:root", "--chmod=D755,F644", str(sdk) + "/", str(APP / "native-sdk") + "/"])
    for lib in ("libHCISUPCMS.so", "libHCISUPAlarm.so"):
        native_env = dict(os.environ, LD_LIBRARY_PATH=str(APP / "native-sdk") + ":" + str(APP / "native-sdk/HCAapSDKCom"))
        deps = run(["ldd", APP / "native-sdk" / lib], env=native_env, capture_output=True, text=True).stdout
        check("not found" not in deps, "Ubuntu 24.04 native dependency resolution: " + lib)
    run(["rsync", "-a", "--chown=root:root", "--chmod=D755,F644", str(BUILD / "tests") + "/", str(APP / "rehearsal-tests") + "/"])
    fixture = ROOT / ("rehearsal-" + time.strftime("%Y%m%d-%H%M%S"))
    dll = APP / "rehearsal-tests/NhatTanHRM.Tests.dll"
    run(["runuser", "-u", "quanlynhansu", "--", "/usr/bin/dotnet", dll, "--suite", "linux", "--service-probe-prepare", fixture])
    # Only this new WSL lab gets a random synthetic SQL credential.
    sql_env = Path("/etc/quanlynhansu/sql.env")
    if "REPLACE_WITH_UNIQUE_STRONG_PASSWORD" in sql_env.read_text():
        sql_env.write_text("MSSQL_SA_PASSWORD=" + secrets.token_urlsafe(32) + "Aa7!\n")
    elif not resume:
        raise SystemExit("Existing SQL credentials detected; do not overwrite.")
    sql_env.chmod(0o600)
    run(COMPOSE + ["config", "--quiet"])
    run(COMPOSE + ["up", "-d", "sql"])
    deadline = time.monotonic() + 90
    while True:
        try:
            version = sql("SET NOCOUNT ON; SELECT CONVERT(varchar(20),SERVERPROPERTY('ProductVersion'))+'|'+CONVERT(varchar(80),SERVERPROPERTY('Edition'))+'|'+host_platform FROM sys.dm_os_host_info;")
            break
        except subprocess.CalledProcessError:
            if time.monotonic() >= deadline:
                raise
            time.sleep(1)
    check(version.startswith("17.") and "Express" in version and "Linux" in version, "SQL Server 2025 Express runs on Linux: " + version)
    check(sql("SET NOCOUNT ON; SELECT COUNT(*) FROM sys.databases WHERE name='HRM_DB';") == "0", "No HRM_DB is created, restored or modified in the WSL Docker fixture")
    checks = sql("""SET NOCOUNT ON; USE tempdb; BEGIN TRAN;
DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'HRM.WSL.SyntheticCompatibility', @LockMode='Exclusive', @LockOwner='Transaction';
IF @r < 0 THROW 51000,'Application lock failed',1;
CREATE TABLE #Probe(Id int PRIMARY KEY, Amount decimal(18,2), Version rowversion);
INSERT #Probe(Id,Amount) VALUES(1,1.25);
DECLARE @v binary(8)=(SELECT Version FROM #Probe);
UPDATE #Probe SET Amount=2.50 WHERE Id=1 AND Version=@v;
IF @@ROWCOUNT<>1 THROW 51000,'RowVersion update failed',1;
IF @v=(SELECT Version FROM #Probe) THROW 51000,'RowVersion did not change',1;
IF JSON_VALUE(N'{"ok":1}','$.ok') <> '1' THROW 51000,'JSON failed',1;
ROLLBACK; SELECT 'PASS';""")
    check(checks.endswith("PASS"), "SQL Express transaction, application lock, RowVersion, decimal and JSON using tempdb only")
    container = output(COMPOSE + ["ps", "-q", "sql"])
    bindings = json.loads(output(["docker", "inspect", "--format", "{{json .HostConfig.PortBindings}}", container]))
    check(bindings["1433/tcp"] == [{"HostIp": "127.0.0.1", "HostPort": "1433"}], "SQL Docker exposes port 1433 only on IPv4 loopback")
    started = output(["docker", "inspect", "--format", "{{.State.StartedAt}}", container])
    volumes = json.loads(output(["docker", "inspect", "--format", "{{json .Mounts}}", container]))
    check(any(v.get("Name") == "quanlynhansu_sql_data" and v["Destination"] == "/var/opt/mssql" for v in volumes), "SQL data uses the dedicated persistent Docker volume")
    run(COMPOSE + ["exec", "-T", "sql", "touch", "/var/opt/mssql/wsl-persistence-probe"])
    overrides = []
    nginx_config = None
    try:
        for app, mode in (("worker", "server"), ("web", "client")):
            directory = Path(f"/run/systemd/system/quanlynhansu-{app}.service.d")
            directory.mkdir(parents=True, exist_ok=True)
            override = directory / "wsl-rehearsal.conf"
            if override.exists():
                raise RuntimeError("Old fixture override exists; inspect first.")
            override.write_text("[Service]\nExecStart=\n" + f"ExecStart=/usr/bin/dotnet {dll} --suite linux --service-probe-{mode} {fixture}\n" +
                "Environment=Isup__SdkPath=/opt/quanlynhansu/native-sdk\nRestart=no\n" +
                ("Type=oneshot\nRemainAfterExit=yes\n" if app == "web" else ""))
            overrides.append(override)
            # Units require their real publish working directories, prepared by layout.
        run(["systemctl", "daemon-reload"])
        run(["systemctl", "start", "quanlynhansu-worker"])
        wait_for_native()
        pid = output(["systemctl", "show", "-p", "MainPID", "--value", "quanlynhansu-worker"])
        check(Path(f"/proc/{pid}/status").read_text().split("Uid:")[1].split()[0] != "0", "Native CMS/Alarm and command Worker run as non-root under systemd on ports 7660/7661")
        run(["systemctl", "start", "quanlynhansu-web"])
        check(output(["systemctl", "show", "-p", "Result", "--value", "quanlynhansu-web"]) == "success", "Two actual service units exchange production IPC and shared-key sample; SDK is read-only and storage writable")
        denied_env = dict(os.environ, TMPDIR=str(ROOT / "ipc"))
        run(["/usr/bin/dotnet", dll, "--suite", "linux", "--service-probe-denied", fixture], env=denied_env)
        check(True, "A different Linux UID is rejected by the existing CurrentUserOnly IPC")
        sentinel = ROOT / "data/PrivateUploads/wsl-preservation-probe"
        run(["runuser", "-u", "quanlynhansu", "--", "touch", sentinel])
        run(["bash", SOURCE / "publish.sh", "web", BUILD / "web"])
        check(output(["systemctl", "show", "-p", "MainPID", "--value", "quanlynhansu-worker"]) == pid, "Publishing Website leaves Worker PID unchanged")
        run(["bash", SOURCE / "publish.sh", "worker", BUILD / "worker"])
        wait_for_native()
        check(sentinel.exists(), "Publishing both apps preserves externally stored business attachment sentinel")
        check(output(["docker", "inspect", "--format", "{{.State.StartedAt}}", container]) == started, "Publishing either app never restarts or stops SQL Server")
        run(["systemctl", "restart", "quanlynhansu-web"])
        check(output(["systemctl", "show", "-p", "Result", "--value", "quanlynhansu-web"]) == "success", "IPC and shared keys work again after independent Worker publish/restart")
        run(COMPOSE + ["restart", "sql"])
        check(output(COMPOSE + ["exec", "-T", "sql", "test", "-f", "/var/opt/mssql/wsl-persistence-probe"]) == "", "Persistent SQL volume survives a container restart")
        for app in ("web", "worker"):
            journal = output(["journalctl", "-u", f"quanlynhansu-{app}", "--no-pager", "-n", "80"])
            (BUILD / f"wsl-{app}-fixture.log").write_text(journal, encoding="utf-8")
        check_nginx(fixture)
    finally:
        for app in ("web", "worker"):
            subprocess.run(["systemctl", "stop", f"quanlynhansu-{app}"])
        for override in overrides:
            override.unlink()
        run(["systemctl", "daemon-reload"])
    check(True, "Fixture application services stopped and their runtime overrides removed; no Production deployment")


def check_nginx(fixture):
    cert, key = fixture / "nginx.crt", fixture / "nginx.key"
    run(["openssl", "req", "-x509", "-newkey", "rsa:2048", "-nodes", "-days", "1", "-subj", "/CN=one.nhattangroup.vn", "-keyout", key, "-out", cert], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    template = (SOURCE / "nginx.conf").read_text()
    template = template.replace("listen 80;", "listen 127.0.0.1:18080;").replace("listen 443 ssl;", "listen 127.0.0.1:18443 ssl;")
    template = template.replace("/etc/letsencrypt/live/one.nhattangroup.vn/fullchain.pem", str(cert)).replace("/etc/letsencrypt/live/one.nhattangroup.vn/privkey.pem", str(key))
    template = template.replace("127.0.0.1:5086", "127.0.0.1:5096")
    config = fixture / "nginx-test.conf"
    config.write_text(f"pid {fixture}/nginx.pid;\nerror_log {fixture}/nginx-error.log;\nevents {{}}\nhttp {{ access_log off;\n" + template + "\n}\n")
    class Handler(http.server.BaseHTTPRequestHandler):
        def do_GET(self):
            payload = json.dumps({"path": self.path, "proto": self.headers.get("X-Forwarded-Proto"), "ip": self.headers.get("X-Forwarded-For")}).encode()
            self.send_response(200); self.end_headers(); self.wfile.write(payload)
        def log_message(self, *args):
            pass
    backend = http.server.HTTPServer(("127.0.0.1",5096), Handler)
    thread = threading.Thread(target=backend.serve_forever,daemon=True); thread.start()
    run(["nginx", "-t", "-c", config])
    run(["nginx", "-c", config])
    try:
        request = urllib.request.Request("https://127.0.0.1:18443/uploads/private-probe", headers={"Host":"one.nhattangroup.vn", "X-Forwarded-For":"198.51.100.99"})
        with urllib.request.urlopen(request, context=ssl._create_unverified_context(), timeout=5) as response:
            received = json.load(response)
        check(received == {"path":"/uploads/private-probe", "proto":"https", "ip":"127.0.0.1"}, "Nginx TLS forwards uploads to the app and replaces spoofed client forwarding headers")
    finally:
        run(["nginx", "-s", "quit", "-c", config]); backend.shutdown(); backend.server_close()


if __name__ == "__main__":
    main()
