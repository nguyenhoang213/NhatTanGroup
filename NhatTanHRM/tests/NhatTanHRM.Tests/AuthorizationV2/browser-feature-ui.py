"""Synthetic local Razor/JS checks. All business HTTP requests are intercepted; no HRM_DB."""
import asyncio
import json
from pathlib import Path
from playwright.async_api import async_playwright

OUT = Path("artifacts/schedule-approval-news/ui")
OUT.mkdir(parents=True, exist_ok=True)

async def main():
    checks, errors, posted = [], [], []
    def check(name, value):
        if not value:
            raise AssertionError(name)
        checks.append(name)
    async with async_playwright() as p:
        browser = await p.chromium.launch(channel="msedge", headless=True)
        page = await browser.new_page(viewport={"width": 1366, "height": 900})
        def browser_error(error):
            errors.append(str(error))
            print("Browser error: " + str(error), flush=True)
        page.on("pageerror", browser_error)
        state = {"status": 1}
        sample = {"employeeId": 44, "employeeName": "NVTEST · Nhân viên mẫu <img src=x onerror=window.pwned=1>", "before": None,
                  "after": {"workDate": "2026-12-08", "isDayOff": True, "note": "<img src=x onerror=window.pwned=1>"}}
        async def api(route):
            request = route.request
            if "/Grid" in request.url:
                result = {"people": [{"id": 44, "code": "NVTEST", "name": "Nhân viên mẫu", "branchId": 7, "branchName": "Chi nhánh mẫu", "avatarPath": None}],
                          "shifts": [], "schedules": [], "leaves": [], "overtime": []}
            elif "/ReviewAction" in request.url:
                data = request.post_data_json
                check("Review POST carries CSRF token", bool(request.headers.get("requestverificationtoken")))
                check("Review POST carries displayed version", data["rowVersion"] == "AQ==")
                posted.append(data["action"])
                state["status"] = {"submit": 2, "approve": 3, "publish": 4}[data["action"]]
                result = {"message": "Đã xử lý bản lịch mẫu."}
            elif "/ReviewChanges" in request.url:
                result = [sample]
            elif "/Reviews" in request.url:
                status = state["status"]
                result = [{"id": 1, "branchId": 7, "branchName": "Chi nhánh mẫu", "status": status,
                           "rowVersion": "AQ==", "count": 26, "step": 2,
                           "actions": {1: ["submit"], 2: ["approve", "reject"], 3: ["publish", "revise", "discard"], 4: []}[status],
                           "changes": [sample] * 25}]
            else:
                raise AssertionError("Unexpected business request: " + request.url)
            await route.fulfill(status=200, content_type="application/json", body=json.dumps(result))
        await page.route("**/WorkSchedule/**", api)
        await page.goto("http://127.0.0.1:6063/preview/schedule")
        await page.get_by_role("button", name="Gửi HCNS", exact=True).wait_for()
        check("Workflow has separate confirmation and publication steps", "Công khai và tự gửi thông báo" in await page.locator(".schedule-review-steps").inner_text())
        await page.locator("#scheduleReviews summary").click()
        check("Comparison initially renders bounded preview", await page.locator("#scheduleReviews tbody tr").count() == 25)
        await page.get_by_role("button", name="Xem tiếp thay đổi").click()
        await page.wait_for_function("document.querySelectorAll('#scheduleReviews tbody tr').length === 26")
        check("Comparison loads the next page", await page.locator("#scheduleReviews tbody tr").count() == 26)
        check("Comparison renders user content as text", await page.locator("#scheduleReviews img").count() == 0)
        await page.get_by_role("button", name="Gửi HCNS", exact=True).click()
        await page.get_by_role("button", name="Xác nhận", exact=True).wait_for()
        check("Submit transitions to HCNS confirmation", state["status"] == 2)
        await page.get_by_role("button", name="Xác nhận", exact=True).click()
        await page.get_by_role("button", name="Công khai lịch", exact=True).wait_for()
        check("Confirmation still requires separate publication", state["status"] == 3)
        page.on("dialog", lambda dialog: dialog.accept())
        await page.get_by_role("button", name="Công khai lịch", exact=True).click()
        await page.wait_for_function("document.querySelector('#scheduleReviews').textContent.includes('Đã công khai')")
        check("Publish is explicit and follows confirmation", posted == ["submit", "approve", "publish"])
        check("No separate notification action exists", "Gửi thông báo" not in await page.locator("#scheduleReviews").inner_text())
        await page.screenshot(path=str(OUT / "schedule-1366.png"), full_page=True)
        for width in [1366, 390]:
            await page.set_viewport_size({"width": width, "height": 900})
            for name in ["approvers", "closing", "calendar", "article"]:
                response = await page.goto("http://127.0.0.1:6063/preview/" + name)
                check(f"Razor {name} returns HTTP 200 at {width}", response.status == 200)
                if name == "approvers":
                    check(f"Approvers have separate level cards at {width}", await page.locator(".approval-level-card").count() == 2)
                    await page.evaluate("""() => {
                        const panel=document.createElement('div');panel.id='approval-workflow-panel';
                        while(document.body.firstChild) panel.append(document.body.firstChild);
                        document.body.append(panel);
                        const type=document.createElement('select');type.id='approval-request-type';type.hidden=true;
                        type.dataset.url='/preview/approvers?fragment=1';type.dataset.branchId='7';type.dataset.searchUrl='/preview/search';
                        type.add(new Option('Lịch làm việc','WORK_SCHEDULE'));document.body.prepend(type);
                    }""")
                    await page.add_script_tag(url="http://127.0.0.1:6063/js/branch-workflow.js")
                    await page.locator(".approval-person-chip").first.wait_for()
                    check(f"Selected approvers are shown as removable names at {width}", await page.locator(".approval-person-chip").count() == 2)
                elif name == "closing":
                    check(f"Level 2 lock action is visible at {width}", await page.get_by_role("button", name="Khóa sửa công", exact=True).count() == 1)
                elif name == "calendar":
                    check(f"Calendar shows progress and deadline at {width}", "45%" in await page.locator(".personal-calendar-task-detail").inner_text() and "Hạn:" in await page.locator(".personal-calendar-task-detail").inner_text())
                    check(f"Calendar preserves task detail links at {width}", await page.locator(".personal-calendar-task-detail .wm-open-detail[data-task-id='801']").count() == 1)
                elif name == "article":
                    check(f"Article escapes uploaded text at {width}", "<script>alert('encoded')</script>" in await page.locator(".news-body").inner_text())
                    check(f"No article script executes at {width}", await page.evaluate("window.pwned === undefined"))
                check(f"Page has no horizontal overflow at {width}: {name}", await page.evaluate("document.documentElement.scrollWidth <= innerWidth + 1"))
                if name == "calendar" and width == 390:
                    check("Mobile calendar scrolls inside its own region", await page.locator(".personal-calendar").evaluate("n=>n.scrollWidth>n.clientWidth"))
                await page.screenshot(path=str(OUT / f"{name}-{width}.png"), full_page=True)
        check("No browser JavaScript errors", not errors)
        await browser.close()
    (OUT / "checks.json").write_text(json.dumps({"checks": checks, "errors": errors}, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"PASS: {len(checks)} synthetic Razor/browser checks; no business HTTP writes.")

asyncio.run(main())
