"""Optional read-only map integration check. Credentials only come from process environment."""
import json
import os
import re
import sys
from html.parser import HTMLParser
from pathlib import Path
from urllib.parse import urlencode
from playwright.sync_api import sync_playwright

sys.stdout.reconfigure(encoding='utf-8')
sys.stderr.reconfigure(encoding='utf-8')

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'artifacts' / 'visual-builder'
OUT.mkdir(parents=True, exist_ok=True)
BASE = 'https://localhost:7240'


class MapInputs(HTMLParser):
    def __init__(self):
        super().__init__()
        self.inputs = []

    def handle_starttag(self, tag, attrs):
        values = dict(attrs)
        if values.get('data-nt-widget') == 'map' and values.get('data-nt-map', '').strip():
            self.inputs.append(values['data-nt-map'])


report = {'success': False, 'editedCmsContent': False, 'usedCmsMap': False}
try:
    with sync_playwright() as p:
        browser = p.chromium.launch(headless=True, channel='msedge')
        context = browser.new_context(ignore_https_errors=True, viewport={'width': 1200, 'height': 850})
        page = context.new_page()
        src = 'https://www.google.com/maps?q=21.0285%2C105.8542&output=embed'
        if os.environ.get('CMS_VERIFY_USERNAME') and os.environ.get('CMS_VERIFY_PASSWORD'):
            page.goto(BASE + '/admin/account/login')
            page.locator('#Email').fill(os.environ['CMS_VERIFY_USERNAME'])
            page.locator('#Password').fill(os.environ['CMS_VERIFY_PASSWORD'])
            with page.expect_navigation():
                page.locator('button[type=submit],button.button').click()
            if page.url != BASE + '/admin':
                raise RuntimeError('CMS login was not accepted; no content was edited.')
            for module in ['pages', 'home', 'sectors', 'brands', 'news', 'menus']:
                page.goto(BASE + '/admin/content?' + urlencode({'module': module, 'language': 'vi'}))
                links = page.locator('a[href^="/admin/designer/"]').evaluate_all('(items)=>items.map(item=>item.getAttribute("href"))')
                found = False
                for link in dict.fromkeys(links):
                    if not re.fullmatch(r'/admin/designer/[0-9a-fA-F-]{36}', link):
                        continue
                    response = page.request.get(BASE + link + '/data')
                    if response.status != 200:
                        continue
                    parser = MapInputs()
                    parser.feed(response.json()['html'])
                    if not parser.inputs:
                        continue
                    normalized = page.request.get(BASE + link + '/map?' + urlencode({'query': parser.inputs[0]}))
                    if normalized.status != 200:
                        raise RuntimeError('CMS map normalization failed: ' + normalized.text())
                    src = normalized.json()['src']
                    report['usedCmsMap'] = True
                    report['pageId'] = link.rsplit('/', 1)[-1]
                    found = True
                    break
                if found:
                    break
        # This context does not intercept Google traffic.
        report['embedUrl'] = src
        page.set_content('<!doctype html><html><body><iframe id="map-probe" title="Map" width="1100" height="700" referrerpolicy="strict-origin-when-cross-origin"></iframe></body></html>')
        page.locator('#map-probe').evaluate('(frame,src)=>frame.src=src', src)
        map_document = page.frame_locator('#map-probe')
        report.update(embedContext='iframe')
        try:
            map_document.locator('.gm-style').first.wait_for(timeout=30000)
        except Exception:
            page.screenshot(path=str(OUT / 'google-map-live-failure.png'), full_page=True)
            (OUT / 'google-map-live-failure.html').write_text(map_document.locator('html').evaluate('(el)=>el.outerHTML'), encoding='utf-8')
            report['body'] = map_document.locator('body').inner_text()[:800]
            raise
        page.wait_for_timeout(5000)
        page.locator('#map-probe').screenshot(path=str(OUT / 'google-map-live.png'))
        report.update(success=True, embedUrl=src,
                      mapContainers=map_document.locator('.gm-style').count(), title=map_document.locator('body').evaluate('()=>document.title'),
                      loadedImages=map_document.locator('img').evaluate_all('(images)=>images.filter(image=>image.complete&&image.naturalWidth>0).length'))
        context.close()
        browser.close()
finally:
    (OUT / 'google-map-live.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
print('PASS: Real Google Maps embed loaded; CMS content was not edited.')
