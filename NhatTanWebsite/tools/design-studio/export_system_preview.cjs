// Read-only review snapshots and a real CMS Header import payload.
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const root=path.resolve(__dirname,'../..'),out=path.join(root,'artifacts/hospitality-system'),destination=path.join(root,'src/NhatTanWebsite.Web/wwwroot/preview');
fs.mkdirSync(destination,{recursive:true});
const routes=JSON.parse(fs.readFileSync(path.join(out,'routes.json'),'utf8'));
const scriptVersion=crypto.createHash('sha256').update(fs.readFileSync(path.join(root,'src/NhatTanWebsite.Web/wwwroot/js/hospitality-preview.js'))).digest('hex').slice(0,12);
const links=new Map(routes.map(r=>[r.url,'/preview/site-'+r.language+'-'+r.key+'.html']));
for(const language of ['vi','en']){links.set('/'+language,'/preview/home-'+language+'.html');links.set('/'+language+'/pages/gioi-thieu','/preview/hospitality-'+language+'.html');}
function snapshot(html,language,toolbar){
 html=html.replace(/<link[^>]+href="\/design\/global\/[^\"]+"[^>]*>/g,'').replace(/<input\b(?=[^>]*\bname="__RequestVerificationToken")[^>]*>/g,'');
 html=html.replace(/href="([^\"]+)"/g,(all,href)=>links.has(href)?'href="'+links.get(href)+'"':all);
 html=html.replace(/http:\/\/127\.0\.0\.1:\d+/g,'http://localhost:5240');
 html=html.replace('</head>','<meta name="robots" content="noindex,nofollow" /></head>');
 html=html.replace('<main id="main">','<main id="main">'+toolbar);
 return html.replace('</body>','<script src="/js/preview-sandbox.js" defer></script></body>');
}
for(const route of routes){
 const html=fs.readFileSync(path.join(out,route.language+'-'+route.key+'.html'),'utf8');
 const text=route.language==='vi'?'Xem trước bố cục · Nội dung minh họa':'Layout preview · Sample content';
 const label=route.language==='vi'?'Các trang mới':'All refreshed pages';
 const toolbar='<div class="nta-preview-toolbar"><div><strong>'+text+'</strong></div><a class="nta-button" href="/preview/site-'+route.language+'.html">'+label+' ↗</a></div>';
 fs.writeFileSync(path.join(destination,'site-'+route.language+'-'+route.key+'.html'),snapshot(html,route.language,toolbar));
}
for(const language of ['vi','en']){
 const base=fs.readFileSync(path.join(out,language+'-brands.html'),'utf8');
 const labels=language==='vi'?{brands:'Hệ thống cơ sở',sectors:'Lĩnh vực',news:'Tin tức',jobs:'Tuyển dụng',contact:'Liên hệ','brand-detail':'Chi tiết cơ sở','sector-detail':'Chi tiết lĩnh vực','news-detail':'Chi tiết bài viết','job-detail':'Chi tiết tuyển dụng'}:{brands:'Our collection',sectors:'Our hospitality',news:'Journal',jobs:'Careers',contact:'Contact','brand-detail':'Property detail','sector-detail':'Hospitality detail','news-detail':'Story detail','job-detail':'Career detail'};
 const list=routes.filter(r=>r.language===language).map(r=>'<a href="'+links.get(r.url)+'"><span>'+r.key.toUpperCase()+'</span><h3>'+labels[r.key]+'</h3><b aria-hidden="true">↗</b></a>').join('');
 const hub='<section class="section"><div class="container-wide"><p class="eyebrow">NHẬT TÂN · HOSPITALITY DESIGN</p><h1>'+(language==='vi'?'Khám phá các trang mới.':'Explore the refreshed pages.')+'</h1><p>'+(language==='vi'?'Bản xem bố cục với nội dung minh họa. Các biểu mẫu ở đây không gửi dữ liệu.':'Layout previews with sample content. Forms here do not submit data.')+'</p><p><a class="button primary" href="/preview/header-'+language+'.html">'+(language==='vi'?'Xem và áp dụng Header trong CMS':'Preview and apply the CMS Header')+' ↗</a></p><div class="hp-shortcut-grid">'+list+'</div></div></section>';
 fs.writeFileSync(path.join(destination,'site-'+language+'.html'),snapshot(base.replace(/<main id="main">[\s\S]*?<\/main>/,'<main id="main">'+hub+'</main>'),language,''));
 const header=JSON.parse(fs.readFileSync(path.join(out,'header-'+language+'.json'),'utf8'));
 if(header.module!=='menus'||header.slug!=='header'||!header.html.includes('data-nt-widget="navigation"'))throw Error('Expected the converted CMS Header');
 const css=fs.readFileSync(path.join(root,'src/NhatTanWebsite.Web/wwwroot/css/hospitality-header.css'),'utf8');
 fs.writeFileSync(path.join(destination,'header-'+language+'.json'),JSON.stringify({module:'menus',language,slug:'header',title:language==='vi'?'Header dùng chung Nhật Tân':'Nhật Tân shared Header',page:{formatVersion:1,html:header.html,css,projectJson:'{}',showPageHeading:false,showFeaturedImage:false,useSiteLayout:true}}));
 const title=language==='vi'?'Header dùng chung · Chỉnh sửa trong CMS':'Shared Header · Edit in the CMS';
 const help=language==='vi'?'Menu và nút ngôn ngữ giữ liên kết với dữ liệu CMS.':'Navigation and language switching stay connected to CMS data.';
 const toolbar='<div class="nta-preview-toolbar"><div><strong>'+title+'</strong><p id="cms-import-status" role="status">'+help+'</p></div><button class="nta-button" type="button" id="prepare-cms-draft" data-module="menus" data-language="'+language+'">'+(language==='vi'?'Đưa vào Menu → Header':'Save to Menu → Header')+' ↗</button></div>';
 const headerPreview=snapshot(base,language,toolbar).replace('</body>','<script src="/js/hospitality-preview.js?v='+scriptVersion+'" defer></script></body>');
 fs.writeFileSync(path.join(destination,'header-'+language+'.html'),headerPreview);
 console.log('Exported /preview/site-'+language+'.html and /preview/header-'+language+'.html');
}
