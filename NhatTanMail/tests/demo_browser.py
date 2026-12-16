"""Run Desktop and Mobile Demo workflows against an isolated local instance."""

import os
import time
from pathlib import Path
from uuid import uuid4
from datetime import UTC, datetime, timedelta
import base64
import hashlib
import hmac
from io import BytesIO
from zipfile import ZIP_DEFLATED, ZipFile
from xml.sax.saxutils import escape as xml_escape

from playwright.sync_api import expect, sync_playwright

BASE = os.environ.get("NHATTAN_TEST_URL", "http://127.0.0.1:5206")
ARTIFACTS = Path(__file__).resolve().parents[1] / "artifacts" / "screenshots"
PASSWORD = "DemoMail!2026"
STAMP = str(time.time_ns())[-8:]
SUBJECT = "Kiểm thử nội bộ " + STAMP


def snapshot(page, filename):
    ARTIFACTS.mkdir(parents=True, exist_ok=True)
    page.screenshot(path=ARTIFACTS / filename, animations="disabled",
                    full_page=not filename.startswith("mobile-"), scale="css")


def login(page, account, capture=None):
    page.goto(BASE + "/Account/Login")
    if capture:
        snapshot(page, capture)
    page.locator("[name=email]").fill(account + "@nhattangroup.vn")
    page.locator("[name=password]").fill(PASSWORD)
    page.get_by_role("button", name="Đăng nhập", exact=True).click()
    page.wait_for_url(BASE + "/")


def api(page, path, method="GET", body=None):
    return page.evaluate(
        """async ([path, method, body]) => {
            const headers = {'X-CSRF-TOKEN':document.querySelector('#csrf input').value};
            if (body !== null) headers['Content-Type'] = 'application/json';
            const response = await fetch(path, {method, headers, body:body === null ? undefined : JSON.stringify(body)});
            const text = await response.text();
            let payload;
            try { payload = JSON.parse(text); } catch { payload = text; }
            return [response.status,payload,response.headers.get('Cache-Control')];
        }""",
        [path, method, body],
    )


def mail_list(page, folder):
    status, result, _ = api(page, "/api/mail?folder=" + folder)
    assert status == 200, result
    return result["items"]


def wait_for_mail(page, folder, title):
    deadline = time.monotonic() + 12
    while time.monotonic() < deadline:
        found = next((x for x in mail_list(page, folder) if x["subject"] == title), None)
        if found:
            return found
        page.wait_for_timeout(250)
    raise AssertionError(f"Missing {title!r} in {folder!r}")


def desktop(browser):
    context = browser.new_context(viewport={"width": 1440, "height": 960}, locale="vi-VN",
                                  timezone_id="Asia/Ho_Chi_Minh")
    page = context.new_page()
    errors = []
    page.on("pageerror", lambda error: errors.append(str(error)))
    login(page, "minh", "desktop-login.png")
    expect(page.locator("#messages")).to_contain_text("Kế hoạch triển khai tuần này")
    snapshot(page, "desktop-inbox.png")

    page.get_by_role("button", name="Kế hoạch triển khai tuần này", exact=False).first.click()
    expect(page.locator("#reader")).to_contain_text("Chào anh Minh")
    expect(page.get_by_role("link", name="Ghi-chu.txt")).to_be_visible()
    with page.expect_download() as download:
        page.get_by_role("link", name="Ghi-chu.txt").click()
    assert download.value.suggested_filename == "Ghi-chu.txt"
    snapshot(page, "desktop-reading.png")
    page.get_by_role("button", name="Trả lời", exact=True).click()
    expect(page.locator(".composer input[name=to]")).to_have_value("linh@nhattangroup.vn")
    page.get_by_role("button", name="Lưu và đóng").click()
    expect(page.locator(".composer")).to_have_count(0)
    page.get_by_role("button", name="Quay về danh sách").click()

    page.get_by_role("button", name="Tìm kiếm nâng cao").click()
    page.locator("#advanced input[name=subject]").fill("triển khai")
    page.get_by_role("button", name="Tìm thư", exact=True).click()
    expect(page.locator("#view-title")).to_have_text("Kết quả tìm kiếm")
    expect(page.locator("#messages")).to_contain_text("Kế hoạch triển khai tuần này")
    page.get_by_role("button", name="Hộp thư đến", exact=False).first.click()
    expect(page.locator("#messages")).to_contain_text("Kế hoạch triển khai tuần này")
    first = mail_list(page, "inbox")[0]
    assert api(page, "/api/mail/action", "POST", {"ids":[first["id"]], "operation":"star"})[0] == 204
    assert any(x["id"] == first["id"] for x in mail_list(page, "starred"))
    assert api(page, "/api/mail/action", "POST", {"ids":[first["id"]], "operation":"trash"})[0] == 204
    assert any(x["id"] == first["id"] for x in mail_list(page, "trash"))
    assert api(page, "/api/mail/action", "POST", {"ids":[first["id"]], "operation":"restore"})[0] == 204
    label_name = "Nhãn kiểm thử " + STAMP
    assert api(page, "/api/folders", "POST", {"name":label_name,"type":"label"})[0] == 204
    label = next(x for x in api(page, "/api/folders")[1] if x["name"] == label_name)
    assert api(page, "/api/mail/action", "POST", {"ids":[first["id"]], "operation":"label","target":label["id"]})[0] == 204
    assert any(x["id"] == first["id"] for x in mail_list(page, label["id"]))
    assert any(x["id"] == first["id"] for x in mail_list(page, "inbox"))
    draft_id = str(uuid4())
    html = '<p>An toàn</p><img src="https://example.invalid/pixel.png" onerror="alert(1)"><script>alert(2)</script>'
    assert api(page, "/api/draft", "POST", {"id":draft_id,"to":"nobody@example.invalid","subject":"Kiểm thử hẹn giờ","html":html})[0] == 200
    safe = api(page, "/api/mail/" + draft_id)[1]["html"]
    assert "An toàn" in safe and "example.invalid" not in safe and "onerror" not in safe and "<script" not in safe
    due = (datetime.now(UTC) + timedelta(hours=2)).isoformat()
    assert api(page, "/api/send", "POST", {"id":draft_id,"due":due})[0] == 202
    assert api(page, "/api/jobs/" + draft_id + "/cancel", "POST", {})[0] == 204
    assert any(x["id"] == draft_id for x in mail_list(page, "drafts"))
    assert api(page, "/api/draft/" + draft_id, "DELETE")[0] == 204

    page.get_by_role("button", name="Soạn thư", exact=True).click()
    page.locator(".composer input[name=to]").fill("linh@nhattangroup.vn")
    page.locator(".composer input[name=subject]").fill(SUBJECT)
    page.locator(".compose-editor").fill("Thư kiểm thử vòng gửi và nhận của Nhật Tân Mail.")
    with page.expect_response(lambda response: response.request.method == "POST" and response.url.endswith("/file")) as upload:
        page.locator(".composer .file-input").set_input_files({
            "name":"demo.txt", "mimeType":"text/plain", "buffer":b"Attachment test."
        })
    assert upload.value.ok, (upload.value.status, upload.value.text())
    expect(page.locator(".compose-files")).to_contain_text("demo.txt")
    snapshot(page, "desktop-compose.png")
    page.get_by_role("button", name="Gửi", exact=True).click()
    expect(page.locator(".composer")).to_have_count(0)
    sent = wait_for_mail(page, "sent", SUBJECT)

    page.get_by_role("button", name="Danh bạ", exact=True).click()
    expect(page.locator("#other-view")).to_contain_text("Trần Khánh Linh")
    snapshot(page, "desktop-contacts.png")
    page.get_by_role("button", name="Cài đặt", exact=True).click()
    expect(page.locator("#other-view")).to_contain_text("Xác thực hai lớp")
    snapshot(page, "desktop-settings.png")
    page.locator("#preferences select[name=language]").select_option("en")
    page.locator("#preferences button").click()
    expect(page.locator("#view-title")).to_have_text("Settings")
    expect(page.get_by_role("button", name="Inbox", exact=False).first).to_be_visible()
    expect(page.get_by_role("heading", name="Two-factor authentication")).to_be_visible()
    expect(page.get_by_role("heading", name="Login sessions")).to_be_visible()
    page.get_by_role("button", name="Compose", exact=True).click()
    expect(page.get_by_role("textbox", name="Message body")).to_be_visible()
    expect(page.locator(".composer")).to_contain_text("Trân trọng")
    page.get_by_role("button", name="Save and close").click()
    expect(page.locator(".composer")).to_have_count(0)
    page.locator("#preferences select[name=language]").select_option("vi")
    page.locator("#preferences button").click()
    expect(page.locator("#view-title")).to_have_text("Cài đặt")
    page.get_by_role("button", name="Chế độ sáng hoặc tối").click()
    expect(page.locator("#mail-app")).to_have_attribute("data-theme","dark")
    page.get_by_role("button", name="Hộp thư đến", exact=False).first.click()
    expect(page.locator("#messages")).to_contain_text("Kế hoạch triển khai tuần này")
    page.get_by_role("button", name="Đổi bố cục đọc thư").click()
    page.get_by_role("button", name="Kế hoạch triển khai tuần này", exact=False).first.click()
    expect(page.locator("#mail-card")).to_have_class("mail-card show-reader split")
    snapshot(page, "desktop-dark-split.png")
    page.get_by_role("button", name="Chế độ sáng hoặc tối").click()

    recipient = browser.new_context()
    second = recipient.new_page()
    login(second, "linh")
    received = wait_for_mail(second, "inbox", SUBJECT)
    assert received["id"] != sent["id"]
    status, message, cache = api(second, "/api/mail/" + received["id"])
    assert status == 200 and "kiểm thử vòng gửi" in message["html"] and cache == "no-store"
    assert api(second, "/api/mail/" + sent["id"])[0] == 404
    assert api(second, "/api/mail/" + received["id"] + "/file/" + message["files"][0]["id"])[0] == 200
    assert second.request.get(BASE + "/Admin").status == 403
    recipient.close()

    assert page.evaluate("""async () => {
        await navigator.serviceWorker.ready;
        const cache = await caches.open('nhattan-static-v1');
        const paths = (await cache.keys()).map(request => new URL(request.url).pathname).sort();
        return JSON.stringify(paths) === JSON.stringify(['/img/mail-192.png','/offline.html']);
    }""")
    context.set_offline(True)
    page.goto(BASE + "/Account/Login")
    expect(page.get_by_role("heading", name="Mất kết nối")).to_be_visible()
    assert not errors, errors
    context.close()


def xlsx_account(email):
    parts = {
        "[Content_Types].xml": """<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
        <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
        <Default Extension="xml" ContentType="application/xml"/>
        <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
        <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
        </Types>""",
        "_rels/.rels": """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
        <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
        </Relationships>""",
        "xl/workbook.xml": """<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"
        xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
        <sheets><sheet name="Accounts" sheetId="1" r:id="rId1"/></sheets></workbook>""",
        "xl/_rels/workbook.xml.rels": """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
        <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
        </Relationships>""",
    }
    rows = (("Email", "DisplayName", "Branch", "Department", "QuotaMiB", "Password"),
            (email, "Nhân viên nhập Excel", "Trụ sở", "Nhân sự", "512", PASSWORD))
    data = []
    for number, fields in enumerate(rows, 1):
        cells = "".join(f'<c r="{col}{number}" t="inlineStr"><is><t>{xml_escape(text)}</t></is></c>'
                        for col, text in zip("ABCDEF", fields))
        data.append(f'<row r="{number}">{cells}</row>')
    parts["xl/worksheets/sheet1.xml"] = ('<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">'
                                       '<sheetData>' + "".join(data) + '</sheetData></worksheet>')
    stream = BytesIO()
    with ZipFile(stream, "w", ZIP_DEFLATED) as archive:
        for name, contents in parts.items():
            archive.writestr(name, contents)
    return stream.getvalue()


def otp(secret):
    padded = secret + "=" * (-len(secret) % 8)
    mac = hmac.new(base64.b32decode(padded, casefold=True), int(time.time() // 30).to_bytes(8, "big"), hashlib.sha1).digest()
    offset = mac[-1] & 15
    return f"{(int.from_bytes(mac[offset:offset + 4], 'big') & 0x7fffffff) % 1000000:06d}"


def admin(browser):
    context = browser.new_context(viewport={"width": 1440, "height": 960}, locale="vi-VN")
    page = context.new_page()
    login(page, "admin")
    page.goto(BASE + "/Admin")
    expect(page.locator("#admin-content")).to_contain_text("Trạng thái dịch vụ")
    _, dashboard, _ = api(page, "/Admin/api/dashboard")
    assert dashboard["imap"] == "simulated" and dashboard["smtp"] == "simulated"
    snapshot(page,"desktop-admin-dashboard.png")
    page.get_by_role("button", name="Tài khoản", exact=True).click()
    expect(page.locator("#admin-content")).to_contain_text("minh@nhattangroup.vn")
    snapshot(page,"desktop-admin-accounts.png")
    page.get_by_role("button", name="Tạo tài khoản", exact=True).click()
    page.locator("#admin-dialog [name=email]").fill(f"demo{STAMP}@nhattangroup.vn")
    page.locator("#admin-dialog [name=displayName]").fill("Tài khoản kiểm thử")
    page.locator("#admin-dialog [name=password]").fill(PASSWORD)
    page.locator("#admin-dialog").get_by_role("button", name="Tạo tài khoản").click()
    expect(page.locator("#admin-dialog")).not_to_be_visible()
    expect(page.locator("#admin-content")).to_contain_text(f"demo{STAMP}@nhattangroup.vn")
    with page.expect_download() as download:
        page.get_by_role("link", name="Xuất Excel").click()
    assert download.value.suggested_filename.endswith(".xlsx")
    page.get_by_role("button", name="Nhập Excel").click()
    page.locator("#admin-dialog input[type=file]").set_input_files({
        "name":"import.xlsx", "mimeType":"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "buffer":xlsx_account(f"import{STAMP}@nhattangroup.vn")
    })
    page.locator("#admin-dialog").get_by_role("button",name="Nhập tài khoản").click()
    expect(page.locator("#admin-dialog")).to_contain_text("Đã tạo")
    page.locator("#admin-dialog").get_by_role("button", name="Đóng").click()
    page.get_by_role("button", name="Tên miền", exact=True).click()
    page.get_by_role("button", name="Kiểm tra DNS và TLS").click()
    page.locator("#admin-dialog").get_by_role("button", name="Kiểm tra", exact=True).click()
    expect(page.locator("#admin-dialog")).to_contain_text("DMARC")
    snapshot(page,"desktop-admin-dns.png")
    page.locator("#admin-dialog").get_by_role("button", name="Đóng").click()
    shared = "shared" + STAMP + "@nhattangroup.vn"
    assert api(page, "/Admin/api/addresses", "POST", {"key":shared,"type":"shared","value":"linh@nhattangroup.vn"})[0] == 204
    page.get_by_role("button", name="Địa chỉ email", exact=True).click()
    expect(page.locator("#admin-content")).to_contain_text(shared)
    snapshot(page,"desktop-admin-addresses.png")
    page.get_by_role("button", name="Bảo mật", exact=True).click()
    expect(page.locator("#admin-content")).to_contain_text("Nhật ký đăng nhập")
    snapshot(page,"desktop-admin-security.png")
    status, settings, _ = api(page, "/api/settings")
    assert status == 200
    assert api(page, "/api/settings", "POST", {**settings,"language":"en"})[0] == 204
    page.reload()
    expect(page.locator("#admin-title")).to_have_text("Overview")
    expect(page.get_by_role("link", name="Back to inbox")).to_be_visible()
    page.get_by_role("button", name="Accounts", exact=True).click()
    page.get_by_role("button", name="Create account", exact=True).click()
    expect(page.get_by_label("Initial password")).to_be_visible()
    page.get_by_role("button", name="Close").click()
    page.get_by_role("button", name="Email addresses", exact=True).click()
    expect(page.get_by_role("cell", name="Shared mailbox", exact=True)).to_be_visible()
    page.get_by_role("button", name="Security", exact=True).click()
    expect(page.get_by_role("heading", name="Sign-in and admin logs")).to_be_visible()
    snapshot(page,"desktop-admin-english.png")
    sender = browser.new_context()
    sender_page = sender.new_page()
    login(sender_page, "minh")
    draft = str(uuid4())
    title = "Thư gửi hộp dùng chung " + STAMP
    assert api(sender_page, "/api/draft", "POST", {"id":draft,"to":shared,"subject":title,"html":"<p>Thư chia sẻ</p>"})[0] == 200
    assert api(sender_page, "/api/send", "POST", {"id":draft})[0] == 202
    wait_for_mail(sender_page, "sent", title)
    assert not mail_list(sender_page, "shared:" + shared)
    recipient = browser.new_context()
    recipient_page = recipient.new_page()
    login(recipient_page, "linh")
    item = wait_for_mail(recipient_page, "shared:" + shared, title)
    assert api(recipient_page, "/api/mail/" + item["id"])[0] == 200
    assert api(sender_page, "/api/mail/" + item["id"])[0] == 404
    totp_status, key, _ = api(recipient_page, "/api/settings/totp/key", "POST", {})
    assert totp_status == 200
    enrollment_status, recovery, _ = api(recipient_page, "/api/settings/totp", "POST", {"code":otp(key["key"]),"enable":True})
    assert enrollment_status == 200 and len(recovery.get("recoveryCodes", [])) == 8, enrollment_status
    other = browser.new_context()
    challenged = other.new_page()
    challenged.goto(BASE + "/Account/Login")
    challenged.locator("[name=email]").fill("linh@nhattangroup.vn")
    challenged.locator("[name=password]").fill(PASSWORD)
    challenged.get_by_role("button", name="Đăng nhập", exact=True).click()
    expect(challenged.get_by_role("alert")).to_contain_text("Nhập mã")
    challenged.locator("[name=password]").fill(PASSWORD)
    challenged.locator("[name=code]").fill(otp(key["key"]))
    challenged.get_by_role("button", name="Đăng nhập", exact=True).click()
    challenged.wait_for_url(BASE + "/")
    status, sessions, _ = api(recipient_page, "/api/settings/sessions")
    assert status == 200 and len(sessions) == 2
    external = next(session for session in sessions if not session["current"])
    assert api(recipient_page, "/api/settings/sessions/" + external["id"], "DELETE")[0] == 204
    assert challenged.request.get(BASE + "/api/settings").status == 401
    assert api(recipient_page, "/api/settings/sessions/revoke", "POST", {})[0] == 204
    other.close()
    sender.close()
    recipient.close()
    context.close()


def mobile(browser, device):
    context = browser.new_context(**device, locale="vi-VN", timezone_id="Asia/Ho_Chi_Minh")
    page = context.new_page()
    page.goto(BASE + "/Account/Login")
    page.locator("#login-language").select_option("en")
    expect(page.get_by_role("button", name="Sign in", exact=True)).to_be_visible()
    page.reload()
    expect(page.get_by_label("Password", exact=True)).to_be_visible()
    page.locator("#login-language").select_option("vi")
    login(page, "minh", "mobile-login.png")
    expect(page.locator("#messages")).to_contain_text("Kế hoạch triển khai tuần này")
    assert page.evaluate("document.documentElement.scrollWidth <= window.innerWidth")
    snapshot(page, "mobile-inbox.png")
    page.get_by_role("button", name="Kế hoạch triển khai tuần này", exact=False).first.click()
    expect(page.locator("#reader")).to_contain_text("Chào anh Minh")
    snapshot(page, "mobile-reading.png")
    page.get_by_role("button", name="Quay về danh sách").click()
    page.get_by_role("button", name="Menu", exact=True).click()
    expect(page.get_by_role("button", name="Soạn thư")).to_be_visible()
    snapshot(page, "mobile-menu.png")
    page.get_by_role("button", name="Soạn thư").click()
    expect(page.locator(".composer")).to_be_visible()
    snapshot(page, "mobile-compose.png")
    context.close()


with sync_playwright() as playwright:
    browser = playwright.chromium.launch(channel=os.environ.get("NHATTAN_BROWSER", "msedge"))
    desktop(browser)
    print("PASS desktop: mailbox, reply, search, flags, labels, jobs, uploads, delivery, language, themes, PWA.", flush=True)
    admin(browser)
    print("PASS admin: accounts, Excel import/export, DNS simulation, shared mailbox ACL, TOTP and session revocation.", flush=True)
    browser.close()
    mobile_browser = playwright.webkit.launch()
    mobile(mobile_browser, playwright.devices["iPhone 13"])
    mobile_browser.close()
    print("PASS mobile WebKit: login, inbox, reader, drawer, composer.", flush=True)

