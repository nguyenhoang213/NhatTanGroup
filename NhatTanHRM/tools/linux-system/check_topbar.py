"""Visual alignment check using actual partial buttons and CSS, without a database login."""
import json
import os
from pathlib import Path
import re
from urllib.parse import urlparse
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
repo = Path(__file__).resolve().parents[2]
web = repo / 'src/NhatTanHRM.Web/wwwroot'
output = repo / 'artifacts/isup-linux-probe'
def button(path):
    text = (repo / path).read_text(encoding='utf-8-sig')
    return re.search(r'<button\b[\s\S]*?</button>', text).group().replace('@total', '0')
bell = button('src/NhatTanHRM.Web/Views/Shared/Components/HeaderNotifications/Default.cshtml')
account = button('src/NhatTanHRM.Web/Views/Shared/_AccountMenu.cshtml')
css = ['lib/bootstrap/dist/css/bootstrap.min.css', 'lib/bootstrap-icons/bootstrap-icons.min.css',
       'css/notifications.css', 'css/app-layout.css', 'css/design-system.css']
html = '<html><head><meta name="viewport" content="width=device-width,initial-scale=1">' + ''.join(
    '<link rel="stylesheet" href="http://topbar.test/' + file + '">' for file in css) + '</head>' + f'''
<body class="hrms-ui"><header class="topbar"><div class="topbar-heading">Thanh đầu trang thử</div>
<div class="user-info"><div class="dropdown">{bell}<div class="dropdown-menu topbar-notification-menu">Thông báo thử</div></div>
<div class="dropdown account-menu">{account}<ul class="dropdown-menu dropdown-menu-end"><li>Tài khoản thử</li></ul></div></div></header>
<script src="http://topbar.test/lib/bootstrap/dist/js/bootstrap.bundle.min.js"></script></body></html>'''
rows = []
with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)
    for width, label, expected in [(1366, 'desktop', 40), (390, 'mobile', 44)]:
        page = browser.new_page(viewport={'width': width, 'height': 600})
        def asset(route):
            path = (web / urlparse(route.request.url).path.lstrip('/')).resolve()
            path.relative_to(web.resolve())
            route.fulfill(path=str(path))
        page.route('http://topbar.test/**', asset)
        page.set_content(html, wait_until='networkidle')
        actions = [page.locator('#headerNotifications'), page.get_by_role('button', name='Menu tài khoản')]
        boxes = [element.bounding_box() for element in actions]
        assert all(box['width'] == expected and box['height'] == expected for box in boxes), (label, boxes)
        assert abs(boxes[0]['y'] - boxes[1]['y']) < .5, (label, boxes)
        icons = [element.locator('i').bounding_box() for element in actions]
        centers = [box['y'] + box['height'] / 2 for box in icons]
        assert abs(centers[0] - centers[1]) < .5, (label, icons)
        page.locator('.user-info').screenshot(path=str(output / ('topbar-alignment-' + label + '.png')))
        for element in actions:
            element.click()
            assert element.get_attribute('aria-expanded') == 'true'
            page.keyboard.press('Escape')
            assert element.get_attribute('aria-expanded') == 'false'
        rows.append({'viewport': label, 'buttons': boxes, 'icon_centers': centers, 'dropdown_keyboard': 'passed'})
        print('PASS ' + label + ': equal button dimensions, aligned icons, dropdown click and Escape', flush=True)
        page.close()
    browser.close()
(output / 'topbar-alignment.json').write_text(json.dumps(rows, indent=2), encoding='utf-8')
