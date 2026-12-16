"""Verify the MVC application's SQL Server flow with a temporary localhost database."""

from contextlib import contextmanager
from pathlib import Path
from tempfile import TemporaryDirectory
from uuid import uuid4
import os
import socket
import subprocess
import time

from playwright.sync_api import expect, sync_playwright


PROJECT = Path(__file__).resolve().parents[1] / "src" / "NhatTanMail.Web"
APP = PROJECT / "bin" / "Release" / "net10.0" / "NhatTanMail.dll"
DATABASE = "NhatTanMail_Verification_" + uuid4().hex
EMAIL = "sql-app@example.invalid"
PASSWORD = "OnlyForLocalSmoke!1" + uuid4().hex


def free_port():
    with socket.socket() as listener:
        listener.bind(("127.0.0.1", 0))
        return listener.getsockname()[1]


@contextmanager
def run_app(folder, url, bootstrap):
    environment = {
        **os.environ,
        "ASPNETCORE_ENVIRONMENT": "Production",
        "Mail__Mode": "Production",
        "Mail__ImapHost": "",
        "Mail__SmtpHost": "",
        "Mail__ApiBase": "",
        "Mail__ApiKey": "",
        "ConnectionStrings__NhatTanMail": (
            f"Server=localhost;Database={DATABASE};Integrated Security=True;"
            "Encrypt=True;TrustServerCertificate=True;Connect Timeout=5"
        ),
        "Security__KeyDirectory": str(folder / "keys"),
        "Database__ApplyMigrations": "true" if bootstrap else "false",
        "Bootstrap__Email": EMAIL if bootstrap else "",
        "Bootstrap__Password": PASSWORD if bootstrap else "",
    }
    log = folder / ("startup.log" if bootstrap else "restart.log")
    with log.open("w", encoding="utf-8") as output:
        process = subprocess.Popen(
            ["dotnet", str(APP), "--urls", url],
            cwd=PROJECT,
            env=environment,
            stdout=output,
            stderr=subprocess.STDOUT,
            creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0),
        )
        try:
            deadline = time.monotonic() + 25
            while time.monotonic() < deadline:
                if process.poll() is not None:
                    raise RuntimeError("SQL smoke app exited before listening.")
                if "Now listening on:" in log.read_text(encoding="utf-8", errors="replace"):
                    break
                time.sleep(0.15)
            else:
                raise RuntimeError("SQL smoke app did not become ready.")
            yield
        finally:
            if process.poll() is None:
                process.terminate()
                try:
                    process.wait(timeout=10)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait()


def sign_in(browser, url):
    context = browser.new_context(ignore_https_errors=True)
    page = context.new_page()
    page.goto(url + "/Account/Login")
    page.locator("[name=email]").fill(EMAIL)
    page.locator("[name=password]").fill(PASSWORD)
    page.locator(".login-submit").click()
    page.wait_for_url(url + "/")
    return context, page


def api(page, url, method="GET", body=None):
    return page.evaluate(
        """async ({url, method, body}) => {
            const headers = {'X-CSRF-TOKEN': document.querySelector('#csrf input').value};
            if (body !== null) headers['Content-Type'] = 'application/json';
            const response = await fetch(url, {
                method, headers, body: body === null ? undefined : JSON.stringify(body)
            });
            return [response.status, await response.json().catch(() => null)];
        }""",
        {"url": url, "method": method, "body": body},
    )


def main():
    if not APP.is_file():
        raise RuntimeError("Build the Release solution before running the SQL app smoke test.")
    url = f"https://127.0.0.1:{free_port()}"
    draft = str(uuid4())
    try:
        with TemporaryDirectory(prefix="nhattan-sql-app-") as temporary, sync_playwright() as playwright:
            folder = Path(temporary)
            chromium = playwright.chromium.launch(channel="msedge")
            with run_app(folder, url, bootstrap=True):
                context, page = sign_in(chromium, url)
                expect(page.locator("#mail-app")).to_have_attribute("data-demo", "false")
                assert api(page, "/api/mail?folder=inbox")[0] == 409
                assert api(page, "/api/draft", "POST", {
                    "id": draft, "subject": "Persistent SQL draft",
                    "to": "recipient@example.invalid", "html": "<p>Local verification</p>",
                })[0] == 200
                assert api(page, "/api/send", "POST", {"id": draft})[0] == 400
                page.goto(url + "/Admin")
                status, dashboard = api(page, "/Admin/api/dashboard")
                assert status == 200 and dashboard["total"] == 1 and dashboard["demo"] is False
                assert dashboard["imap"] == dashboard["smtp"] == "unconfigured"
                context.close()
            with run_app(folder, url, bootstrap=False):
                context, page = sign_in(chromium, url)
                status, payload = api(page, "/api/mail?folder=drafts")
                assert status == 200 and any(item["subject"] == "Persistent SQL draft" for item in payload["items"])
                assert api(page, "/api/jobs") == [200, []]
                context.close()
            chromium.close()
    finally:
        subprocess.run(
            ["sqlcmd", "-S", "localhost", "-E", "-C", "-b", "-d", "master", "-Q",
             f"IF DB_ID(N'{DATABASE}') IS NOT NULL BEGIN "
             f"ALTER DATABASE [{DATABASE}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; "
             f"DROP DATABASE [{DATABASE}]; END;"],
            check=True,
        )
    print("PASS SQL app: bootstrap, login, authorization and draft persistence after restart.")


if __name__ == "__main__":
    main()
