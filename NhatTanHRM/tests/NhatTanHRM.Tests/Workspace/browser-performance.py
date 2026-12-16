"""Offline performance regressions: real JS/Bootstrap, synthetic HTML, mocked fetch, no application writes."""
from pathlib import Path
from playwright.sync_api import sync_playwright

root = Path(__file__).resolve().parents[3]
checks = 0

def check(name, condition):
    global checks
    assert condition, name
    checks += 1
    print("PASS:", name)

header = '''<div class="container-fluid"><div id="headerNotificationPanel" class="dropdown" data-browser-push-enabled="false" data-list-url="/Notifications/Header" data-count-url="/Notifications/UnreadCount">
<button type="button" id="headerNotifications" class="btn btn-light" data-bs-toggle="dropdown" aria-expanded="false" aria-label="Thông báo">Thông báo <span id="notificationUnreadBadge" hidden>0</span></button>
<div class="dropdown-menu"><div id="notificationHeaderList"></div><form id="notificationReadAll" action="/Notifications/ReadAll"><button type="submit">Đọc tất cả</button></form><div id="notificationHeaderStatus"></div></div>
</div><div id="browserNotificationStatus"></div></div>'''

with sync_playwright() as playwright:
    browser = playwright.chromium.launch(channel="msedge", headless=True)
    for width in [1280, 390]:
        page = browser.new_page(viewport={"width": width, "height": 700})
        page.route("**/*", lambda route: route.fulfill(status=200, content_type="text/html", body=header))
        page.goto("https://fixture.invalid/")
        page.add_style_tag(path=str(root / "src/NhatTanHRM.Web/wwwroot/lib/bootstrap/dist/css/bootstrap.min.css"))
        page.add_style_tag(path=str(root / "src/NhatTanHRM.Web/wwwroot/css/notifications.css"))
        page.add_script_tag(path=str(root / "src/NhatTanHRM.Web/wwwroot/lib/bootstrap/dist/js/bootstrap.bundle.min.js"))
        page.evaluate('''() => {
            window.mockOnline = true; window.mockHidden = false; window.intervals = new Map(); window.nextTimer = 1;
            Object.defineProperty(navigator, 'onLine', {get: () => mockOnline});
            Object.defineProperty(document, 'hidden', {get: () => mockHidden});
            window.setInterval = (callback, delay) => { const id = nextTimer++; intervals.set(id, {callback, delay}); return id; };
            window.clearInterval = id => intervals.delete(id);
            window.calls = 0; window.inFlight = 0; window.maxInFlight = 0;
            window.fetch = async url => {
                calls++; inFlight++; maxInFlight = Math.max(maxInFlight, inFlight);
                await new Promise(resolve => setTimeout(resolve, 30)); inFlight--;
                return String(url).includes('/Header') ? new Response('<div data-notification-unread-count="3">Thông báo mới</div>') : new Response('3');
            };
        }''')
        page.add_script_tag(path=str(root / "src/NhatTanHRM.Web/wwwroot/js/header-notifications.js"))
        check(f"{width}: polling defaults to 60 seconds", page.evaluate("[...intervals.values()].every(timer => timer.delay === 60000) && intervals.size === 1"))
        page.evaluate("document.dispatchEvent(new Event('notifications-changed'))")
        page.locator("#headerNotifications").click()
        page.wait_for_function("document.querySelector('#notificationHeaderList').textContent.includes('Thông báo mới')")
        check(f"{width}: dropdown works with Bootstrap loaded before module", page.locator(".dropdown-menu").is_visible())
        check(f"{width}: count/list requests never overlap", page.evaluate("maxInFlight === 1"))
        check(f"{width}: badge updates after queued list request", page.locator("#notificationUnreadBadge").inner_text() == "3")
        page.evaluate("mockHidden = true; document.dispatchEvent(new Event('visibilitychange'))")
        check(f"{width}: hidden tab stops polling timer", page.evaluate("intervals.size === 0"))
        page.evaluate("mockOnline = false; mockHidden = false; dispatchEvent(new Event('offline')); document.dispatchEvent(new Event('visibilitychange')); window.beforeOfflineCalls = calls; document.dispatchEvent(new Event('notifications-changed'))")
        page.wait_for_timeout(70)
        check(f"{width}: offline tab sends no poll", page.evaluate("calls === beforeOfflineCalls && intervals.size === 0"))
        page.evaluate("mockOnline = true; dispatchEvent(new Event('online'))")
        page.wait_for_function("calls > beforeOfflineCalls && inFlight === 0")
        check(f"{width}: reconnect refreshes and resumes timer", page.evaluate("intervals.size === 1 && maxInFlight === 1"))
        page.screenshot(path=str(root / f"artifacts/performance/notifications-{width}.png"))
        page.close()

    page = browser.new_page()
    fixture = '''<div class="wm-page"><form class="wm-bulk-form" method="post" action="/MyWork/Bulk"><input name="__RequestVerificationToken" value="token"><select name="Operation"><option value="priority">priority</option></select><span class="wm-selected-count"></span><button type="submit">Lưu</button><div class="wm-bulk-error"></div></form><div data-task-row="10" data-version="v1"><input class="wm-task-select" type="checkbox" checked></div></div>'''
    page.route("**/*", lambda route: route.fulfill(status=200, content_type="text/html", body=fixture))
    page.goto("https://fixture.invalid/MyWork")
    page.evaluate("() => { window.refreshes = 0; window.refreshWorkList = async () => refreshes++; window.fetch = async (url, options) => { window.sent = Object.fromEntries(options.body); return new Response('{}', {headers: {'content-type': 'application/json'}}); }; }")
    page.add_script_tag(path=str(root / "src/NhatTanHRM.Web/wwwroot/js/work-task-editing.js"))
    page.locator("button[type=submit]").click()
    page.wait_for_function("refreshes === 1")
    check("Bulk success refreshes in place with CSRF and RowVersion", page.evaluate("sent['Items[0].Id'] === '10' && sent['Items[0].RowVersion'] === 'v1' && sent.__RequestVerificationToken === 'token'") and page.url.endswith("/MyWork"))
    check("Bulk save control re-enabled", not page.locator("button[type=submit]").is_disabled())
    page.close()

    page = browser.new_page()
    tabs = '''<form id="wmKanbanToken"><input name="__RequestVerificationToken" value="token"></form><nav class="wm-space-tabs" data-can-save="true" data-save-url="/Workspaces/SaveTabs"><span class="ws-tab" data-workspace-id="3" data-version="v1" data-pinned="false"><button class="ws-pin"><i class="bi bi-pin-angle"></i></button></span></nav><div id="workspaceModal"></div><div id="workspaceModalBody"></div>'''
    page.route("**/*", lambda route: route.fulfill(status=200, content_type="text/html", body=tabs))
    page.goto("https://fixture.invalid/MyWork")
    page.evaluate("window.bootstrap = {Modal: {getOrCreateInstance: () => ({show() {}})}}; window.deny = false; window.fetch = async () => new Response(JSON.stringify({tabs:[{workspaceId:3,rowVersion:'v2',isPinned:true}]}), {status: deny ? 409 : 200, headers:{'content-type':'application/json'}}); window.alert = () => {}")
    page.add_script_tag(path=str(root / "src/NhatTanHRM.Web/wwwroot/js/workspaces.js"))
    page.locator(".ws-pin").click()
    page.wait_for_function("document.querySelector('.ws-tab').dataset.version === 'v2'")
    check("Pinning updates optimistic version without navigation", page.locator(".ws-tab").get_attribute("data-pinned") == "true" and page.url.endswith("/MyWork"))
    page.evaluate("deny = true")
    page.locator(".ws-pin").click()
    page.wait_for_timeout(80)
    check("Tab conflict restores last saved pinned state/version", page.locator(".ws-tab").get_attribute("data-pinned") == "true" and page.locator(".ws-tab").get_attribute("data-version") == "v2")
    page.close()

    page = browser.new_page()
    project_tabs = '''<form id="wmKanbanToken"><input name="__RequestVerificationToken" value="token"></form><nav class="wm-space-tabs" data-can-save="true" data-save-url="/SystemWork/SaveTabs"><a href="/SystemWork">Tất cả dự án</a>'''
    for project_id in [1, 2, 3]:
        project_tabs += f'<span class="ws-tab" data-workspace-id="{project_id}" data-version="" data-pinned="false" draggable="true"><a href="/SystemWork?workspaceId={project_id}" draggable="false">Dự án {project_id}</a></span>'
    project_tabs += '</nav><div id="workspaceModal"></div><div id="workspaceModalBody"></div>'
    page.route("**/*", lambda route: route.fulfill(status=200, content_type="text/html; charset=utf-8", body=project_tabs))
    page.goto("https://fixture.invalid/SystemWork")
    page.add_style_tag(path=str(root / "src/NhatTanHRM.Web/wwwroot/css/work-management.css"))
    page.evaluate("""() => {
        window.bootstrap = {Modal: {getOrCreateInstance: () => ({show() {}})}};
        window.saves = 0; window.deny = false; window.alert = () => {};
        window.fetch = async (url, options) => {
            window.sentUrl = url; window.sent = Object.fromEntries(options.body); saves++;
            return new Response(JSON.stringify({tabs:[1,2,3].map(id => ({workspaceId:id,rowVersion:'v'+saves,isPinned:false}))}),
                {status:deny?409:200, headers:{'content-type':'application/json'}});
        };
    }""")
    page.add_script_tag(path=str(root / "src/NhatTanHRM.Web/wwwroot/js/workspaces.js"))
    page.locator('[data-workspace-id="1"] a').drag_to(page.locator('[data-workspace-id="3"] a'))
    page.wait_for_function("window.saves === 1 && document.querySelector('.ws-tab').dataset.version === 'v1'")
    check("Project can be dragged to the final position", page.locator('.ws-tab').evaluate_all("tabs => tabs.map(t=>t.dataset.workspaceId)") == ['2','3','1'])
    check("Project order posts account preferences with CSRF", page.evaluate("sentUrl === '/SystemWork/SaveTabs' && sent['items[2].WorkspaceId'] === '1' && sent['items[2].SortOrder'] === '2' && sent.__RequestVerificationToken === 'token'"))
    page.locator('[data-workspace-id="1"] a').drag_to(page.locator('[data-workspace-id="2"] a'))
    page.wait_for_function("window.saves === 2 && document.querySelector('.ws-tab').dataset.version === 'v2'")
    check("Project can be dragged back to first position", page.locator('.ws-tab').evaluate_all("tabs => tabs.map(t=>t.dataset.workspaceId)") == ['1','2','3'])
    page.evaluate("deny = true")
    page.locator('[data-workspace-id="1"] a').drag_to(page.locator('[data-workspace-id="3"] a'))
    page.wait_for_function("window.saves === 3 && document.querySelector('.ws-tab').dataset.workspaceId === '1'")
    check("Rejected project order restores last saved order", page.locator('.ws-tab').evaluate_all("tabs => tabs.map(t=>t.dataset.workspaceId)") == ['1','2','3'])
    check("All projects remains fixed and dragging does not navigate", page.locator('.wm-space-tabs > :first-child').inner_text() == 'Tất cả dự án' and page.url.endswith('/SystemWork'))
    page.close()

    page = browser.new_page(viewport={"width":390,"height":700})
    listing = '''<form action="/Employee" data-server-filter><input type="text" name="keyword" id="searchEmployee"><input type="hidden" name="pageSize" value="25"></form><strong data-server-total>1</strong><div class="table-responsive"><table data-mobile-list><thead><tr><th>Họ tên</th></tr></thead><tbody><tr><td>Trước</td></tr></tbody></table></div><div data-server-paging><form><select id="pageSize" name="pageSize"><option>25</option></select></form><a href="/Employee?page=2">Sau</a></div>'''
    page.route("**/*", lambda route: route.fulfill(status=200, content_type="text/html", body=listing))
    page.goto("https://fixture.invalid/Employee")
    page.evaluate("""() => {
        window.fetch = async (url, options) => {
            window.lastListUrl = String(url); window.listHeader = options.headers['X-List-Refresh'];
            return new Response('<strong data-server-total>50</strong><div class="table-responsive"><table data-mobile-list><thead><tr><th>Họ tên</th></tr></thead><tbody><tr><td>Sau</td></tr></tbody></table></div><div data-server-paging><form><select id="pageSize" name="pageSize"><option>50</option></select></form><a href="/Employee?page=2&pageSize=50">Sau</a></div>');
        };
    }""")
    page.add_script_tag(path=str(root / "src/NhatTanHRM.Web/wwwroot/js/mobile-lists.js"))
    page.add_script_tag(path=str(root / "src/NhatTanHRM.Web/wwwroot/js/server-list.js"))
    page.evaluate("document.dispatchEvent(new Event('DOMContentLoaded'))")
    page.locator("#searchEmployee").fill("Nguyễn")
    page.wait_for_function("document.querySelector('[data-server-total]').textContent === '50'")
    check("Server search updates rows/count without losing input focus", page.locator("#searchEmployee").input_value() == "Nguyễn" and page.locator("#searchEmployee").evaluate("element=>element===document.activeElement"))
    check("Search uses partial header and carries full filter/page size", page.evaluate("listHeader === '1' && new URL(lastListUrl).searchParams.get('keyword') === 'Nguyễn' && document.querySelector('[data-server-filter] [name=pageSize]').value === '50'"))
    check("Partial result restores mobile cell labels", page.locator("tbody td").get_attribute("data-mobile-label") == "Họ tên")
    page.locator("[data-server-paging] a").click()
    page.wait_for_function("new URL(lastListUrl).searchParams.get('page') === '2'")
    page.wait_for_url("**/Employee?page=2&pageSize=50")
    check("Paging refreshes the table in place", page.url.endswith("page=2&pageSize=50"))
    browser.close()

print(f"PASS: {checks} offline performance browser checks; synthetic DOM, no authenticated HTTP/SQL writes.")
