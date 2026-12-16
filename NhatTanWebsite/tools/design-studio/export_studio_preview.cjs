// Export isolated, read-only previews and explicit CMS draft import payloads.
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const root=path.resolve(__dirname,'../..'),source=path.join(root,'artifacts/unified-studio'),dest=path.join(root,'src/NhatTanWebsite.Web/wwwroot/preview');
const version=crypto.createHash('sha256').update(fs.readFileSync(path.join(root,'src/NhatTanWebsite.Web/wwwroot/js/hospitality-preview.js'))).digest('hex').slice(0,12);
for(const language of ['vi','en'])for(const slot of ['header','footer','brands','sectors','news','jobs','contact']){
 const shared=['header','footer'].includes(slot),file=shared?slot:'layout-'+slot;
 const data=JSON.parse(fs.readFileSync(path.join(source,slot+'-'+language+'.json'),'utf8'));
 let html=fs.readFileSync(path.join(source,slot+'-'+language+'.html'),'utf8');
 const title=shared?(slot==='header'?'Menu / Header':'Footer'):data.title;
 const toolbar='<div class="nta-preview-toolbar"><div><strong>'+title+'</strong><p id="cms-import-status" role="status">'+(language==='vi'?'Chỉ hiển thị phần đang thiết kế.':'Only the part being designed is shown.')+'</p></div><button class="nta-button" type="button" id="prepare-cms-draft" data-module="'+data.module+'" data-slug="'+slot+'" data-language="'+language+'">'+(language==='vi'?'Mở bản nháp trong CMS':'Open CMS draft')+' ↗</button></div>';
 html=html.replace(/<input\b(?=[^>]*\bname="__RequestVerificationToken")[^>]*>/g,'').replace(/http:\/\/127\.0\.0\.1:\d+/g,'http://localhost:5240').replace(/<link[^>]+href="\/design\/global\/[^\"]+"[^>]*>/g,'');
 html=html.replace('</head>','<link rel="stylesheet" href="/css/hospitality-about.css" /></head>').replace(/(<body[^>]*>)/,'$1'+toolbar).replace('</body>','<script src="/js/hospitality-preview.js?v='+version+'" defer></script></body>');
 fs.writeFileSync(path.join(dest,file+'-'+language+'.html'),html);
 fs.writeFileSync(path.join(dest,file+'-'+language+'.json'),JSON.stringify({module:data.module,slug:slot,language,title:data.title,requiresIsolatedStudio:true,page:{formatVersion:1,html:data.html,css:data.css,projectJson:'{}',showPageHeading:false,showFeaturedImage:false,useSiteLayout:true}}));
 console.log('/preview/'+file+'-'+language+'.html');
}
