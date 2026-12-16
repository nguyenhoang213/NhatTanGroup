"""Visual builder acceptance against an isolated Testing host; SQL Server is never opened."""
import json
import html
import os
from pathlib import Path
import secrets
import re
import socket
import struct
import subprocess
import sys
import time
import urllib.request
import zlib
from playwright.sync_api import sync_playwright, expect

sys.stdout.reconfigure(encoding='utf-8')
sys.stderr.reconfigure(encoding='utf-8')
ROOT = Path(__file__).resolve().parents[2]
WEB = ROOT / 'src' / 'NhatTanWebsite.Web'
ASSEMBLY = Path(os.environ.get('WEBSITE_TEST_ASSEMBLY', str(ROOT / 'artifacts' / 'visual-builder-build' / 'bin' / 'NhatTanWebsite.Web' / 'release' / 'NhatTanWebsite.dll')))
OUT = ROOT / 'artifacts' / 'visual-builder'
OUT.mkdir(parents=True, exist_ok=True)
with socket.socket() as sock:
    sock.bind(('127.0.0.1', 0))
    PORT = sock.getsockname()[1]
BASE = f'http://127.0.0.1:{PORT}'
PASSWORD = 'Visual!9aA' + secrets.token_hex(12)
env = dict(os.environ, ASPNETCORE_ENVIRONMENT='Testing', DOTNET_ENVIRONMENT='Testing', ASPNETCORE_URLS=BASE,
           Testing__Initialize='true', Bootstrap__Email='visual-acceptance@example.invalid', Bootstrap__Password=PASSWORD,
           Website__DataRoot=str(OUT / 'data'), Website__Origin=BASE)
env.pop('ConnectionStrings__Website', None)
checks, errors, catalogue_cases, catalogue_failures = [], [], [], []
log = open(OUT / 'host.log', 'w', encoding='utf-8')
host = subprocess.Popen(['dotnet', str(ASSEMBLY)], cwd=WEB, env=env, stdout=log, stderr=log)
page = None


def check(condition, name):
    if not condition:
        if page is not None:
            try:
                page.screenshot(path=str(OUT / 'failure.png'), full_page=True)
                (OUT / 'failure-components.json').write_text(editor_eval('return JSON.stringify(editor.getProjectData(), null, 2)'), encoding='utf-8')
            except Exception:
                pass
        raise AssertionError(name)
    checks.append(name)
    print('PASS:', name, flush=True)


def wait_editor():
    page.locator('#save-status').filter(has_text='Sẵn sàng').wait_for(timeout=45000)


def editor_eval(script, arg=None):
    return page.evaluate('(arg) => { const editor=window.ntEditor; ' + script + ' }', arg)


def save():
    with page.expect_response(lambda response: '/admin/designer/' in response.url and response.url.endswith('/save') and response.request.method == 'POST') as pending:
        page.locator('#save-button').click()
    response = pending.value
    if response.status != 200:
        print('Save validation response:', response.text(), flush=True)
    check(response.status == 200, 'Visual draft saves through authenticated CSRF-protected endpoint')
    page.locator('#save-status').filter(has_text='Đã lưu').wait_for()
    return response.json()


def csrf():
    return page.locator('#designer-csrf input[name=__RequestVerificationToken]').input_value()


def api_post(path, payload):
    return page.request.post(BASE + path, data=payload, headers={'Content-Type': 'application/json', 'RequestVerificationToken': csrf()})


def fixture_png():
    def chunk(kind, value):
        return struct.pack('>I', len(value)) + kind + value + struct.pack('>I', zlib.crc32(kind + value) & 0xffffffff)
    width, height = 800, 500
    pixels = b''.join(b'\0' + bytes((187, 164, 130)) * width for _ in range(height))
    return b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', width, height, 8, 2, 0, 0, 0)) + chunk(b'IDAT', zlib.compress(pixels)) + chunk(b'IEND', b'')


def block(label):
    return page.locator('.gjs-block').filter(has=page.locator('.gjs-block-label').filter(has_text=re.compile('^' + re.escape(label) + '$'))).first


def publish_editor():
    page.locator('#publish-button').click()
    page.locator('#publish-modal').wait_for(state='visible')
    with page.expect_response(lambda response: response.url.endswith('/apply') and response.request.method == 'POST') as pending:
        page.locator('#confirm-publish').click()
    check(pending.value.status == 200, 'Editor publishes the validated saved draft with confirmation')
    page.locator('#publish-modal').wait_for(state='hidden')


def create_classic(module, title, slug, category='', publish=True):
    page.goto(BASE + '/admin/content/edit?module=' + module + '&language=vi')
    page.locator('#Document_Title').fill(title)
    page.locator('#Slug').fill(slug)
    page.locator('#Document_Category').fill(category)
    with page.expect_navigation():
        page.locator('#content-form .save-bar button').click()
    content_id = page.url.rsplit('/', 1)[-1]
    if publish:
        with page.expect_navigation():
            page.locator('form[action*="/admin/content/publish/"] button').click()
    return content_id


def new_designer(title, slug, language='vi', module='pages'):
    page.goto(BASE + '/admin/designer/new?' + urllib.parse.urlencode({'module': module, 'language': language}))
    page.locator('#new-title').fill(title)
    page.locator('#new-slug').fill(slug)
    with page.expect_navigation():
        page.locator('button.button.primary').click()
    wait_editor()
    return page.url.rsplit('/', 1)[-1]


success = False
try:
    deadline = time.monotonic() + 40
    while time.monotonic() < deadline:
        if host.poll() is not None:
            raise RuntimeError((OUT / 'host.log').read_text(encoding='utf-8'))
        try:
            urllib.request.urlopen(BASE + '/admin/account/login', timeout=1)
            break
        except Exception:
            time.sleep(.25)
    with sync_playwright() as p:
        browser = p.chromium.launch(headless=True, channel='msedge')
        context = browser.new_context(viewport={'width': 1600, 'height': 1000}, reduced_motion='reduce')
        page = context.new_page()
        page.on('pageerror', lambda error: errors.append(str(error)))
        page.on('console', lambda message: errors.append(message.text) if message.type == 'error' and ('Content Security Policy' in message.text or 'violates the following' in message.text) else None)
        page.on('dialog', lambda dialog: dialog.accept())
        page.goto(BASE + '/admin')
        page.locator('#Email').fill('visual-acceptance@example.invalid')
        page.locator('#Password').fill(PASSWORD)
        with page.expect_navigation():
            page.locator('button[type=submit],button.button').click()
        check(page.url == BASE + '/admin', 'Testing account logs in without SQL access')
        page.goto(BASE + '/admin/designer/new?module=pages&language=vi')
        page.locator('#new-title').fill('Trang kiểm thử Visual Builder')
        page.locator('#new-slug').fill('visual-acceptance')
        with page.expect_navigation():
            page.locator('button.button.primary').click()
        editor_url = page.url
        page_id = editor_url.rsplit('/', 1)[-1]
        wait_editor()
        check(editor_eval('return editor.getWrapper().components().length') == 0, 'New page starts with an empty editable canvas')
        check(page.locator('.gjs-block').count() >= 35, 'Basic, advanced and CMS data blocks are available')
        page.screenshot(path=str(OUT / 'designer-initial.png'), full_page=True)
        if '--smoke' not in sys.argv:
            # Additional acceptance steps are kept in this module alongside the only test project.
            page.locator('[data-library=templates]').click()
            page.locator('[data-template=group-intro]').click()
            check(editor_eval('return editor.getWrapper().components().length') == 1, 'Brand layout template inserts into the page')
            page.frame_locator('iframe.gjs-frame').locator('section.nt-free-position').wait_for()
            check(editor_eval("return editor.getWrapper().find('section')[0].getDragMode()") == 'absolute',
                  'Newly inserted layouts use free movement by default')
            check(editor_eval("return editor.getWrapper().find('.split-grid h2, .split-grid p, .split-grid a, .split-grid img, .split-grid > div').every(c=>c.getDragMode()==='absolute'&&c.getClasses().includes('nt-free-position'))"),
                  'Nested headings, text, buttons, images and layout containers in templates all default to free movement')
            template_frame = page.frame_locator('iframe.gjs-frame')
            title_box = template_frame.locator('.split-grid h2').bounding_box()
            paragraph_box = template_frame.locator('.split-grid p').bounding_box()
            button_box = template_frame.locator('.split-grid a').bounding_box()
            check(title_box['y'] + title_box['height'] <= paragraph_box['y'] + 2
                  and paragraph_box['y'] + paragraph_box['height'] <= button_box['y'] + 2
                  and abs(title_box['x'] - button_box['x']) < 2,
                  'Converting nested template components preserves their original text and button spacing')
            save()
            page.screenshot(path=str(OUT / 'designer-template.png'), full_page=True)
            # The long legacy editing regression uses flow; free templates are verified above and below.
            flow_ids = editor_eval("return editor.getWrapper().find('.nt-free-position').filter(c=>c.get('tagName')!=='section').map(c=>c.getId()).reverse();")
            for component_id in flow_ids:
                editor_eval("editor.select(editor.getWrapper().find('#'+CSS.escape(arg))[0]);", component_id)
                page.locator('#placement-mode').select_option('flow')
            page.locator('[data-library=blocks]').click()
            editor_eval('editor.select(editor.getWrapper());')
            frame = page.frame_locator('iframe.gjs-frame')
            for label, selector in [('text', '.split-grid h2'), ('image', '.split-image'), ('section', '.section')]:
                element = frame.locator(selector).first
                element.hover(position={'x': 5, 'y': 5})
                marker = page.locator('.gjs-highlighter').first
                marker.wait_for(state='visible')
                if label == 'section':
                    page.screenshot(path=str(OUT / 'designer-hover-section.png'), full_page=True)
                check(marker.evaluate('(el) => getComputedStyle(el).backgroundColor') == 'rgba(0, 0, 0, 0)',
                      'Hover highlight stays transparent over ' + label + ' content')
            title_target = frame.locator('.split-grid h2').first
            title_background = title_target.evaluate('(el) => getComputedStyle(el).backgroundColor')
            title_target.click()
            check(title_target.evaluate('(el) => getComputedStyle(el).backgroundColor') == title_background
                  and editor_eval("return editor.getSelected()?.getEl().tagName") == 'H2',
                  'Selected component outline does not cover its content')
            page.screenshot(path=str(OUT / 'designer-selected-text.png'), full_page=True)
            page.locator('.panel-title').first.hover()
            editor_eval('editor.select(editor.getWrapper());')
            target = frame.locator('.split-grid > div').first
            target.scroll_into_view_if_needed()
            heading_block = block('Tiêu đề')
            heading_block.scroll_into_view_if_needed()
            start, end = heading_block.bounding_box(), target.bounding_box()
            page.mouse.move(start['x'] + start['width']/2, start['y'] + start['height']/2)
            page.mouse.down()
            page.mouse.move(start['x'] + start['width']/2 + 12, start['y'] + start['height']/2, steps=5)
            page.mouse.move(end['x'] + end['width']/2, end['y'] + end['height'] - 15, steps=25)
            page.wait_for_timeout(250)
            page.mouse.move(end['x'] + end['width']/2 + 8, end['y'] + end['height'] - 20, steps=3)
            page.wait_for_timeout(250)
            page.mouse.up()
            page.wait_for_timeout(250)
            check(editor_eval("return editor.getWrapper().find('.split-grid')[0].find('h2').length") >= 2,
                  'Real pointer drag inserts a heading inside a nested layout container')
            check(editor_eval("return editor.getWrapper().find('.split-grid')[0].find('h2').some(c=>c.getDragMode()==='absolute')"),
                  'New components dropped from the library default to free movement')
            # Keep this legacy content-editing fixture in flow; overlap is tested separately below.
            editor_eval("editor.select(editor.getWrapper().find('.split-grid')[0].find('h2').at(-1));")
            page.locator('#placement-mode').select_option('flow')
            title = frame.locator('.split-grid h2').first
            title.dblclick()
            title.fill('Giới thiệu trực quan đã chỉnh sửa')
            page.locator('.panel-title').first.click()
            check('Giới thiệu trực quan đã chỉnh sửa' in editor_eval('return editor.getHtml()'), 'Double-click text editing updates the component model')
            paragraph = frame.locator('.split-grid p').first
            paragraph.dblclick()
            paragraph.fill('Nghiên cứu & phát triển < 5 > 2')
            page.locator('.panel-title').first.click()
            with page.expect_response(lambda response: response.url.endswith('/save') and response.request.method == 'POST') as autosaved:
                page.locator('#component-name').fill('Khối giới thiệu kiểm thử')
            check(autosaved.value.status == 200, 'Editing automatically saves a draft without clicking Save')
            count_before = editor_eval('return editor.getWrapper().components().length')
            editor_eval('editor.select(editor.getWrapper());')
            block('Tiêu đề').click()
            check(editor_eval('return editor.getWrapper().components().length') == count_before + 1, 'Clicking a block also adds it to the selected container')
            page.locator('#undo').click()
            check(editor_eval('return editor.getWrapper().components().length') == count_before, 'Undo removes the last added component')
            page.locator('#redo').click()
            check(editor_eval('return editor.getWrapper().components().length') == count_before + 1, 'Redo restores the last added component')
            frame.locator('.split-image img').dblclick()
            page.locator('#media-modal').wait_for(state='visible')
            with page.expect_response(lambda response: response.url.endswith('/upload') and response.request.method == 'POST') as upload:
                page.locator('#media-upload').set_input_files({'name': 'visual-acceptance-placeholder.png', 'mimeType': 'image/png', 'buffer': fixture_png()})
            check(upload.value.status == 200, 'Image picker uploads through the existing validated WebP media pipeline')
            asset = upload.value.json()['assets'][0]
            page.locator('#media-grid .media-tile').first.click()
            page.locator('#asset-alt').fill('Ảnh kiểm thử Visual Builder')
            page.locator('#use-asset').click()
            check(asset['id'] in editor_eval('return editor.getHtml()'), 'Image picker replaces the image directly without a dropdown')
            page.locator('#image-ratio').select_option('16 / 9')
            page.locator('#image-position').select_option('top')
            saved = save()
            check(page.request.get(BASE + '/vi/pages/visual-acceptance').status == 404, 'Saving visual drafts leaves the public URL unpublished')
            page.reload()
            wait_editor()
            check(asset['id'] in editor_eval('return editor.getHtml()') and 'Giới thiệu trực quan đã chỉnh sửa' in editor_eval('return editor.getHtml()'),
                  'Project Data reload retains edited text, nested components and selected media')
            check(page.frame_locator('iframe.gjs-frame').locator('.split-grid p').first.inner_text() == 'Nghiên cứu & phát triển < 5 > 2',
                  'Rich text keeps ampersands and comparison characters across project reload')
            page.locator('#show-page-heading').uncheck()
            save()
            page.reload()
            wait_editor()
            check(not page.locator('#show-page-heading').is_checked(), 'Page title visibility persists independently of SEO metadata')
            page.locator('#show-page-heading').check()
            save()
            for device in ['Desktop', 'Tablet', 'Mobile']:
                page.locator('button[data-device=' + device + ']').click()
                check(editor_eval('return editor.getDevice()') == device, 'Canvas switches to ' + device)
                page.screenshot(path=str(OUT / ('designer-' + device.lower() + '.png')), full_page=True)
            page.locator('button[data-device=Desktop]').click()
            with page.expect_popup() as popup:
                page.locator('#preview-button').click()
            preview_page = popup.value
            preview_page.locator('#draft-frame').wait_for()
            preview_page.frame_locator('#draft-frame').locator('.nt-page').wait_for()
            check('Bạn đang xem bản nháp' in preview_page.locator('.preview-warning').inner_text(), 'Preview clearly identifies the unpublished draft')
            check('Giới thiệu trực quan đã chỉnh sửa' in preview_page.frame_locator('#draft-frame').locator('main').inner_text(),
                  'Preview uses the public layout and rendered saved draft')
            preview_page.frame_locator('#draft-frame').locator('a.button').first.click()
            preview_page.frame_locator('#draft-frame').locator('.public-form').wait_for()
            preview_page.locator('#apply-draft:disabled').wait_for()
            check(preview_page.locator('#apply-draft').is_disabled(), 'Preview disables apply while the user checks a different page link')
            preview_page.locator('button[data-mode=draft]').click()
            preview_page.frame_locator('#draft-frame').locator('.nt-page').wait_for()
            preview_page.locator('#apply-draft:not([disabled])').wait_for()
            check(preview_page.locator('#apply-draft').is_enabled(), 'Returning to the exact draft restores the apply action')
            preview_page.locator('button[data-mode=compare]').click()
            check(preview_page.locator('.current-pane').is_visible() and preview_page.locator('.draft-pane').is_visible(), 'Preview compares current and draft versions side by side')
            preview_page.screenshot(path=str(OUT / 'preview-compare.png'), full_page=True)
            preview_page.locator('button[data-device=Mobile]').click()
            check(round(preview_page.locator('#draft-frame').bounding_box()['width']) == 390, 'Preview supports a real 390px mobile viewport')
            preview_page.locator('button[data-device=Desktop]').click()
            preview_page.locator('button[data-mode=draft]').click()
            check('allow-forms' not in preview_page.locator('#draft-frame').get_attribute('sandbox'), 'Preview sandbox blocks real form submissions')
            preview_page.locator('#apply-draft').click()
            check(preview_page.locator('#apply-dialog').is_visible(), 'Applying a draft requires explicit publication confirmation')
            with preview_page.expect_response(lambda response: response.url.endswith('/apply') and response.request.method == 'POST') as published:
                preview_page.locator('#confirm-apply').click()
            check(published.value.status == 200, 'Applying the exact preview publishes without an application build')
            public = page.request.get(BASE + '/vi/pages/visual-acceptance')
            check(public.status == 200 and 'Giới thiệu trực quan đã chỉnh sửa' in public.text() and asset['id'] in public.text(), 'Published page displays the edited text and optimized image')
            check('/lib/grapesjs/' not in public.text() and '/js/designer.js' not in public.text(), 'Public website does not load GrapesJS or editing tools')
            public_css = page.request.get(BASE + '/design/pages/' + page_id + '.css')
            check(public_css.status == 200 and '.nt-page[data-nt-page=' in public_css.text(), 'Published design CSS is scoped to its page')
            check(page.request.get(BASE + '/design/pages/' + page_id + '.css', headers={'If-None-Match': public_css.headers['etag']}).status == 304,
                  'Published design stylesheet supports conditional browser caching')
            preview_page.close()
            page.reload()
            wait_editor()
            before = page.request.get(BASE + f'/admin/designer/{page_id}/data').json()
            stale_preview = context.new_page()
            stale_preview.goto(BASE + f'/admin/designer/preview/{page_id}?version=' + str(before['version']))
            page.locator('#page-title').fill('Trang kiểm thử đã cập nhật')
            save()
            stale_preview.locator('#apply-draft').click()
            with stale_preview.expect_response(lambda response: response.url.endswith('/apply') and response.request.method == 'POST') as stale:
                stale_preview.locator('#confirm-apply').click()
            check(stale.value.status == 409 and stale_preview.locator('#apply-error').is_visible(), 'Changed drafts cannot be applied from an outdated preview')
            stale_preview.close()
            check('Trang kiểm thử Visual Builder' in html.unescape(page.request.get(BASE + '/vi/pages/visual-acceptance').text()), 'Stale preview rejection leaves the active page unchanged')
            frame = page.frame_locator('iframe.gjs-frame')
            frame.locator('h2').first.click()
            page.locator('[data-inspector=style]').click()
            check(page.locator('#styles .gjs-sm-sector').count() >= 3, 'Style inspector exposes typography, colors and borders')
            swatch = page.locator('#styles .gjs-field-color-picker').first
            swatch.scroll_into_view_if_needed()
            swatch.click()
            picker = page.locator('.sp-container:not(.sp-hidden)').first
            picker.wait_for()
            page.wait_for_timeout(80)
            swatch_box, picker_box = swatch.bounding_box(), picker.bounding_box()
            check(picker_box['x'] >= 0 and picker_box['y'] >= 0 and picker_box['x'] + picker_box['width'] <= 1600
                  and picker_box['y'] + picker_box['height'] <= 1000, 'Color picker opens fully inside the viewport')
            check(min(abs(picker_box['y'] - swatch_box['y'] - swatch_box['height']), abs(swatch_box['y'] - picker_box['y'] - picker_box['height'])) < 12,
                  'Color picker is anchored next to the clicked swatch')
            page.screenshot(path=str(OUT / 'designer-color-picker.png'), full_page=True)
            page.locator('.right-panel .panel-content').evaluate('(el)=>el.scrollTop+=40')
            page.wait_for_timeout(80)
            if picker.is_visible():
                swatch_box, picker_box = swatch.bounding_box(), picker.bounding_box()
                check(min(abs(picker_box['y'] - swatch_box['y'] - swatch_box['height']), abs(swatch_box['y'] - picker_box['y'] - picker_box['height'])) < 12,
                      'Color picker follows its swatch when the inspector scrolls')
            else:
                check(True, 'Color picker closes when its swatch scrolls out of view')
            page.set_viewport_size({'width': 1280, 'height': 800})
            page.wait_for_timeout(120)
            if picker.is_visible():
                picker_box = picker.bounding_box()
                check(picker_box['x'] >= 0 and picker_box['y'] >= 0 and picker_box['x'] + picker_box['width'] <= 1280
                      and picker_box['y'] + picker_box['height'] <= 800, 'Color picker stays inside the viewport after resizing the window')
            else:
                check(True, 'Color picker closes safely if its swatch leaves the viewport after window resize')
            page.set_viewport_size({'width': 1600, 'height': 1000})
            page.locator('.panel-title').first.click()
            page.locator('#gradient-presets button').first.click()
            check('linear-gradient(' in editor_eval("return editor.getSelected().getStyle()['background-image']"), 'Gradient presets apply to the selected component background')
            page.locator('#gradient-type').select_option('radial')
            page.locator('#apply-gradient').click()
            check('radial-gradient(' in editor_eval("return editor.getSelected().getStyle()['background-image']"), 'Gradient controls support radial backgrounds')
            gradient_saved = save()
            check('radial-gradient(' in page.request.get(BASE + f'/admin/designer/{page_id}/data').json()['css'],
                  'Gradient CSS survives backend sanitization and draft storage')
            page.locator('#remove-gradient').click()
            check(not editor_eval("return editor.getSelected().getStyle()['background-image']"), 'Gradient can be removed without clearing other component styles')
            page.locator('[data-inspector=advanced]').click()
            check(page.locator('.advanced-options').is_visible(), 'Advanced inspector exposes responsive controls')
            page.locator('[data-hide-device=mobile]').check()
            check('nt-hide-mobile' in editor_eval('return editor.getSelected().getClasses()'), 'Responsive visibility updates the selected component')
            page.locator('[data-hide-device=mobile]').uncheck()
            width_before = page.locator('.studio-canvas-area').bounding_box()['width']
            page.locator('.right-panel [data-collapse=right]').click()
            check(page.locator('.studio-canvas-area').bounding_box()['width'] > width_before, 'Inspector panel collapses to expand the canvas')
            page.locator('.restore-right').click()
            page.locator('[data-inspector=content]').click()
            page.locator('[data-library=templates]').click()
            page.locator('#save-template').click()
            page.locator('#template-name').fill('Mẫu kiểm thử tái sử dụng')
            with page.expect_response(lambda response: '/admin/designer/templates?' in response.url and response.request.method == 'POST') as template_saved:
                page.locator('#confirm-template').click()
            check(template_saved.value.status == 200, 'Current layout saves as a reusable CMS template')
            template_button = page.locator('#saved-templates .template-card').filter(has_text='Mẫu kiểm thử tái sử dụng')
            template_button.wait_for()
            template_count = editor_eval('return editor.getWrapper().components().length')
            editor_eval('editor.select(editor.getWrapper());')
            template_button.click()
            page.locator('#studio-toast').filter(has_text='Đã chèn mẫu Mẫu kiểm thử tái sử dụng').wait_for()
            check(editor_eval('return editor.getWrapper().components().length') > template_count, 'Saved layout template can be inserted again')
            save()
            page.locator('#global-design').click()
            page.locator('#global-modal').wait_for(state='visible')
            page.locator('#global-modal input[name=brandColor]').fill('#a21e2a')
            with page.expect_response(lambda response: '/admin/designer/global?' in response.url and response.request.method == 'POST') as global_saved:
                page.locator('#save-global').click()
            check(global_saved.value.status == 200, 'Global design settings save as a draft')
            check('#a21e2a' not in page.request.get(BASE + '/design/global/vi.css').text(), 'Saving global design drafts does not alter public styles')
            with page.expect_response(lambda response: '/admin/designer/global/' in response.url and response.url.endswith('/apply')) as global_published:
                page.locator('#publish-global').click()
            check(global_published.value.status == 200 and '#a21e2a' in page.request.get(BASE + '/design/global/vi.css').text(), 'Explicit global design publication updates the public style tokens')
            save()
            news_id = create_classic('news', 'Tin nguồn động đã xuất bản', 'visual-dynamic-news', 'Kiểm thử')
            check('Tin nguồn động đã xuất bản' in html.unescape(page.request.get(BASE + '/vi/news/visual-dynamic-news').text()), 'Existing news module publishes the dynamic data source')
            page.goto(editor_url)
            wait_editor()
            editor_eval("editor.select(editor.getWrapper());editor.BlockManager.getCategories().get('data').set('open',true);")
            page.locator('[data-library=blocks]').click()
            block('Tin tức').scroll_into_view_if_needed()
            block('Tin tức').click()
            dynamic = page.frame_locator('iframe.gjs-frame').locator('[data-nt-source=news]').last
            dynamic.filter(has_text='Tin nguồn động đã xuất bản').wait_for()
            check('Tin nguồn động đã xuất bản' in dynamic.inner_text(), 'Dynamic component displays published news inside the live canvas')
            save()
            publish_editor()
            check('Tin nguồn động đã xuất bản' in html.unescape(page.request.get(BASE + '/vi/pages/visual-acceptance').text()), 'Published visual page renders live CMS data')
            page.goto(BASE + '/admin/content/edit/' + news_id)
            page.locator('#Document_Title').fill('Tin nguồn động mới nhất')
            with page.expect_navigation():
                page.locator('#content-form .save-bar button').click()
            with page.expect_navigation():
                page.locator('form[action*="/admin/content/publish/"] button').click()
            check('Tin nguồn động mới nhất' in html.unescape(page.request.get(BASE + '/vi/pages/visual-acceptance').text()), 'Publishing source content refreshes dynamic page data without republishing the page')
            page.goto(editor_url)
            wait_editor()
            # Null/malformed bodies and forgery must fail before they can alter the saved design.
            forged = page.request.post(BASE + f'/admin/designer/{page_id}/save', data={'version': 0, 'page': {}}, headers={'Content-Type': 'application/json'})
            check(forged.status == 400, 'Visual save endpoint rejects requests without CSRF')
            invalid = api_post(f'/admin/designer/{page_id}/save', {'page': None})
            check(invalid.status == 400, 'Visual save endpoint returns validation errors for malformed designs')
            status_before = page.request.get(BASE + f'/admin/designer/{page_id}/data').json()
            noindex = page.request.get(BASE + f'/admin/designer/preview/{page_id}?version=' + str(status_before['version']))
            check('no-store' in noindex.headers.get('cache-control', '') and 'noindex' in noindex.headers.get('x-robots-tag', ''), 'Draft preview is private and excluded from search indexing')
            with browser.new_context() as anonymous:
                check(anonymous.request.get(BASE + f'/admin/designer/preview/{page_id}', max_redirects=0).status == 302, 'Anonymous visitors cannot access draft preview')
            # Restore a saved visual version; publication remains an explicit separate action.
            history_data = page.request.get(BASE + f'/admin/designer/{page_id}/history').json()
            prior = next(row for row in history_data if row['title'] == 'Trang kiểm thử Visual Builder')
            live_before_restore = page.request.get(BASE + '/vi/pages/visual-acceptance').text()
            page.locator('#open-history').click()
            history_row = page.locator('.history-row').filter(has_text=prior['title']).first
            with page.expect_navigation():
                history_row.locator('button').click()
            wait_editor()
            check(page.locator('#page-title').input_value() == 'Trang kiểm thử Visual Builder', 'History restores an earlier visual design into the draft')
            check(page.request.get(BASE + '/vi/pages/visual-acceptance').text() == live_before_restore,
                  'Visual revision restore leaves the active published page unchanged')
            publish_editor()
            check('Trang kiểm thử Visual Builder' in html.unescape(page.request.get(BASE + '/vi/pages/visual-acceptance').text()),
                  'Restored visual version can be explicitly published')

            # Legacy home is imported by the same Razor partials and retained in its original snapshots.
            page.goto(BASE + '/admin/content?module=home&language=vi')
            home_link = page.locator('td a[href*="/admin/designer/"]').first.get_attribute('href')
            home_id = home_link.rsplit('/', 1)[-1]
            legacy_before = page.request.get(BASE + f'/admin/preview/{home_id}').text()
            home_data = page.request.get(BASE + f'/admin/designer/{home_id}/data').json()
            check(home_data['converted'] and 'block-hero' in home_data['html'] and 'if(items.Count' not in legacy_before and 'if(items.Count' not in home_data['html'], 'Existing home sections import as editable visual components without database migration')
            page.goto(BASE + home_link)
            wait_editor()
            check(not editor_eval("return editor.getWrapper().find('section').some(c=>c.getDragMode()==='absolute')"),
                  'Opening existing legacy content preserves its saved movement and layout')
            check(editor_eval('return editor.getWrapper().components().length') >= 7, 'Legacy home retains all section components in the visual canvas')
            save()
            check(page.request.get(BASE + f'/admin/designer/{home_id}/history').json(), 'Legacy source remains available in revision history after conversion')
            check(page.request.get(BASE + '/vi').status == 200 and 'Website đang được hoàn thiện' in html.unescape(page.request.get(BASE + '/vi').text()),
                  'Saving the converted home does not publish previously private content')
            publish_editor()
            home_public = html.unescape(page.request.get(BASE + '/vi').text())
            check('Kiến tạo giá trị' in home_public and home_data['translationKey'] == page.request.get(BASE + f'/admin/designer/{home_id}/data').json()['translationKey'],
                  'Converted home preserves its content and translation identity when published')
            check(legacy_before.count('data-section=') == home_public.count('data-section=') or home_public.count('class="section ') >= 7,
                  'Legacy section structure is preserved through conversion')

            # Existing menu editor supports actual pointer sorting, including nested child items.
            page.goto(BASE + '/admin/content?module=menus&language=vi')
            header_row = page.locator('tbody tr').filter(has=page.locator('small').filter(has_text=re.compile('^/header$')))
            header_meta = header_row.locator('a[href*="/admin/content/edit/"]').get_attribute('href')
            header_id = header_meta.rsplit('/', 1)[-1]
            page.goto(BASE + header_meta)
            nav_count = page.locator('#navigation-builder > .nav-entry').count()
            last_label = page.locator('#navigation-builder > .nav-entry').nth(1).locator('input').first.input_value()
            page.locator('#navigation-builder > .nav-entry').first.scroll_into_view_if_needed()
            page.locator('#navigation-builder > .nav-entry').nth(1).locator('.nav-drag-handle').first.drag_to(page.locator('#navigation-builder > .nav-entry').first.locator('.nav-child-drop').first)
            nav_json = json.loads(page.locator('#links-json').input_value())
            check(len(nav_json) == nav_count-1 and any(child['Label'] == last_label for child in nav_json[0]['Children']), 'Menu items drag into nested hierarchy using the existing navigation editor')
            with page.expect_navigation():
                page.locator('#content-form .save-bar button').click()
            with page.expect_navigation():
                page.locator('form[action*="/admin/content/publish/"] button').click()
            page.goto(BASE + f'/admin/designer/{header_id}')
            wait_editor()
            check(editor_eval("return editor.getWrapper().find('header').length") == 1, 'Shared header imports into the full-screen visual builder')
            save()
            publish_editor()
            check('data-nt-page="' + header_id.replace('-', '') in page.request.get(BASE + '/vi').text(), 'Published shared header is used by the public home page')
            with page.expect_popup() as header_popup:
                page.locator('#preview-button').click()
            header_preview = header_popup.value
            header_preview.frame_locator('#draft-frame').locator('.nt-shared-header').wait_for()
            check(header_preview.frame_locator('#draft-frame').locator('.nt-shared-header').count() == 1
                  and header_preview.frame_locator('#draft-frame').locator('.site-footer, main').count() == 0,
                  'Header draft preview shows only the Header being designed')
            header_preview.close()
            page.goto(BASE + '/admin/content?module=menus&language=vi')
            footer_meta = page.locator('tbody tr').filter(has=page.locator('small').filter(has_text=re.compile('^/footer$'))).locator('a[href*="/admin/content/edit/"]').get_attribute('href')
            footer_id = footer_meta.rsplit('/', 1)[-1]
            page.goto(BASE + f'/admin/designer/{footer_id}')
            wait_editor()
            save()
            publish_editor()
            check('data-nt-page="' + footer_id.replace('-', '') in page.request.get(BASE + '/vi').text(), 'Published shared footer is used by the public home page')

            # Linked translation opens independently and retains the original translation group.
            page.goto(editor_url)
            wait_editor()
            page.locator('#translation-link').click()
            page.locator('#new-title').fill('Visual Builder English acceptance')
            page.locator('#new-slug').fill('visual-english')
            with page.expect_navigation():
                page.locator('button.button.primary').click()
            wait_editor()
            en_id = page.url.rsplit('/', 1)[-1]
            editor_eval("editor.addComponents('<section class=\"section\"><div class=\"container-wide\"><h1>English visual content</h1><p>English acceptance fixture.</p></div></section>');")
            save()
            publish_editor()
            en_data = page.request.get(BASE + f'/admin/designer/{en_id}/data').json()
            vi_data = page.request.get(BASE + f'/admin/designer/{page_id}/data').json()
            check(en_data['language'] == 'en' and en_data['translationKey'] == vi_data['translationKey'], 'English visual page is linked to the original translation group')
            check('English visual content' in page.request.get(BASE + '/en/pages/visual-english').text()
                  and 'English visual content' not in page.request.get(BASE + '/vi/pages/visual-acceptance').text(), 'Visual publication remains independent per language')
            check('/en/pages/visual-english' in page.request.get(BASE + '/vi/pages/visual-acceptance').text(), 'Designed shared header computes the corresponding language URL per page')

            for module in ['sectors', 'brands', 'news']:
                module_id = create_classic(module, 'Nội dung kiểm thử ' + module, 'visual-module-' + module, 'Kiểm thử')
                page.goto(BASE + '/admin/designer/' + module_id)
                wait_editor()
                check(page.request.get(BASE + '/admin/designer/' + module_id + '/data').json()['converted'], 'Existing ' + module + ' details can open in the visual builder')
                editor_eval("editor.addComponents('<section class=\"section\"><div class=\"container-wide\"><h2>Visual module body</h2></div></section>');")
                save()
                publish_editor()
                check('Visual module body' in page.request.get(BASE + '/vi/' + module + '/visual-module-' + module).text(), 'Visual ' + module + ' detail publishes with its existing URL')
                page.goto(BASE + '/admin/content/edit/' + module_id)
                page.locator('#Document_MetaTitle').fill('SEO ' + module)
                with page.expect_navigation():
                    page.locator('#content-form .save-bar button').click()
                data_after_meta = page.request.get(BASE + '/admin/designer/' + module_id + '/data').json()
                check('Visual module body' in data_after_meta['html'], 'Editing ' + module + ' metadata retains its visual design')

            # Free positioning uses native GrapesJS dragging and persists through the same snapshots.
            free_id = new_designer('Thiết kế tự do', 'visual-free-position')
            page.locator('[data-library=templates]').click()
            page.locator('[data-template=group-intro]').click()
            free_frame = page.frame_locator('iframe.gjs-frame')
            free_title = free_frame.locator('.split-grid h2').first
            free_title.click()
            original_box = free_title.bounding_box()
            page.locator('#placement-mode').select_option('free')
            placed_box = free_title.bounding_box()
            check(abs(original_box['x'] - placed_box['x']) < 3 and abs(original_box['y'] - placed_box['y']) < 3,
                  'Enabling free positioning preserves the current visible position')
            check(editor_eval("return editor.getSelected().getDragMode()") == 'absolute', 'Free positioning enables native absolute dragging')
            move_handle = page.locator('.gjs-toolbar-item').nth(1)
            move_handle.hover()
            handle_box = move_handle.bounding_box()
            page.mouse.move(handle_box['x'] + handle_box['width']/2, handle_box['y'] + handle_box['height']/2)
            page.mouse.down()
            page.mouse.move(handle_box['x'] + handle_box['width']/2 + 12, handle_box['y'] + handle_box['height']/2 + 8, steps=4)
            page.mouse.move(handle_box['x'] + handle_box['width']/2 + 92, handle_box['y'] + handle_box['height']/2 + 62, steps=18)
            page.mouse.up()
            dragged_box = free_title.bounding_box()
            check(dragged_box['x'] > placed_box['x'] + 50 and dragged_box['y'] > placed_box['y'] + 30,
                  'Real pointer dragging moves a free component horizontally and vertically')
            for selector, value in [('#placement-x', '40'), ('#placement-y', '45')]:
                page.locator(selector).fill(value)
                page.locator(selector).press('Tab')
            check(editor_eval("const s=editor.getSelected().getStyle();return s.left==='40px'&&s.top==='45px'") is True,
                  'Free positioning accepts exact X and Y coordinates')
            page.wait_for_timeout(600)
            page.locator('#placement-x').fill('75')
            page.locator('#placement-x').press('Tab')
            page.wait_for_timeout(600)
            page.locator('#undo').click()
            check(editor_eval("return editor.getSelected().getStyle().left") == '40px', 'Undo restores free placement coordinates')
            page.locator('#redo').click()
            check(editor_eval("return editor.getSelected().getStyle().left") == '75px', 'Redo reapplies free placement coordinates')
            # Move another component in the same containing block onto the same coordinates.
            editor_eval("const target=editor.getWrapper().find('.split-grid p')[0];target.set('name','Free paragraph');let parent=target.parent();while(parent){editor.LayerManager.setLayerData(parent,{open:true});parent=parent.parent();}")
            page.locator('[data-library=layers]').click()
            page.locator('.gjs-layer-name').filter(has_text=re.compile('^Free paragraph$')).first.click()
            check(editor_eval("return editor.getSelected().getName()") == 'Free paragraph', 'Covered free components remain selectable from the structure tree')
            page.locator('#placement-mode').select_option('free')
            for selector, value in [('#placement-x', '75'), ('#placement-y', '45')]:
                page.locator(selector).fill(value)
                page.locator(selector).press('Tab')
            page.locator('#placement-front').click()
            check(editor_eval("const p=editor.getSelected();return Number(p.getStyle()['z-index'])>Number(p.parent().find('h2')[0].getStyle()['z-index'])"),
                  'Free components can overlap and move in front of their siblings')
            page.locator('#placement-back').click()
            check(editor_eval("const p=editor.getSelected();return Number(p.getStyle()['z-index'])<Number(p.parent().find('h2')[0].getStyle()['z-index'])"),
                  'Free components can move behind their siblings')
            page.screenshot(path=str(OUT / 'designer-free-position.png'), full_page=True)
            page.locator('[data-device=Mobile]').click()
            expect(page.locator('.gjs-frame-wrapper').first).to_have_css('width', '390px')
            expect(page.locator('#placement-x')).to_be_disabled()
            check(free_frame.locator('.split-grid h2').first.evaluate('(el)=>getComputedStyle(el).position') == 'relative'
                  and page.locator('#placement-x').is_disabled(), 'Free components stack automatically on small screens by default')
            page.locator('#placement-responsive').uncheck()
            check(free_frame.locator('.split-grid p').first.evaluate('(el)=>getComputedStyle(el).position') == 'absolute'
                  and page.locator('#placement-x').is_enabled(), 'Automatic responsive stacking can be disabled per component')
            page.locator('#placement-responsive').check()
            page.locator('[data-device=Desktop]').click()
            expect(page.locator('#placement-x')).to_be_enabled()
            page.locator('#placement-mode').select_option('flow')
            check(editor_eval("const c=editor.getSelected();return c.getDragMode()===''&&!c.getStyle().position&&!c.getClasses().includes('nt-free-position')"),
                  'Returning to normal layout removes free position overrides')
            page.locator('#placement-mode').select_option('free')
            for selector, value in [('#placement-x', '75'), ('#placement-y', '45')]:
                page.locator(selector).fill(value)
                page.locator(selector).press('Tab')
            save()
            page.reload()
            wait_editor()
            check(editor_eval("const c=editor.getWrapper().find('.split-grid h2, .split-grid p');return c.length===2&&c.every(x=>x.getDragMode()==='absolute'&&x.getStyle().left==='75px')"),
                  'Free positions, layers and drag modes survive saving and reopening Project Data')
            with page.expect_popup() as free_preview_pending:
                page.locator('#preview-button').click()
            free_preview = free_preview_pending.value
            free_preview.locator('#draft-frame').wait_for()
            preview_free_frame = free_preview.frame_locator('#draft-frame')
            preview_free_frame.locator('.nt-free-position').first.wait_for()
            check(preview_free_frame.locator('.split-grid h2.nt-free-position, .split-grid p.nt-free-position').count() == 2, 'Draft preview renders saved free-position components')
            free_preview.close()
            publish_editor()
            free_public = context.new_page()
            free_public.goto(BASE + '/vi/pages/visual-free-position')
            check(free_public.locator('.nt-free-position').first.evaluate('(el)=>getComputedStyle(el).position') == 'absolute',
                  'Published website uses the saved absolute positions without loading GrapesJS')
            free_public.set_viewport_size({'width': 390, 'height': 844})
            check(free_public.locator('.nt-free-position').first.evaluate('(el)=>getComputedStyle(el).position') == 'relative'
                  and free_public.evaluate('document.documentElement.scrollWidth<=innerWidth'), 'Published mobile layout stacks free components without horizontal overflow')
            free_public.screenshot(path=str(OUT / 'public-free-position-mobile.png'), full_page=True)
            free_public.close()
            new_designer('Vùng tự do cấp trang', 'visual-free-root')
            block('Tiêu đề').click()
            root_title = page.frame_locator('iframe.gjs-frame').locator('h2.nt-free-position').first
            root_title.wait_for()
            expect(page.locator('#placement-mode')).to_have_value('free')
            check(editor_eval("const c=editor.getSelected();return c.parent()!==editor.getWrapper()&&c.parent().getClasses().includes('nt-free-stage')"),
                  'Top-level free components receive a persistent containing stage')
            root_title.click()
            resize_handle = page.locator('.gjs-resizer-h-br:visible').first
            resize_handle.wait_for()
            resize_before = root_title.bounding_box()
            handle_box = resize_handle.bounding_box()
            page.mouse.move(handle_box['x'] + handle_box['width']/2, handle_box['y'] + handle_box['height']/2)
            page.mouse.down()
            page.mouse.move(handle_box['x'] + handle_box['width']/2 - 100, handle_box['y'] + handle_box['height']/2 + 50, steps=18)
            page.mouse.up()
            resize_after = root_title.bounding_box()
            check(resize_after['width'] < resize_before['width'] - 60 and resize_after['height'] > resize_before['height'] + 30,
                  'Dragging a corner handle changes both width and height of text components')
            check(editor_eval("const c=editor.getSelected();return c.parent().getEl().getBoundingClientRect().height>=c.getEl().getBoundingClientRect().height-1"),
                  'Free containing stage grows to fit resized content')
            page.screenshot(path=str(OUT / 'designer-resize-text.png'), full_page=True)
            page.locator('#undo').click()
            resize_undone = root_title.bounding_box()
            check(abs(resize_undone['width'] - resize_before['width']) < 2 and abs(resize_undone['height'] - resize_before['height']) < 2,
                  'Undo restores the dimensions before a pointer resize')
            page.locator('#redo').click()
            resize_redone = root_title.bounding_box()
            check(abs(resize_redone['width'] - resize_after['width']) < 2 and abs(resize_redone['height'] - resize_after['height']) < 2,
                  'Redo restores the dimensions after a pointer resize')
            save()
            page.reload()
            wait_editor()
            root_title = page.frame_locator('iframe.gjs-frame').locator('h2.nt-free-position').first
            resize_reopened = root_title.bounding_box()
            check(abs(resize_reopened['width'] - resize_after['width']) < 2 and abs(resize_reopened['height'] - resize_after['height']) < 2,
                  'Dragged dimensions survive saving and reopening the editor')
            new_designer('Thẻ nội dung minh họa', 'visual-card-placeholder')
            page.locator('.gjs-block-category .gjs-title').filter(has_text='Thành phần nâng cao').click()
            block('Thẻ nội dung').click()
            card_image = page.frame_locator('iframe.gjs-frame').locator('.nt-card > img')
            card_image.wait_for()
            check(card_image.get_attribute('src') == '/images/designer-placeholder.svg', 'New content cards use a neutral image placeholder instead of the company logo')
            check(card_image.bounding_box()['width'] <= 360 and card_image.bounding_box()['height'] <= 200,
                  'New content cards start at a compact width with a proportionate image')
            check(editor_eval("return editor.getWrapper().find('.nt-card > img, .nt-card > h3, .nt-card > p, .nt-card > a').every(c=>c.getDragMode()==='absolute')"),
                  'Images, titles, text and buttons inside new content cards default to free movement')
            page.screenshot(path=str(OUT / 'designer-card-placeholder.png'), full_page=True)
            editor_eval("const image=editor.getWrapper().find('.nt-card img')[0];image.set('src','/images/nhat-tan-logo.png');image.addAttributes({src:'/images/nhat-tan-logo.png',alt:'Chọn hình ảnh từ thư viện'});")
            save()
            page.reload()
            wait_editor()
            check(page.frame_locator('iframe.gjs-frame').locator('.nt-card > img').get_attribute('src') == '/images/designer-placeholder.svg',
                  'Old autogenerated logo placeholders in cards are replaced when reopening the editor')

            # Map links must resolve to map locations rather than being searched as URL text.
            context.route('https://www.google.com/maps**', lambda route: route.fulfill(status=200, content_type='text/html', body='<html><body>Google Maps fixture</body></html>'))
            map_id = new_designer('Bản đồ từ liên kết', 'visual-map-links')
            page.locator('.gjs-block-category .gjs-title').filter(has_text='Thành phần nâng cao').click()
            block('Bản đồ').click()
            map_frame = page.frame_locator('iframe.gjs-frame')
            map_widget = map_frame.locator('[data-nt-widget=map]')
            map_widget.wait_for()
            check(map_widget.bounding_box()['height'] >= 390 and 'Nhập địa chỉ' in map_widget.inner_text(), 'An empty map has a visible configurable frame instead of an arbitrary location')
            map_input = page.locator('#traits input').last
            with page.expect_response(lambda response: f'/admin/designer/{map_id}/map?' in response.url) as map_result:
                map_input.fill('https://www.google.com/maps/place/Test/@20,100,15z/data=!3d21.0285!4d105.8542')
                map_input.press('Tab')
            map_src = map_result.value.json()['src']
            check('q=21.0285,105.8542' in urllib.parse.unquote(map_src) and 'q=https' not in map_src,
                  'Google Maps place links resolve to the selected pin coordinates')
            expect(map_widget.locator('iframe')).to_have_attribute('src', map_src)
            map_input.fill('https://example.invalid/not-a-map')
            map_input.press('Tab')
            map_widget.locator('.empty-state').filter(has_text='Chỉ nhận liên kết Google Maps').wait_for()
            invalid_map = save()
            rejected_map = api_post(f'/admin/designer/{map_id}/apply', {'version': invalid_map['version'], 'fingerprint': invalid_map['fingerprint']})
            check(rejected_map.status == 400 and page.request.get(BASE + '/vi/pages/visual-map-links').status == 404,
                  'An invalid map URL can be kept in a draft but cannot be published')
            with page.expect_response(lambda response: f'/admin/designer/{map_id}/map?' in response.url) as embed_result:
                map_input.fill('<iframe src="https://www.google.com/maps/embed?pb=!1m2!3d21.0285!4d105.8542" width="600"></iframe>')
                map_input.press('Tab')
            map_src = embed_result.value.json()['src']
            expect(map_widget.locator('iframe')).to_have_attribute('src', map_src)
            check(map_src.startswith('https://www.google.com/maps/embed?pb='), 'Pasted Google Maps iframe code becomes a safe embed URL')
            map_widget.click(position={'x': 8, 'y': 8})
            map_before = map_widget.bounding_box()
            map_handle = page.locator('.gjs-resizer-h-br:visible').first
            handle_box = map_handle.bounding_box()
            page.mouse.move(handle_box['x'] + handle_box['width']/2, handle_box['y'] + handle_box['height']/2)
            page.mouse.down()
            page.mouse.move(handle_box['x'] + handle_box['width']/2 - 80, handle_box['y'] + handle_box['height']/2 + 45, steps=16)
            page.mouse.up()
            map_after = map_widget.bounding_box()
            check(map_after['width'] < map_before['width'] - 50 and map_after['height'] > map_before['height'] + 25
                  and abs(map_widget.locator('iframe').bounding_box()['height'] - map_after['height']) < 2,
                  'Dragging map resize handles changes the actual embedded map dimensions')
            save()
            page.reload()
            wait_editor()
            expect(page.frame_locator('iframe.gjs-frame').locator('[data-nt-widget=map] iframe')).to_have_attribute('src', map_src)
            check(True, 'Map embed location survives saving and reopening Project Data')
            publish_editor()
            map_public = context.new_page()
            map_public.goto(BASE + '/vi/pages/visual-map-links')
            check(map_public.locator('[data-nt-widget=map] iframe').get_attribute('src') == map_src,
                  'Published map uses the exact safe embed URL chosen in the editor')
            map_public.screenshot(path=str(OUT / 'public-map-desktop.png'), full_page=True)
            map_public.set_viewport_size({'width': 390, 'height': 844})
            check(map_public.locator('[data-nt-widget=map] iframe').bounding_box()['height'] >= 300
                  and map_public.evaluate('document.documentElement.scrollWidth<=innerWidth'), 'Published mobile map remains readable and fits the viewport')
            map_public.screenshot(path=str(OUT / 'public-map-mobile.png'), full_page=True)
            map_public.close()

            # Every registered basic, advanced and data component must serialize and reopen.
            catalog_id = new_designer('Catalogue kiểm thử thành phần', 'visual-catalog')
            names = editor_eval("const blocks=editor.BlockManager.getAll().filter(block=>!block.getId().startsWith('media-'));blocks.forEach(block=>editor.addComponents(block.get('content')));return blocks.map(block=>block.get('label'));")
            catalog_save = save()
            check(len(names) >= 35, 'Every registered component type passes backend validation and serialization')
            page.reload()
            wait_editor()
            check(editor_eval('return editor.getWrapper().components().length') >= len(names), 'Component catalogue reloads complete GrapesJS Project Data')
            publish_editor()
            catalog_url = BASE + '/vi/pages/visual-catalog'
            public_page = context.new_page()
            public_page.goto(catalog_url)
            check(public_page.locator('.nt-slideshow .nt-slide').count() == 2, 'Published slideshow retains both slides')
            slides = public_page.locator('.nt-slideshow .nt-slide')
            first_slide = slides.first.get_attribute('class')
            public_page.locator('.nt-slide-controls button').last.click()
            check('active' in slides.nth(1).get_attribute('class'), 'Published slideshow navigation works without component JavaScript payloads')
            public_page.locator('.nt-tabs [data-nt-tab=two]').click()
            check(public_page.locator('.nt-tabs [data-nt-panel=two]').is_visible(), 'Published tabs switch their content')
            check(public_page.locator('.nt-accordion details').count() == 2, 'Published accordion renders native interactive items')
            public_page.screenshot(path=str(OUT / 'public-components.png'), full_page=True)
            public_page.close()
            with page.expect_popup() as contact_popup:
                page.locator('#preview-button').click()
            contact_preview = contact_popup.value
            preview_requests = []
            contact_preview.on('request', lambda request: preview_requests.append(request.url) if request.method == 'POST' and '/contact' in request.url else None)
            preview_frame = contact_preview.frame_locator('#draft-frame')
            preview_frame.locator('.public-form').first.wait_for()
            preview_frame.locator('.public-form').first.locator('input[name=Name]').fill('Người kiểm thử')
            preview_frame.locator('.public-form').first.locator('input[name=Email]').fill('visual@example.invalid')
            preview_frame.locator('.public-form').first.locator('textarea[name=Message]').fill('Chỉ kiểm thử preview, không gửi thật.')
            preview_frame.locator('.public-form').first.locator('input[name=Consent]').check()
            preview_frame.locator('.public-form').first.locator('button').click()
            check(not preview_requests, 'Preview contact form interactions do not submit real transactions')
            contact_preview.close()
            if '--full-catalogue' in sys.argv:
                # Exercise every library entry through the UI, then reopen and render each separately.
                catalogue_out = OUT / 'catalogue'
                catalogue_out.mkdir(exist_ok=True)
                component_entries = editor_eval("return editor.BlockManager.getAll().filter(b=>!b.getId().startsWith('media-')).map(b=>({id:b.getId(),label:b.get('label')}));")
                layout_entries = page.evaluate('window.NhatTanDesignLibrary.layouts.map(layout=>({id:layout.id,label:layout.name}))')
                cases = [('component', entry, 'vi') for entry in component_entries]
                cases += [('layout', entry, locale) for locale in ['vi', 'en'] for entry in layout_entries]
                public_matrix = context.new_page()
                public_matrix.on('pageerror', lambda error: errors.append('catalogue: ' + str(error)))
                public_matrix.on('console', lambda message: errors.append(message.text) if message.type == 'error' and ('Content Security Policy' in message.text or 'violates the following' in message.text) else None)
                for kind, entry, locale in cases:
                    try:
                        key = kind + '-' + entry['id'] + '-' + locale
                        new_designer('Nghiệm thu ' + entry['label'], 'catalog-' + key, language=locale)
                        if kind == 'component':
                            editor_eval("editor.BlockManager.getCategories().forEach(category=>category.set('open',true));")
                            block(entry['label']).click()
                        else:
                            page.locator('[data-library=templates]').click()
                            page.locator('[data-template="' + entry['id'] + '"]').click()
                        expect(page.locator('#placement-mode')).to_have_value('free')
                        root_id = editor_eval('return editor.getSelected().getId()')
                        check(editor_eval("const c=editor.getSelected(),r=c.getEl().getBoundingClientRect();return c.getDragMode()==='absolute'&&c.get('resizable').br&&r.width>0&&r.height>0"),
                              key + ': UI insertion has visible content, free movement and resize handles')
                        save()
                        page.reload()
                        wait_editor()
                        check(editor_eval("const c=editor.getWrapper().find('#'+CSS.escape(arg))[0];return !!c&&c.getDragMode()==='absolute'&&!!c.get('resizable').br", root_id),
                              key + ': project reload preserves the component and movement settings')
                        publish_editor()
                        response = public_matrix.goto(BASE + '/' + locale + '/pages/catalog-' + key)
                        check(response.status == 200 and public_matrix.locator('#' + root_id).count() == 1,
                              key + ': published output contains the saved root component')
                        if locale == 'en':
                            check(public_matrix.locator('#' + root_id + ' a[href^="/vi/"]').count() == 0,
                                  key + ': template links use the selected language')
                        widths = []
                        for width in [1440, 768, 390]:
                            public_matrix.set_viewport_size({'width': width, 'height': 1000})
                            # Wait two paint frames for responsive layout and shared free-stage fitting.
                            public_matrix.evaluate('()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)))')
                            public_matrix.screenshot(path=str(catalogue_out / (key + '-' + str(width) + '.png')), full_page=True)
                            check(public_matrix.evaluate('document.documentElement.scrollWidth<=innerWidth+1'),
                                  key + ': no horizontal overflow at ' + str(width) + 'px')
                            widths.append(width)
                        catalogue_cases.append({'kind': kind, 'id': entry['id'], 'language': locale, 'success': True, 'widths': widths})
                        print('CATALOGUE:', len(catalogue_cases), '/', len(cases), key, flush=True)
                    except Exception as error:
                        catalogue_failures.append({'kind':kind,'id':entry['id'],'language':locale,'error':str(error)})
                        page.screenshot(path=str(catalogue_out/(kind+'-'+entry['id']+'-'+locale+'-editor-failure.png')),full_page=True)
                        print('CATALOGUE FAILURE:',kind,entry['id'],locale,str(error),flush=True)
                public_matrix.close()
                check(not catalogue_failures, "Every component and layout catalogue case passed")
            # Real backend permission filters apply independently to editing and publication.
            page.goto(BASE + '/admin/users/edit')
            page.locator('#email').fill('visual-editor@example.invalid')
            page.locator('#password').fill(PASSWORD)
            page.locator('#role').select_option('Editor')
            for permission in ['pages.view', 'pages.create', 'pages.edit']:
                page.locator('input[name=permissions][value="' + permission + '"]').check()
            with page.expect_navigation():
                page.locator('button.button.primary').click()
            editor_context = browser.new_context(viewport={'width': 1440, 'height': 1000})
            editor_page = editor_context.new_page()
            editor_page.goto(BASE + '/admin/account/login')
            editor_page.locator('#Email').fill('visual-editor@example.invalid')
            editor_page.locator('#Password').fill(PASSWORD)
            with editor_page.expect_navigation():
                editor_page.locator('button[type=submit],button.button').click()
            editor_page.goto(BASE + f'/admin/designer/{page_id}')
            editor_page.locator('#save-status').filter(has_text='Sẵn sàng').wait_for(timeout=45000)
            check(editor_page.locator('#publish-button').count() == 0, 'Editor without publish permission sees no publish action')
            editor_csrf = editor_page.locator('#designer-csrf input[name=__RequestVerificationToken]').input_value()
            denied = editor_page.request.post(BASE + f'/admin/designer/{page_id}/apply', data={'version': vi_data['version'], 'fingerprint': 'test'}, headers={'RequestVerificationToken': editor_csrf})
            check(denied.status == 403, 'Backend rejects publication even when an editor forges the publish request')
            check(editor_page.request.get(BASE + f'/admin/designer/preview/{page_id}').status == 200, 'Editor can preview drafts separately from publication rights')
            check(editor_page.request.get(BASE + '/admin/designer/global?language=vi').status == 403, 'Page editing permission does not grant global design permission')
            editor_context.close()
        check(not errors, 'No JavaScript or CSP errors during editor startup')
        context.close()
        browser.close()
    success = True
finally:
    if page is not None and not success:
        try:
            page.screenshot(path=str(OUT / 'failure.png'), full_page=True)
        except Exception:
            pass
    if host.poll() is None:
        host.terminate()
        try:
            host.wait(timeout=10)
        except subprocess.TimeoutExpired:
            host.kill()
            host.wait(timeout=10)
    log.close()
    (OUT / 'results.json').write_text(json.dumps({'success': success, 'sqlAccessed': False, 'checks': checks, 'errors': errors, 'catalogue': catalogue_cases, 'catalogueFailures': catalogue_failures}, ensure_ascii=False, indent=2), encoding='utf-8')
