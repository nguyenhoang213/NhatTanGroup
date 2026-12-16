"""Inspect local website drafts and media without changing content."""
import json
import os
import re
from pathlib import Path
from playwright.sync_api import sync_playwright

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'artifacts'/'signature-design'
OUT.mkdir(parents=True,exist_ok=True)
BASE='https://localhost:7240'
with sync_playwright() as p:
    browser=p.chromium.launch(headless=True,channel='msedge')
    context=browser.new_context(ignore_https_errors=True,viewport={'width':1440,'height':1000})
    page=context.new_page()
    page.goto(BASE+'/admin/account/login')
    page.locator('#Email').fill(os.environ['CMS_VERIFY_USERNAME'])
    page.locator('#Password').fill(os.environ['CMS_VERIFY_PASSWORD'])
    with page.expect_navigation():page.locator('button[type=submit],button.button').click()
    if page.url!=BASE+'/admin':raise RuntimeError('CMS login not accepted')
    inventory={}
    for module in ['home','pages','menus','sectors','brands','news']:
        page.goto(BASE+'/admin/content?module='+module+'&language=vi')
        links=page.locator('a[href^="/admin/designer/"]').evaluate_all('(links)=>links.map(link=>link.getAttribute("href"))')
        rows=[]
        for link in dict.fromkeys(links):
            if not re.fullmatch(r'/admin/designer/[0-9a-fA-F-]{36}',link):continue
            response=page.request.get(BASE+link+'/data')
            if response.status==200:rows.append(response.json())
        inventory[module]=rows
    first=next((row for rows in inventory.values() for row in rows),None)
    if first:
        inventory['media']=page.request.get(BASE+'/admin/designer/'+first['id']+'/media').json()
    (OUT/'inventory.json').write_text(json.dumps(inventory,ensure_ascii=False,indent=2),encoding='utf-8')
    page.goto(BASE+'/vi')
    page.screenshot(path=str(OUT/'before-home-desktop.png'),full_page=True)
    page.set_viewport_size({'width':390,'height':844})
    page.screenshot(path=str(OUT/'before-home-mobile.png'),full_page=True)
    print(json.dumps({module:[{'id':row['id'],'title':row['title'],'version':row['version']} for row in rows] for module,rows in inventory.items() if isinstance(rows,list)},ensure_ascii=True))
    context.close();browser.close()
