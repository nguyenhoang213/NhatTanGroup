'use strict';
window.NhatTanDesignLibrary=(()=>{
    const image='/images/designer-placeholder.svg';
    const paragraph='<p>[Nhập nội dung chính thức tại đây]</p>';
    const heading='<h2>[Tiêu đề nội dung]</h2>';
    const button='<a class="button primary" href="/vi/contact">Tìm hiểu thêm ↗</a>';
    const photo=(alt='Chọn hình ảnh từ thư viện')=>`<img src="${image}" alt="${alt}" loading="lazy" />`;
    const section=(content,background='cream')=>`<section class="section bg-${background}"><div class="container-wide">${content}</div></section>`;
    const source=(type,count=3)=>`<div data-nt-source="${type}" data-nt-count="${count}" data-nt-order="featured" data-nt-layout="grid"></div>`;
    const icon=kind=>`<svg viewBox="0 0 32 32" fill="none" stroke="currentColor" stroke-width="1.3" aria-hidden="true">${({text:'<path d="M5 7h22M16 7v19M10 26h12"/>',image:'<rect x="3" y="5" width="26" height="22" rx="2"/><circle cx="11" cy="12" r="3"/><path d="m5 25 10-10 6 6 4-4 4 5"/>',columns:'<rect x="3" y="6" width="26" height="21" rx="2"/><path d="M12 6v21M21 6v21"/>',box:'<rect x="4" y="4" width="24" height="24" rx="2"/><path stroke-dasharray="2 2" d="M9 9h14v14H9z"/>',data:'<rect x="3" y="5" width="26" height="23" rx="2"/><path d="M3 12h26M12 12v16M21 12v16M3 20h26"/>',video:'<rect x="3" y="6" width="26" height="21" rx="2"/><path d="m13 11 9 6-9 5z"/>',list:'<path d="M10 8h18M10 16h18M10 24h18"/><circle cx="4" cy="8" r="1"/><circle cx="4" cy="16" r="1"/><circle cx="4" cy="24" r="1"/>',button:'<rect x="2" y="9" width="28" height="15" rx="3"/><path d="M8 16h14m-4-4 4 4-4 4"/>'})[kind]||'<path d="M5 7h22v20H5zM5 15h22"/><path d="M11 20h10"/>'}</svg>`;
    const basic=[
        ['section','Section',section(heading+paragraph),'box'],
        ['container','Container','<div class="nt-container">'+heading+paragraph+'</div>','box'],
        ...[1,2,3,4].map(n=>['columns-'+n,`${n} cột`,`<div class="nt-columns nt-cols-${n}">${Array.from({length:n},(_,i)=>`<div class="nt-column"><h3>Cột ${i+1}</h3>${paragraph}</div>`).join('')}</div>`,'columns']),
        ['heading','Tiêu đề','<h2>[Tiêu đề của bạn]</h2>','text'],
        ['text','Văn bản định dạng','<div class="rich-copy"><p>Nhấn đúp để sửa <strong>nội dung văn bản</strong> tại đây.</p></div>','text'],
        ['image','Hình ảnh',photo(),'image'],
        ['video','Video','<video controls preload="none" width="100%"><source src="" type="video/mp4" /></video>','video'],
        ['button','Nút bấm',button,'button'],
        ['icon','Icon','<span class="nt-icon" role="img" aria-label="Biểu tượng">✦</span>','box'],
        ['divider','Đường phân cách','<hr />','box'],
        ['spacer','Khoảng trống','<div class="nt-spacer"></div>','box'],
        ['list','Danh sách','<ul><li>[Nội dung thứ nhất]</li><li>[Nội dung thứ hai]</li><li>[Nội dung thứ ba]</li></ul>','list'],
        ['table','Bảng dữ liệu','<table><thead><tr><th>Tiêu đề 1</th><th>Tiêu đề 2</th><th>Tiêu đề 3</th></tr></thead><tbody><tr><td>Nội dung</td><td>Nội dung</td><td>Nội dung</td></tr><tr><td>Nội dung</td><td>Nội dung</td><td>Nội dung</td></tr></tbody></table>','data']
    ];
    const hero='<section class="section block-hero bg-dark"><div class="hero-media"></div><div class="hero-content container-wide"><span class="eyebrow">NHẬT TÂN GROUP</span><h1>[Thông điệp chính của tập đoàn]</h1><div class="rich-copy">'+paragraph+'</div>'+button+'</div></section>';
    const split=section('<div class="split-grid"><div><span class="eyebrow">NHẬT TÂN GROUP</span>'+heading+paragraph+button+'</div><div class="split-image">'+photo()+'</div></div>');
    const stats=section(heading+'<div class="stats-grid"><div><strong>[Số liệu]</strong><span>[Nhãn thống kê]</span></div><div><strong>[Số liệu]</strong><span>[Nhãn thống kê]</span></div><div><strong>[Số liệu]</strong><span>[Nhãn thống kê]</span></div></div>','white');
    const timeline=section(heading+'<ol class="timeline"><li><strong>[Năm]</strong><h3>[Cột mốc]</h3><p>[Nội dung đã được phê duyệt]</p></li><li><strong>[Năm]</strong><h3>[Cột mốc]</h3><p>[Nội dung đã được phê duyệt]</p></li><li><strong>[Năm]</strong><h3>[Cột mốc]</h3><p>[Nội dung đã được phê duyệt]</p></li></ol>');
    const contact=section('<div class="split-grid"><div><span class="eyebrow">KẾT NỐI VỚI CHÚNG TÔI</span><h2>Liên hệ Nhật Tân Group</h2>'+source('contact')+'</div><div data-nt-widget="contact"></div></div>','white');
    const advanced=[
        ['banner','Banner toàn chiều rộng',hero,'image'],
        ['slideshow','Slideshow','<section class="nt-slideshow"><div class="nt-slide">'+photo()+'<div><h2>[Thông điệp banner 1]</h2>'+paragraph+button+'</div></div><div class="nt-slide">'+photo()+'<div><h2>[Thông điệp banner 2]</h2>'+paragraph+button+'</div></div></section>','image'],
        ['gallery','Bộ sưu tập ảnh',section(heading+'<div class="gallery-grid">'+photo()+photo()+photo()+'</div>'),'image'],
        ['split','Ảnh kết hợp văn bản',split,'columns'],
        ['card','Thẻ nội dung','<article class="nt-card nt-content-card">'+photo()+'<h3>[Tiêu đề thẻ]</h3>'+paragraph+button+'</article>','box'],
        ['statistics','Số liệu thống kê',stats,'data'],
        ['timeline','Dòng thời gian',timeline,'list'],
        ['accordion','Accordion',section(heading+'<div class="nt-accordion"><details open><summary>[Câu hỏi thứ nhất]</summary><div>'+paragraph+'</div></details><details><summary>[Câu hỏi thứ hai]</summary><div>'+paragraph+'</div></details></div>'),'list'],
        ['tabs','Tabs',section('<div class="nt-tabs"><div class="nt-tab-buttons" role="tablist"><button type="button" data-nt-tab="one">Nội dung 1</button><button type="button" data-nt-tab="two">Nội dung 2</button></div><div class="nt-tab-panel active" data-nt-panel="one">'+heading+paragraph+'</div><div class="nt-tab-panel" data-nt-panel="two"><h2>[Tiêu đề tab thứ hai]</h2>'+paragraph+'</div></div>'),'columns'],
        ['map','Bản đồ','<div data-nt-widget="map" data-nt-map=""></div>','box'],
        ['contact','Biểu mẫu liên hệ','<div data-nt-widget="contact"></div>','list'],
        ['testimonials','Đánh giá khách hàng',section('<figure class="nt-testimonial"><blockquote>[Nhận xét của khách hàng đã được phép công bố]</blockquote><figcaption>[Tên khách hàng]</figcaption></figure>'),'text']
    ];
    const dataSources=[['sectors','Lĩnh vực hoạt động'],['brands','Thương hiệu thành viên'],['hotels','Danh sách khách sạn'],['restaurants','Nhà hàng'],['cafes','Cafe'],['news','Tin tức'],['jobs','Tuyển dụng'],['contact','Thông tin liên hệ'],['contact-details','Chi tiết liên hệ']];
    const layouts=[
        {id:'home-hero',name:'Banner trang chủ',html:hero},
        {id:'group-intro',name:'Giới thiệu tập đoàn',html:split},
        {id:'vision',name:'Tầm nhìn · Sứ mệnh · Giá trị',html:section('<span class="eyebrow">NỀN TẢNG PHÁT TRIỂN</span><h2>Tầm nhìn, sứ mệnh và giá trị cốt lõi</h2><div class="nt-columns nt-cols-3">'+['Tầm nhìn','Sứ mệnh','Giá trị cốt lõi'].map(title=>'<div class="nt-column nt-card"><h3>'+title+'</h3>'+paragraph+'</div>').join('')+'</div>','white')},
        {id:'history',name:'Lịch sử hình thành & phát triển',html:timeline},
        {id:'business',name:'Lĩnh vực hoạt động',html:section('<span class="eyebrow">NHẬT TÂN GROUP</span><h2>Lĩnh vực hoạt động</h2>'+source('sectors'))},
        {id:'brands',name:'Hệ thống thương hiệu thành viên',html:section('<h2>Dấu ấn thương hiệu</h2>'+source('brands',6),'white')},
        {id:'hotels',name:'Danh sách khách sạn',html:section('<h2>Hệ thống khách sạn</h2>'+source('hotels',6))},
        {id:'achievements',name:'Thành tựu và số liệu',html:stats},
        {id:'featured-news',name:'Tin tức nổi bật',html:section('<span class="eyebrow">CÂU CHUYỆN NHẬT TÂN</span><h2>Tin tức & hoạt động</h2>'+source('news'),'white')},
        {id:'careers',name:'Tuyển dụng',html:section('<h2>Cùng chúng tôi phát triển</h2>'+paragraph+source('jobs'))},
        {id:'contact-layout',name:'Liên hệ',html:contact},
        {id:'footer-layout',name:'Footer',html:'<footer class="nt-builder-footer"><div class="container-wide nt-columns nt-cols-3"><div>'+photo('Nhật Tân Group')+'<h3>NHẬT TÂN GROUP</h3></div><div>'+source('contact')+'</div><div><h3>Khám phá</h3><ul><li><a href="/vi/pages/gioi-thieu">Giới thiệu</a></li><li><a href="/vi/news">Tin tức</a></li><li><a href="/vi/contact">Liên hệ</a></li></ul></div></div></footer>'}
    ];

    function register(editor,{pageId,openMedia,insert,categories={},language='vi'}){
        const localize=html=>html.replaceAll('href="/vi/',`href="/${language}/`);
        const components=editor.DomComponents,blocks=editor.BlockManager;
        components.addType('nt-heading',{extend:'text',isComponent:el=>/^H[1-6]$/.test(el.tagName),model:{defaults:{name:'Tiêu đề',traits:[{type:'select',name:'tagName',label:'Cấp tiêu đề',changeProp:true,options:[1,2,3,4,5,6].map(n=>({id:'h'+n,name:'H'+n}))},{name:'id',label:'Tên neo liên kết'}]}}});
        components.addType('nt-section',{isComponent:el=>el.tagName==='SECTION'?{type:'nt-section'}:false,model:{defaults:{tagName:'section',name:'Section',droppable:true,traits:[{name:'id',label:'Tên neo liên kết'}]}}});
        components.addType('nt-container',{isComponent:el=>el.classList?.contains('nt-container')||el.classList?.contains('nt-column')?{type:'nt-container'}:false,model:{defaults:{name:'Container',droppable:true}}});
        components.addType('nt-columns',{isComponent:el=>el.classList?.contains('nt-columns')?{type:'nt-columns'}:false,model:{defaults:{name:'Bố cục cột',droppable:true}}});
        const dataTraits=[{type:'select',name:'data-nt-source',label:'Nguồn dữ liệu',options:dataSources.map(([id,name])=>({id,name}))},{type:'select',name:'data-nt-category',label:'Danh mục',options:[{id:'',name:'Tất cả danh mục'}]},{type:'number',name:'data-nt-count',label:'Số lượng hiển thị',min:1,max:24},{type:'select',name:'data-nt-order',label:'Thứ tự',options:[{id:'featured',name:'Nổi bật trước'},{id:'latest',name:'Mới nhất'},{id:'oldest',name:'Cũ nhất'},{id:'title',name:'Theo tên'}]},{type:'select',name:'data-nt-layout',label:'Kiểu bố cục',options:[{id:'grid',name:'Dạng lưới'},{id:'list',name:'Danh sách'},{id:'carousel',name:'Cuộn ngang'}]}];
        components.addType('nt-dynamic',{
            isComponent:el=>el.hasAttribute?.('data-nt-source')?{type:'nt-dynamic'}:false,
            model:{defaults:{name:'Dữ liệu CMS',droppable:false,editable:false,components:[],traits:dataTraits},init(){const update=()=>{const attributes=this.getAttributes(),source=attributes['data-nt-source'],key=['hotels','restaurants','cafes'].includes(source)?'brands':source;const values=[...(categories[key]||[])],selected=attributes['data-nt-category'];if(selected&&!values.includes(selected))values.push(selected);this.getTrait('data-nt-category')?.set('options',[{id:'',name:'Tất cả danh mục'},...values.map(value=>({id:value,name:value}))]);};this.on('change:attributes',update);update();}},
            view:{init(){this.listenTo(this.model,'change:attributes',this.renderData);},onRender(){this.renderData();},async renderData(){
                const attrs=this.model.getAttributes(),generation=(this.generation||0)+1;this.generation=generation;
                this.el.innerHTML='<div class="empty-state">Đang tải dữ liệu đã xuất bản…</div>';
                try{const response=await fetch(`/admin/designer/${pageId}/dynamic?`+new URLSearchParams({source:attrs['data-nt-source']||'news',category:attrs['data-nt-category']||'',count:attrs['data-nt-count']||3,order:attrs['data-nt-order']||'featured'}));if(!response.ok)throw new Error();const html=await response.text();if(this.generation===generation){this.el.innerHTML=html;this.el.classList.toggle('nt-data-list',attrs['data-nt-layout']==='list');this.el.classList.toggle('nt-data-carousel',attrs['data-nt-layout']==='carousel');this.el.querySelectorAll('a').forEach(a=>a.onclick=e=>e.preventDefault());editor.trigger('studio:widget-render',this.model);}}catch{if(this.generation===generation)this.el.textContent='Chưa tải được dữ liệu. Hãy chọn lại nguồn.';}
            }}
        });
        editor.ntPendingMaps=new Set();
        components.addType('nt-map',{
            isComponent:el=>el.getAttribute?.('data-nt-widget')==='map'?{type:'nt-map'}:false,
            model:{defaults:{name:'Bản đồ',droppable:false,editable:false,traits:[{name:'data-nt-map',label:'Địa chỉ / Link Google Maps'}]}},
            view:{
                init(){this.listenTo(this.model,'change:attributes',this.renderMap);},onRender(){this.renderMap();},
                message(text){const note=document.createElement('div');note.className='empty-state';note.textContent=text;this.el.replaceChildren(note);},
                draw(src){const frame=document.createElement('iframe');frame.title='Bản đồ';frame.className='map-frame';frame.src=src;frame.referrerPolicy='strict-origin-when-cross-origin';frame.style.pointerEvents='none';this.el.replaceChildren(frame);},
                renderMap(){
                    const address=(this.model.getAttributes()['data-nt-map']||'').trim(),generation=(this.mapGeneration||0)+1;this.mapGeneration=generation;this.mapController?.abort();
                    if(!address){this.message('Nhập địa chỉ, link Google Maps hoặc mã nhúng ở panel Nội dung.');return;}
                    if(address===this.resolvedValue){this.draw(this.resolvedSrc);return;}
                    this.message('Đang xác định vị trí bản đồ…');
                    const task=(async()=>{
                        await new Promise(resolve=>setTimeout(resolve,200));if(this.mapGeneration!==generation||!this.model.parent())return;
                        const controller=new AbortController();this.mapController=controller;
                        try{
                            const response=await fetch(`/admin/designer/${pageId}/map?`+new URLSearchParams({query:address}),{signal:controller.signal}),result=await response.json();
                            if(this.mapGeneration!==generation||!this.model.parent())return;
                            if(!response.ok||!result.src)throw new Error(result.error||'Chưa xác định được vị trí. Hãy nhập địa chỉ hoặc link Nhúng bản đồ.');
                            this.resolvedValue=result.src;this.resolvedSrc=result.src;
                            if(address!==result.src)this.model.addAttributes({'data-nt-map':result.src});else this.draw(result.src);
                        }catch(error){if(this.mapGeneration===generation&&error.name!=='AbortError')this.message(error.message||'Chưa tải được bản đồ. Hãy thử lại.');}
                    })();
                    editor.ntPendingMaps.add(task);task.finally(()=>editor.ntPendingMaps.delete(task));
                }
            }
        });
        for(const [type,kind,name] of [['nt-listing','listing','Danh sách và bộ lọc'],['nt-detail-extras','detail-extras','Thông tin cơ sở / ứng tuyển'],['nt-brand-links','brand-links','Liên kết thương hiệu']]){
            components.addType(type,{isComponent:el=>el.getAttribute?.('data-nt-widget')===kind?{type}:false,model:{defaults:{name,droppable:false,editable:false,components:[],traits:[]}},view:{onRender(){this.load();},async load(){
                try{const response=await fetch(`/admin/designer/${pageId}/widget?kind=${kind}`);if(!response.ok)throw new Error();const html=await response.text();if(!this.el?.isConnected)return;this.el.innerHTML=html;this.el.querySelectorAll('form').forEach(form=>form.onsubmit=event=>event.preventDefault());this.el.querySelectorAll('input,textarea,select,button').forEach(element=>element.disabled=true);this.el.querySelectorAll('a').forEach(a=>a.onclick=event=>event.preventDefault());editor.trigger('studio:widget-render',this.model);}catch{if(this.el)this.el.textContent='Chưa tải được khối dữ liệu.';}
            }}});
            blocks.add(kind,{label:name,content:`<div data-nt-widget="${kind}"></div>`,category:{id:'advanced',label:'Thành phần nâng cao',open:false},media:icon('data'),onClick:block=>insert(block.get('content'))});
        }
        components.addType('nt-contact',{isComponent:el=>el.getAttribute?.('data-nt-widget')==='contact'?{type:'nt-contact'}:false,model:{defaults:{name:'Biểu mẫu liên hệ',droppable:false,editable:false,traits:[]}},view:{onRender(){this.el.innerHTML='<div class="nt-card"><h3>Gửi lời nhắn đến Nhật Tân Group</h3><p>Họ và tên · Email · Điện thoại</p><p>Nội dung liên hệ</p><p>☐ Đồng ý xử lý thông tin liên hệ</p><span class="button primary">Gửi liên hệ ↗</span><p>Biểu mẫu hoạt động trên website sau khi xuất bản.</p></div>';}}});
        components.addType('nt-icon',{extend:'text',isComponent:el=>el.classList?.contains('nt-icon')?{type:'nt-icon'}:false,model:{defaults:{name:'Icon',traits:[{name:'aria-label',label:'Tên mô tả biểu tượng'}]}}});
        components.addType('nt-language',{isComponent:el=>el.getAttribute?.('data-nt-widget')==='language'?{type:'nt-language'}:false,model:{defaults:{name:'Chuyển ngôn ngữ',droppable:false,editable:false,traits:[]}},view:{async onRender(){try{const response=await fetch(`/admin/designer/${pageId}/language-switch`);this.el.innerHTML=await response.text();this.el.querySelectorAll('a').forEach(a=>a.onclick=e=>e.preventDefault());}catch{this.el.textContent='VI / EN';}}}});
        components.addType('nt-navigation',{isComponent:el=>el.getAttribute?.('data-nt-widget')==='navigation'?{type:'nt-navigation'}:false,model:{defaults:{name:'Menu điều hướng',droppable:false,editable:false,traits:[{type:'select',name:'data-nt-menu',label:'Menu dùng chung',options:[{id:'header',name:'Menu đầu trang'},{id:'footer',name:'Liên kết cuối trang'},{id:'footer-social',name:'Mạng xã hội'}]}]}},view:{init(){this.listenTo(this.model,'change:attributes',this.loadMenu);},onRender(){this.loadMenu();},async loadMenu(){try{const response=await fetch(`/admin/designer/${pageId}/navigation?slot=`+encodeURIComponent(this.model.getAttributes()['data-nt-menu']||'header'));this.el.innerHTML=await response.text();this.el.querySelectorAll('a').forEach(a=>a.onclick=e=>e.preventDefault());}catch{this.el.textContent='Menu đang được cập nhật.';}}}});
        components.addType('video',{model:{defaults:{provider:'',traits:[{name:'src',label:'URL tệp video HTTPS hoặc nội bộ',changeProp:true},{type:'checkbox',name:'controls',label:'Hiện nút điều khiển',changeProp:true},{type:'checkbox',name:'loop',label:'Lặp lại',changeProp:true},{type:'checkbox',name:'muted',label:'Tắt tiếng',changeProp:true}]}}});
        const imageType=components.getType('image');
        components.addType('image',{model:{defaults:{...imageType.model.prototype.defaults,traits:[{name:'alt',label:'Văn bản thay thế'},{name:'title',label:'Chú thích ảnh'}]}},view:{events:{dblclick:'chooseImage'},chooseImage(event){event.preventDefault();openMedia(this.model);}}});
        blocks.add('language-switch',{label:'Chuyển ngôn ngữ',content:'<div data-nt-widget="language"></div>',category:{id:'advanced',label:'Thành phần nâng cao',open:false},media:icon('text'),onClick:block=>insert(block.get('content'))});
        blocks.add('navigation',{label:'Menu điều hướng',content:'<div data-nt-widget="navigation" data-nt-menu="header"></div>',category:{id:'advanced',label:'Thành phần nâng cao',open:false},media:icon('list'),onClick:block=>insert(block.get('content'))});
        for(const [id,label,content,kind] of basic)blocks.add(id,{label,content:localize(content),category:{id:'basic',label:'Thành phần cơ bản',open:true},media:icon(kind),onClick:block=>insert(block.get('content'))});
        for(const [id,label,content,kind] of advanced)blocks.add(id,{label,content:localize(content),category:{id:'advanced',label:'Thành phần nâng cao',open:false},media:icon(kind),onClick:block=>insert(block.get('content'))});
        for(const [id,name] of dataSources)blocks.add('data-'+id,{label:name,content:section('<h2>'+name+'</h2>'+source(id)),category:{id:'data',label:'Dữ liệu từ CMS',open:false},media:icon('data'),onClick:block=>insert(block.get('content'))});
        return {layouts,dataSources,icon,section};
    }
    return {register,layouts,dataSources,icon,section};
})();


