// Export the verified homepage render for review and authenticated CMS import.
const fs=require('node:fs'),path=require('node:path');
const root=path.resolve(__dirname,'../..'),destination=path.join(root,'src/NhatTanWebsite.Web/wwwroot/preview');
const scriptVersion=require('node:crypto').createHash('sha256').update(fs.readFileSync(path.join(root,'src/NhatTanWebsite.Web/wwwroot/js/hospitality-preview.js'))).digest('hex').slice(0,12);
fs.mkdirSync(destination,{recursive:true});
for(const language of ['vi','en']){
  let html=fs.readFileSync(path.join(root,'artifacts/hospitality-home/rendered-'+language+'.html'),'utf8');
  const main=html.match(/<div class="nt-home">[\s\S]*?(?=\s*<\/main>)/)?.[0];
  if(!main||main.split('class="nth-property-link"').length-1!==11)throw Error('Expected the verified 11-property homepage');
  const css=fs.readFileSync(path.join(root,'src/NhatTanWebsite.Web/wwwroot/css/hospitality-home.css'),'utf8');
  fs.writeFileSync(path.join(destination,'home-'+language+'.json'),JSON.stringify({
    module:'home',language,slug:'home',title:language==='vi'?'Trang chủ Nhật Tân':'Nhật Tân homepage',
    page:{formatVersion:1,html:main,css,projectJson:'{}',showPageHeading:false,showFeaturedImage:false,useSiteLayout:true}
  }));
  html=html.replace(/<link[^>]+href="\/design\/global\/[^\"]+"[^>]*>/g,'');
  html=html.replace(/http:\/\/127\.0\.0\.1:\d+\/(vi|en)(?![a-z/])/g,(_,lang)=>'http://localhost:5240/preview/home-'+lang+'.html');
  html=html.replace(/href="\/(vi|en)"/g,(_,lang)=>'href="/preview/home-'+lang+'.html"');
  html=html.replace(/href="\/(vi|en)\/pages\/gioi-thieu"/g,(_,lang)=>'href="/preview/hospitality-'+lang+'.html"');
  html=html.replace('</head>','<meta name="robots" content="noindex,nofollow" /></head>');
  const notice=language==='vi'?'Bản xem trước trang chủ':'Homepage preview';
  const label=language==='vi'?'Áp dụng thiết kế':'Apply design';
  const help=language==='vi'?'Xem trước và xác nhận cập nhật trang chủ trong CMS.':'Preview and confirm the homepage update in the CMS.';
  html=html.replace('<main id="main">','<main id="main"><div class="nta-preview-toolbar"><div><strong>'+notice+'</strong><p id="cms-import-status" role="status">'+help+'</p></div><button type="button" class="nta-button" id="prepare-cms-draft" data-module="home" data-language="'+language+'">'+label+' ↗</button></div>');
  html=html.replace('</body>','<script src="/js/hospitality-preview.js?v='+scriptVersion+'" defer></script></body>');
  fs.writeFileSync(path.join(destination,'home-'+language+'.html'),html);
  console.log('Exported /preview/home-'+language+'.html');
}
