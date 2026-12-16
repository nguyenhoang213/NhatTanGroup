"""Real header notification component on Identity/EF RAM fixture; no HRM_DB access."""
import os,re
from pathlib import Path
from playwright.sync_api import sync_playwright

root=Path(__file__).resolve().parents[2]
log=(root/'artifacts/notification-mobile-preview.txt').read_bytes()
base=re.search(r'SYNTHETIC_SCHEDULE_UI=(\S+)',log.decode('utf-16' if log.startswith(b'\xff\xfe') else 'utf-8-sig')).group(1)
out=root/'artifacts/notification-mobile';out.mkdir(parents=True,exist_ok=True)
os.environ.setdefault('PLAYWRIGHT_NODEJS_PATH',r'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Microsoft\VisualStudio\NodeJs\node.exe')
checks=[]
def check(name,ok):
    assert ok,name
    checks.append(name);print('PASS '+name,flush=True)

with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    for width,height in [(320,568),(390,844),(390,450),(844,390),(1366,900)]:
        page=browser.new_page(viewport={'width':width,'height':height},has_touch=width<768 or height<500,is_mobile=width<768 or height<500)
        errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
        mode={'value':'long'}
        page.add_init_script("sessionStorage.setItem('hrm-push-prompt-deferred','true')")
        page.route('**/Notifications/UnreadCount',lambda r:r.fulfill(json=30))
        def header(route):
            if mode['value']=='error':return route.fulfill(status=503,body='Unavailable')
            content='<p class="p-4">Không có thông báo.</p>' if mode['value']=='empty' else ''.join('<button class="dropdown-item text-wrap notification-list-item py-3">Thông báo công việc số '+str(i)+' — Nội dung dài để kiểm tra giao diện điện thoại và cuộn danh sách.</button>' for i in range(30))
            route.fulfill(content_type='text/html',body='<div data-notification-unread-count="30">'+content+'</div>')
        page.route(re.compile(r'/Notifications/Header(?:\?|$)'),header)
        page.goto(base+'/Account/Login');page.locator('[name=UserName i]').fill('super');page.locator('[name=Password i]').fill('SyntheticSystem123')
        page.locator('button[type=submit]').click();page.wait_for_url(lambda u:'/Account/Login' not in str(u))
        page.goto(base+'/WorkSchedule',wait_until='networkidle')
        bell=page.locator('#headerNotifications');menu=page.locator('.topbar-notification-menu');listing=page.locator('#notificationHeaderList')
        with page.expect_response(lambda r:'/Notifications/Header?' in r.url):bell.click()
        page.wait_for_timeout(150)
        box=menu.bounding_box()
        check(f'{width}x{height}: menu stays inside screen',box['x']>=7 and box['x']+box['width']<=width-7 and box['y']+box['height']<=height)
        if width<768:
            nav=page.locator('.mobile-bottom-nav').bounding_box()
            check(f'{width}x{height}: bottom navigation never covers notification controls',box['y']+box['height']<=nav['y']-7)
            check(f'{width}x{height}: close button is visible',page.locator('#notificationHeaderClose').is_visible())
            check(f'{width}x{height}: only the list scrolls',listing.evaluate('(e)=>e.scrollHeight>e.clientHeight') and menu.evaluate('(e)=>e.scrollTop===0'))
            top=page.locator('#notificationReadAll').bounding_box()['y'];bottom=menu.locator('a.dropdown-item').last.bounding_box()['y']
            listing.evaluate('(e)=>e.scrollTop=e.scrollHeight')
            check(f'{width}x{height}: header and footer remain fixed during scrolling',abs(page.locator('#notificationReadAll').bounding_box()['y']-top)<1 and abs(menu.locator('a.dropdown-item').last.bounding_box()['y']-bottom)<1)
            check(f'{width}x{height}: background scrolling is locked',page.evaluate('getComputedStyle(document.body).overflowY')=='hidden')
        else:
            check('Desktop keeps its original dropdown layout',not page.locator('#notificationHeaderClose').is_visible() and menu.evaluate('(e)=>getComputedStyle(e).position')=='absolute')
        with page.expect_response(lambda r:'/Notifications/Header?' in r.url and 'unread=true' in r.url):menu.locator('[data-notification-tab=unread]').click()
        check(f'{width}: unread filter keeps the menu open',menu.is_visible())
        mode['value']='empty'
        with page.expect_response(lambda r:'/Notifications/Header?' in r.url and 'unread=false' in r.url):menu.locator('[data-notification-tab=all]').click()
        check(f'{width}: empty notification state is visible',listing.get_by_text('Không có thông báo.',exact=True).is_visible())
        mode['value']='error'
        with page.expect_response(lambda r:'/Notifications/Header?' in r.url):menu.locator('[data-notification-tab=unread]').click()
        check(f'{width}: loading error stays readable',page.locator('#notificationHeaderStatus').inner_text()=='Chưa thể tải thông báo.')
        if width<768:
            page.locator('#notificationHeaderClose').click()
            check(f'{width}: close restores page scrolling and focus',not menu.is_visible() and not page.evaluate('document.body.classList.contains("notification-menu-open")') and bell.evaluate('(e)=>document.activeElement===e'))
        else:
            page.keyboard.press('Escape')
            check('Desktop Escape still closes notifications',not menu.is_visible())
        mode['value']='long'
        bell.click();page.wait_for_timeout(100)
        if width<768:
            page.set_viewport_size({'width':width,'height':height-60});page.wait_for_timeout(150)
            box=menu.bounding_box();nav=page.locator('.mobile-bottom-nav').bounding_box()
            check(f'{width}: menu refits after viewport resize',box['y']+box['height']<=nav['y']-7)
        if width<768 or height<500:
            cdp=page.context.new_cdp_session(page)
            cdp.send('Emulation.setPageScaleFactor',{'pageScaleFactor':1.5});page.wait_for_timeout(200)
            box=menu.bounding_box();visible=page.evaluate('({left:visualViewport.offsetLeft,width:visualViewport.width})')
            check(f'{width}: zoomed browser cannot clip either horizontal edge',box['x']>=visible['left']+7 and box['x']+box['width']<=visible['left']+visible['width']-7)
            cdp.send('Input.synthesizeScrollGesture',{'x':100,'y':150,'xDistance':-45,'yDistance':0,'gestureSourceType':'touch','speed':400})
            page.wait_for_timeout(150)
            box=menu.bounding_box();visible=page.evaluate('({left:visualViewport.offsetLeft,width:visualViewport.width})')
            check(f'{width}: notification follows the visible viewport after panning',box['x']>=visible['left']+7 and box['x']+box['width']<=visible['left']+visible['width']-7)
            cdp.send('Emulation.setPageScaleFactor',{'pageScaleFactor':1});page.wait_for_timeout(150)
        page.screenshot(path=str(out/f'after-{width}-{height}.png'))
        check(f'{width}: no page overflow or JavaScript errors',page.evaluate('document.documentElement.scrollWidth<=innerWidth+1') and not errors)
        page.close()
    browser.close()
print(f'{len(checks)} checks passed; notifications mocked and account stored only in RAM.')
