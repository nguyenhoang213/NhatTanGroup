"""Create the Signature homepage draft through the existing authenticated CMS API."""
import json, os, sys
from pathlib import Path
from playwright.sync_api import sync_playwright
sys.stdout.reconfigure(encoding='utf-8')
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'artifacts/signature-design'
BASE='https://localhost:7240'
HOME='a9925ac8-595b-4e6d-9fc3-8966f07d448b'
with sync_playwright() as p:
    browser=p.chromium.launch(channel='msedge',headless=True)
    context=browser.new_context(ignore_https_errors=True,viewport={'width':1440,'height':1000})
    page=context.new_page()
    page.goto(BASE+'/admin/account/login')
    page.locator('#Email').fill(os.environ['CMS_VERIFY_USERNAME'])
    page.locator('#Password').fill(os.environ['CMS_VERIFY_PASSWORD'])
    with page.expect_navigation():page.locator('button[type=submit],button.button').click()
    assert page.url==BASE+'/admin'
    page.route('**/js/designer.js*',lambda route:route.fulfill(content_type='application/javascript',body='/* Signature authoring session */'))
    page.goto(BASE+'/admin/designer/'+HOME)
    token=page.locator('#designer-csrf input').input_value()
    headers={'RequestVerificationToken':token}
    mapping=json.loads((OUT/'assets.json').read_text(encoding='utf-8')) if (OUT/'assets.json').exists() else {}
    for key,name in [('HERO','hero'),('LOBBY','lobby'),('DINING','dining')]:
        if key in mapping:continue
        asset=ROOT/f'tools/design-studio/assets/signature-{name}-v1.png'
        response=page.request.post(BASE+f'/admin/designer/{HOME}/upload',headers=headers,multipart={'files':{'name':asset.name,'mimeType':'image/png','buffer':asset.read_bytes()},'folder':'Signature concept'})
        assert response.ok,response.text()
        mapping[key]=response.json()['assets'][0]
        (OUT/'assets.json').write_text(json.dumps(mapping,indent=2),encoding='utf-8')
        print('Uploaded '+name,flush=True)
    html=(ROOT/'tools/design-studio/signature-home.html').read_text(encoding='utf-8')
    english='--english' in sys.argv
    if english:
        translations=json.loads((ROOT/'tools/design-studio/english-copy.json').read_text(encoding='utf-8'))
        for original,translated in sorted(translations.items(),key=lambda pair:len(pair[0]),reverse=True):html=html.replace(original,translated)
        html=html.replace('/vi/','/en/')
    for key,asset in mapping.items():html=html.replace('__'+key+'__',asset['src'])
    css=(ROOT/'tools/design-studio/signature-home.css').read_text(encoding='utf-8')
    page.wait_for_function('typeof grapesjs !== "undefined"')
    payload=page.evaluate('''async ({html,css})=>{
      const editor=grapesjs.init({container:'#grapes-editor',height:'900px',storageManager:false,telemetry:false,cssIcons:'',fromElement:false,allowScripts:false,avoidInlineStyle:true,panels:{defaults:[]},components:html,style:css});
      await new Promise(resolve=>editor.on('load',resolve));
      function configure(component){
        const tag=component.get('tagName');
        if(component.getClasses().some(name=>['sg-photo-accent','sg-stamp'].includes(name)))return;
        if(component.get('type')==='textnode')return;
        component.set({dmode:'absolute',resizable:{tl:1,tc:1,tr:1,cl:1,cr:1,bl:1,bc:1,br:1}});
        component.addClass('nt-free-position');
        if(['div','section','header','footer','nav','article'].includes(tag))component.addClass('nt-free-stage');
        if(!['p','h1','h2','h3','h4','span','small','summary'].includes(tag))component.components().forEach(configure);
      }
      editor.getWrapper().components().forEach(configure);
      return {formatVersion:1,html:editor.getHtml(),css:editor.getCss({avoidProtected:true}),projectJson:JSON.stringify(editor.getProjectData()),showPageHeading:false,showFeaturedImage:false,useSiteLayout:false};
    }''',{'html':html,'css':css})
    (OUT/('page-en.json' if english else 'page.json')).write_text(json.dumps(payload,ensure_ascii=False,indent=2),encoding='utf-8')
    if '--save' in sys.argv:
        if english:
            vi=page.request.get(BASE+f'/admin/designer/{HOME}/data').json()
            page.goto(BASE+'/admin/designer/new?module=home&language=en&translationKey='+vi['translationKey'])
            if page.locator('#new-title').count():
                create_token=page.locator('form[action="/admin/designer/create"] input[name=__RequestVerificationToken]').input_value()
                response=page.request.post(BASE+'/admin/designer/create',form={'__RequestVerificationToken':create_token,'module':'home','language':'en','title':'Home','slug':'home','translationKey':vi['translationKey']})
                assert response.ok,response.text()
                HOME=response.url.rsplit('/',1)[-1]
            else:HOME=page.url.rsplit('/',1)[-1]
            data=page.request.get(BASE+f'/admin/designer/{HOME}/data').json()
            saved_file=OUT/'saved-en.json'
            expected=json.loads(saved_file.read_text(encoding='utf-8'))['version'] if saved_file.exists() else 1
            if data['version']!=expected or (not saved_file.exists() and data['html'].strip()):raise RuntimeError('English homepage contains another draft; refusing overwrite')
            response=page.request.post(BASE+f'/admin/designer/{HOME}/save',headers=headers,data={'version':data['version'],'title':data['title'],'slug':data['slug'],'page':payload})
            assert response.ok,response.text()
            result=response.json();result['id']=HOME
            saved_file.write_text(json.dumps(result,indent=2),encoding='utf-8')
            print(json.dumps(result),flush=True)
            browser.close();sys.exit(0)
        data=page.request.get(BASE+f'/admin/designer/{HOME}/data').json()
        expected=json.loads((OUT/'saved.json').read_text(encoding='utf-8'))['version'] if (OUT/'saved.json').exists() else 129
        if data['version']!=expected:raise RuntimeError('Homepage changed since inventory. Preserve it and select another review page.')
        if not (OUT/'before-save.json').exists():(OUT/'before-save.json').write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
        response=page.request.post(BASE+f'/admin/designer/{HOME}/save',headers=headers,data={'version':data['version'],'title':data['title'],'slug':data['slug'],'page':payload})
        assert response.ok,response.text()
        result=response.json()
        (OUT/'saved.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
        if not (OUT/'template.json').exists():
            response=page.request.post(BASE+'/admin/designer/templates?language=vi',headers=headers,data={'name':'Nhật Tân Signature · Trang chủ','page':payload})
            assert response.ok,response.text()
            (OUT/'template.json').write_text(response.text(),encoding='utf-8')
        else:
            template_id=json.loads((OUT/'template.json').read_text())['id']
            template=page.request.get(BASE+f'/admin/designer/{template_id}/data').json()
            if template['version']==1:
                updated=page.request.post(BASE+f'/admin/designer/{template_id}/save',headers=headers,data={'version':template['version'],'title':template['title'],'slug':template['slug'],'page':payload})
                assert updated.ok,updated.text()
        print(json.dumps(result),flush=True)
    print('Signature project prepared',flush=True)
    context.close();browser.close()
