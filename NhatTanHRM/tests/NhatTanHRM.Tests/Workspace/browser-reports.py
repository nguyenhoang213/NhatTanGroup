"""Current report UI: production JS, isolated DOM and intercepted AJAX; no SQL writes."""
import json
from urllib.parse import urlparse, parse_qs
from playwright.sync_api import sync_playwright

checks = 0

def check(name, ok):
    global checks
    assert ok, name
    checks += 1
    print("PASS:", name)

state = {"filter": {"mode": "workspace", "workspaceId": 10, "tab": "details"}, "charts": {}, "layout": {"tab": "details", "widgets": [], "columns": []}, "defaults": {"widgets": [], "columns": []}}
html = '''<div class="wr-page" data-index-url="/WorkReports/Index"><div id="wmRefreshArea">
<script type="application/json" class="wr-data">__STATE__</script>
<form class="wr-filter" method="get"><input name="Mode" value="workspace" type="hidden"><input name="WorkspaceId" value="10" type="hidden"><input name="Tab" value="details" type="hidden"><input name="DatePreset" value="custom" type="hidden">
<input name="From" type="date" value="2026-12-01"><input name="To" type="date" value="2026-12-05">
<select name="DateBasis"><option value="created">Created</option><option value="due">Due</option></select><select name="EmployeeId"><option value="2">Employee</option></select><select name="GroupId"><option value="7">Group</option></select><select name="Status"><option value="InProgress">In progress</option></select><select name="Priority"><option value="High">High</option></select><select name="Dimension"><option value="employee">Employee</option><option value="status">Status</option></select>
<button>Filter</button></form>
<a data-wr-link id="drill" href="/WorkReports/Index?Mode=workspace&amp;WorkspaceId=10&amp;EmployeeId=2&amp;GroupId=7&amp;Status=InProgress&amp;Priority=High&amp;Metric=overdue&amp;Page=1">Overdue</a>
</div></div>'''.replace("__STATE__", json.dumps(state))

with sync_playwright() as p:
    browser = p.chromium.launch(channel="msedge", headless=True)
    page = browser.new_page()
    requests = []
    def route(req):
        requests.append(req.request.url)
        req.fulfill(status=200, content_type="text/html", body=html)
    page.route("**/*", route)
    page.goto("https://fixture.invalid/report")
    page.evaluate("""() => {
        window.navigations=[]; window.marker=1;
        window.refreshWorkList=async (url, navigate)=>{ navigations.push(String(url)); };
    }""")
    page.add_script_tag(path="src/NhatTanHRM.Web/wwwroot/js/work-reports.js")
    page.locator("[name=From]").fill("2026-12-06")
    page.locator("button").click()
    check("Reversed dates prevent AJAX and document navigation", page.evaluate("navigations.length") == 0 and len(requests) == 1)
    check("Invalid range announces an accessible error", page.locator(".wr-error[role=alert]").count() == 1 and bool(page.locator(".wr-error").inner_text()))
    page.locator("[name=From]").fill("2026-12-01")
    page.locator("[name=DateBasis]").select_option("due")
    page.locator("[name=Dimension]").select_option("status")
    page.locator("button").click()
    page.wait_for_function("navigations.length===1")
    query = parse_qs(urlparse(page.evaluate("navigations[0]")).query)
    check("AJAX preserves employee and workspace scope", query["Mode"] == ["workspace"] and query["WorkspaceId"] == ["10"] and query["EmployeeId"] == ["2"])
    check("AJAX preserves grouping, status and priority", query["Dimension"] == ["status"] and query["GroupId"] == ["7"] and query["Status"] == ["InProgress"] and query["Priority"] == ["High"])
    check("Date basis and inclusive dates submitted", query["DateBasis"] == ["due"] and query["From"] == ["2026-12-01"] and query["To"] == ["2026-12-05"])
    check("Changed filters reset both result pagers", query["Page"] == ["1"] and query["GroupPage"] == ["1"])
    check("Successful AJAX removes the earlier error", page.locator(".wr-error").count() == 0)
    page.locator("#drill").click()
    page.wait_for_function("navigations.length===2")
    drill = parse_qs(urlparse(page.evaluate("navigations[1]")).query)
    check("Drilldown retains metric, employee and workspace", drill["Metric"] == ["overdue"] and drill["EmployeeId"] == ["2"] and drill["WorkspaceId"] == ["10"])
    page.locator("[name=From]").fill("2026-12-05")
    page.locator("button").click()
    page.wait_for_function("navigations.length===3")
    check("Same-day range remains valid", parse_qs(urlparse(page.evaluate("navigations[2]")).query)["From"] == ["2026-12-05"])
    check("Interactions preserve document and tab", page.evaluate("window.marker") == 1 and page.locator("[name=Tab]").input_value() == "details")
    check("No requests reach application or external services", len(requests) == 1 and requests[0].startswith("https://fixture.invalid/"))
    browser.close()
print(f"PASS: {checks} offline report AJAX checks; SQL/HTTP authorization not exercised.")
