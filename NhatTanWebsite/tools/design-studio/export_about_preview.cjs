// Export the verified Razor render as a static local preview. Does not access SQL or publish CMS content.
const fs=require('node:fs');
const path=require('node:path');
const root=path.resolve(__dirname,'../..');
const scriptVersion=require('node:crypto').createHash('sha256').update(fs.readFileSync(path.join(root,'src/NhatTanWebsite.Web/wwwroot/js/hospitality-preview.js'))).digest('hex').slice(0,12);
const destination=path.join(root,'src/NhatTanWebsite.Web/wwwroot/preview');
fs.mkdirSync(destination,{recursive:true});
for(const language of ['vi','en']){
  const source=path.join(root,'artifacts/hospitality-about','rendered-'+language+'.html');
  let html=fs.readFileSync(source,'utf8');
  if(!html.includes('class="nta-hotels"')||html.split('class="nta-property"').length-1!==11)throw Error('Expected verified introduction render: '+source);
  const main=html.match(/<div class="nt-about">[\s\S]*?(?=\s*<\/main>)/)?.[0];
  if(!main)throw Error('Introduction markup missing');
  // Use properties accepted by the CMS CSS sanitizer, preserving spacing after import.
  const css=fs.readFileSync(path.join(root,'src/NhatTanWebsite.Web/wwwroot/css/hospitality-about.css'),'utf8')
    .replace(/margin-inline:([^;}]+)/g,'margin-left:$1;margin-right:$1')
    .replace(/padding-block:([^;}]+)/g,'padding-top:$1;padding-bottom:$1')
    .replace(/inset:0(?=[;}])/g,'top:0;right:0;bottom:0;left:0');
  fs.writeFileSync(path.join(destination,'hospitality-'+language+'.json'),JSON.stringify({
    language,title:language==='vi'?'Giới thiệu Nhật Tân':'About Nhật Tân',slug:'gioi-thieu',
    page:{formatVersion:1,html:main,css,projectJson:'{}',showPageHeading:false,showFeaturedImage:false,useSiteLayout:true}
  }));
  html=html.replace(/<link[^>]+href="\/design\/global\/[^\"]+"[^>]*>/g,'');
  html=html.replace(/http:\/\/127\.0\.0\.1:\d+\/(vi|en)\/pages\/gioi-thieu/g,(_,lang)=>'http://localhost:5240/preview/hospitality-'+lang+'.html');
  html=html.replace(/href="\/(vi|en)\/pages\/gioi-thieu"/g,(_,lang)=>'href="/preview/hospitality-'+lang+'.html"');
  html=html.replace('</head>','<meta name="robots" content="noindex,nofollow" /></head>');
  const notice=language==='vi'?'Bản xem trước trang giới thiệu':'Introduction preview';
  const label=language==='vi'?'Áp dụng thiết kế':'Apply design';
  const help=language==='vi'?'Lưu vào CMS, sau đó xác nhận xuất bản.':'Save to the CMS, then confirm publication.';
  html=html.replace('<main id="main">','<main id="main"><div class="nta-preview-toolbar"><div><strong>'+notice+'</strong><p id="cms-import-status" role="status">'+help+'</p></div><button type="button" class="nta-button" id="prepare-cms-draft" data-language="'+language+'">'+label+' ↗</button></div>');
  html=html.replace('</body>','<script src="/js/hospitality-preview.js?v='+scriptVersion+'" defer></script></body>');
  fs.writeFileSync(path.join(destination,'hospitality-'+language+'.html'),html);
  console.log('Exported /preview/hospitality-'+language+'.html');
}
