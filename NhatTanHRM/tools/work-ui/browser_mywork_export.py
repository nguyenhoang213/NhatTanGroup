"""Validate the existing MyWork table export UI using RAM fixture tasks only."""
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH', r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
output=Path('artifacts/work-ui/mywork-export-ui')
output.mkdir(parents=True,exist_ok=True)
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    page=browser.new_page(viewport={'width':1440,'height':1000})
    page.goto('http://localhost:5076/MyWork?view=list&datePreset=all')
    button=page.locator('.wm-export-list')
    assert button.count()==1 and 'datePreset=all' in button.get_attribute('href')
    with page.expect_download() as download:
        button.click()
    download.value.save_as(output/'mywork.xlsx')
    assert (output/'mywork.xlsx').stat().st_size>1000
    page.screenshot(path=str(output/'desktop.png'),full_page=True)
    page.goto('http://localhost:5076/MyWork?view=list&datePreset=all&limited=1')
    assert page.locator('.wm-export-list').count()==0
    assert page.request.get('http://localhost:5076/MyWork/Export?datePreset=all').status==403
    page.set_viewport_size({'width':390,'height':844})
    assert page.evaluate('document.documentElement.scrollWidth<=innerWidth+1')
    browser.close()
print('PASS MyWork Excel button, current filter, download, denied visibility/endpoint and mobile layout; RAM fixture only.')
