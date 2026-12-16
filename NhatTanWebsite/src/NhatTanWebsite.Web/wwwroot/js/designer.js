'use strict';
(()=>{
    const $=selector=>document.querySelector(selector),$$=selector=>[...document.querySelectorAll(selector)];
    const pageId=document.body.dataset.pageId,language=document.body.dataset.language;
    const csrf=$('#designer-csrf input[name=__RequestVerificationToken]').value;
    let editor,data,version=0,fingerprint='',ready=false,dirty=false,changes=0,saveTask=null,saveTimer=null,toastTimer;
    let mediaTarget=null,assetCallback=null,selectedAsset=null,mediaPage=1,mediaTotal=0,libraryTab='blocks',inspectorTab='content';
    let globalVersion=0,globalId=null,globalHash='',categoryState=null,colorAnchor=null,colorPositionTask=null,watchedPicker=null,colorStyleObserver=null;
    const preparingComponents=new Set();
    const notice=(message,error=false)=>{const toast=$('#studio-toast');toast.textContent=message;toast.classList.toggle('error',error);toast.hidden=false;clearTimeout(toastTimer);toastTimer=setTimeout(()=>toast.hidden=true,error?10000:4000);};
    const status=message=>$('#save-status').textContent=message;
    const delay=(fn,ms)=>{let timer;return(...args)=>{clearTimeout(timer);timer=setTimeout(()=>fn(...args),ms);};};
    async function request(url,options={}){
        const response=await fetch(url,{credentials:'same-origin',...options,headers:{'RequestVerificationToken':csrf,'X-Requested-With':'XMLHttpRequest',...options.headers}});
        const type=response.headers.get('content-type')||'';
        const result=type.includes('application/json')?await response.json():{error:await response.text()};
        if(response.status===401||response.redirected&&response.url.includes('/admin/account/login'))throw new Error('Phiên đăng nhập đã hết. Hãy đăng nhập lại CMS rồi thử lưu.');
        if(!response.ok)throw new Error(type.includes('application/json')?result.error||'Không thể hoàn tất thao tác.':response.status===403?'Bạn chưa có quyền thực hiện thao tác này.':'Yêu cầu chưa được chấp nhận. Hãy tải lại trang và thử lại.');
        if(!type.includes('application/json'))throw new Error('Chưa nhận được phản hồi hợp lệ. Hãy kiểm tra phiên đăng nhập.');
        return result;
    }
    const post=(url,body)=>request(url,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});
    function markDirty(){
        if(!ready)return;dirty=true;changes++;status('Có thay đổi · đang chờ lưu');clearTimeout(saveTimer);
        saveTimer=setTimeout(()=>save().catch(error=>{status('Chưa lưu được · hãy thử lưu lại');notice(error.message,true);}),1800);
        updateEmpty();
    }
    function updateEmpty(){if(editor)$('#canvas-help').hidden=editor.getWrapper().components().length>0;}
    async function save(force=false){
        if(!ready)throw new Error('Thiết kế đang tải. Vui lòng đợi một chút.');
        while(preparingComponents.size||editor.ntPendingMaps?.size){status('Đang hoàn tất bố cục và vị trí bản đồ…');await Promise.all([...preparingComponents,...editor.ntPendingMaps||[]]);}
        clearTimeout(saveTimer);
        if(saveTask){await saveTask;if(dirty||force)return save(force);return {version,fingerprint};}
        if(!dirty&&!force)return{version,fingerprint};
        const atChange=changes;status('Đang lưu bản nháp…');$('#save-button').disabled=true;
        const body={version,title:$('#page-title').value,slug:$('#page-slug').value,page:{formatVersion:1,projectJson:JSON.stringify(editor.getProjectData()),html:editor.getHtml(),css:editor.getCss({avoidProtected:true})||'',showPageHeading:$('#show-page-heading').checked,showFeaturedImage:$('#show-featured-image').checked,useSiteLayout:$('#use-site-layout')?.checked??data.useSiteLayout!==false}};
        saveTask=post(`/admin/designer/${pageId}/save`,body);
        try{
            const result=await saveTask;version=result.version;fingerprint=result.fingerprint;dirty=changes!==atChange;
            status(dirty?'Có thay đổi mới · đang chờ lưu':'Đã lưu lúc '+new Date(result.savedAt).toLocaleTimeString('vi-VN',{hour:'2-digit',minute:'2-digit'}));
            if(dirty){clearTimeout(saveTimer);saveTimer=setTimeout(()=>save().catch(error=>notice(error.message,true)),1800);}
            return result;
        }catch(error){status('Chưa lưu được · hãy kiểm tra thông báo');throw error;}finally{saveTask=null;$('#save-button').disabled=false;}
    }
    function showInspector(tab){
        inspectorTab=tab;$$('[data-inspector]').forEach(button=>button.setAttribute('aria-selected',String(button.dataset.inspector===tab)));
        $$('[data-inspector-panel]').forEach(panel=>panel.classList.toggle('active',panel.dataset.inspectorPanel===tab));
        if(tab==='style'||tab==='advanced'){
            $(tab==='style'?'#style-host':'#advanced-host').append($('#styles'));
            editor?.StyleManager.getSectors().forEach(sector=>sector.set('visible',tab==='advanced'?['dimension','spacing','layout'].includes(sector.getId()):!['dimension','spacing','layout'].includes(sector.getId())));
        }
    }
    function selectComponent(component){
        const selected=component&&component!==editor.getWrapper();$('#selection-empty').hidden=!!selected;$('#content-fields').hidden=!selected;
        const placementControls=$('#placement-controls');if(placementControls)placementControls.hidden=!selected;
        $('#selected-name').textContent=selected?(component.getName()||'Thành phần'):'Chọn một thành phần';
        ['move-up','move-down','duplicate-component','hide-component','delete-component'].forEach(id=>$('#'+id).disabled=!selected);
        if(!selected)return;
        syncPlacement();
        syncGradient();
        $('#component-name').value=component.get('name')||'';
        const image=component.is('image');$('#image-fields').hidden=!image;
        if(image){const attributes=component.getAttributes();$('#selected-image').src=component.get('src')||attributes.src||'';$('#image-alt').value=attributes.alt||component.get('alt')||'';const style=component.getStyle();$('#image-ratio').value=style['aspect-ratio']||'auto';$('#image-fit').value=style['object-fit']||'cover';$('#image-position').value=style['object-position']||'center';}
        const text=component.is('text')||component.is('nt-heading')||component.is('nt-icon')||component.is('link')||component.get('tagName')==='p';
        $('#text-field').hidden=!text;if(text)$('#component-text').value=component.getEl()?.textContent||'';
        const classes=component.getClasses();$$('[data-hide-device]').forEach(input=>input.checked=classes.includes('nt-hide-'+input.dataset.hideDevice));
        $('#component-effect').value=['fade','slide','zoom'].find(effect=>classes.includes('nt-effect-'+effect))||'';
    }
    function syncPlacement(){
        if(!$('#placement-mode'))return;
        const component=editor.getSelected();if(!component||component===editor.getWrapper())return;
        const free=component.getClasses().includes('nt-free-position'),style=component.getStyle(),computed=getComputedStyle(component.getEl());
        $('#placement-mode').value=free?'free':'flow';$('#free-placement-fields').hidden=!free;
        for(const[id,property]of[['placement-x','left'],['placement-y','top'],['placement-z','z-index']]){const input=$('#'+id);if(document.activeElement!==input)input.value=Math.round(parseFloat(style[property]??computed.getPropertyValue(property))||0);}
        const stacked=component.getClasses().includes('nt-free-mobile-stack');$('#placement-responsive').checked=stacked;
        const small=editor.Canvas.getWindow().innerWidth<=768&&stacked;
        $('#placement-hint').textContent=small?'Đang tự xếp dọc. Chọn Desktop hoặc tắt tự xếp để kéo và đổi kích thước tự do.':'Giữ ✥ để di chuyển; kéo tay nắm ở góc/cạnh để đổi kích thước.';
        $('#placement-x').disabled=small;$('#placement-y').disabled=small;
    }
    function setPlacement(free,component=editor.getSelected(),snapshot=null,quiet=false){
        if(!component||component===editor.getWrapper())return;
        if(free&&!component.getClasses().includes('nt-free-position')){
            const element=component.getEl(),rect=snapshot?.rect||element?.getBoundingClientRect();if(!rect)return;
            let parent=component.parent(),parentRect=snapshot?.parentRect||parent.getEl().getBoundingClientRect(),left,top;
            if(parent===editor.getWrapper()){
                const stage=parent.components().add({type:'nt-container',name:'Vùng thiết kế tự do',classes:['nt-free-stage'],style:{'min-height':Math.ceil(rect.height)+'px',position:'relative'}},{at:component.index()});
                component.move(stage);parent=stage;left=0;top=0;
            }else{
                const computed=snapshot?.parentStyle||getComputedStyle(parent.getEl()),contentBox=computed.boxSizing!=='border-box';
                const height=parentRect.height-(contentBox?['paddingTop','paddingBottom','borderTopWidth','borderBottomWidth'].reduce((sum,key)=>sum+(parseFloat(computed[key])||0),0):0);
                left=rect.left-parentRect.left-(parseFloat(computed.borderLeftWidth)||0)+parent.getEl().scrollLeft;
                top=rect.top-parentRect.top-(parseFloat(computed.borderTopWidth)||0)+parent.getEl().scrollTop;
                parent.addClass('nt-free-stage');parent.addStyle({'min-height':Math.ceil(Math.max(height,parseFloat(parent.getStyle()['min-height'])||0))+'px'});
                if(computed.position==='static')parent.addStyle({position:'relative'});
            }
            component.addClass(['nt-free-position','nt-free-mobile-stack']);component.setDragMode('absolute');
            component.addStyle({position:'absolute',left:Math.round(left)+'px',top:Math.round(top)+'px',width:Math.ceil(rect.width)+'px',margin:'0','z-index':'1'});
            if(snapshot?.container)component.addStyle({height:Math.ceil(rect.height)+'px'});
        }else if(free){
            component.setDragMode('absolute');
        }else if(!free){
            component.removeClass(['nt-free-position','nt-free-mobile-stack']);component.setDragMode('');
            const properties=['position','left','top','right','bottom','z-index','width','height','margin'];
            editor.Css.getRules('#'+CSS.escape(component.getId())).forEach(rule=>{const style={...rule.getStyle()};properties.forEach(property=>delete style[property]);rule.setStyle(style);});
            properties.forEach(property=>component.removeStyle(property));
        }
        if(!quiet){syncPlacement();editor.refresh();markDirty();}
    }
    function placementLayer(front){
        const component=editor.getSelected();if(!component?.getClasses().includes('nt-free-position'))return;
        const siblings=component.parent().components().filter(other=>other!==component),layers=siblings.map(other=>Math.max(0,Math.min(100,parseInt(other.getStyle()['z-index'])||0)));
        let value=front?Math.max(0,...layers)+1:Math.min(1,...layers)-1;
        if(value>100||value<0){
            const sorted=siblings.sort((a,b)=>(parseInt(a.getStyle()['z-index'])||0)-(parseInt(b.getStyle()['z-index'])||0));
            sorted.forEach((other,index)=>other.addStyle({'z-index':String(front?Math.min(98,index):Math.min(100,index+1))}));value=front?100:0;
        }
        component.addStyle({'z-index':String(value)});syncPlacement();markDirty();
    }
    function prepareNewComponent(component){
        if(!component||component.is('textnode'))return;
        const task=(async()=>{
            await new Promise(resolve=>requestAnimationFrame(resolve));
            if(!ready||!component.parent()||!component.getEl())return;
            const source=component.getEl(),pictures=[...source.querySelectorAll('img')];if(source.tagName==='IMG')pictures.push(source);
            if(pictures.length)await Promise.race([Promise.allSettled(pictures.map(image=>image.decode())),new Promise(resolve=>setTimeout(resolve,700))]);
            if(!component.parent()||!component.getEl())return;
            pictures.forEach(image=>{const model=component.is('image')&&component.getEl()===image?component:component.find('img').find(candidate=>candidate.getEl()===image);const box=image.getBoundingClientRect();if(model&&(box.width<1||box.height<1))model.addStyle({width:Math.min(320,model.parent().getEl().clientWidth||320)+'px',height:image.naturalWidth?'auto':'180px'});});
            const snapshots=[];
            function capture(model){
                if(model.is('textnode')||!model.getEl()||!model.parent())return;
                const element=model.getEl(),parent=model.parent().getEl(),style=getComputedStyle(parent),tag=element.tagName;
                const atomic=model.is('text')||model.is('nt-heading')||model.is('link')||model.is('nt-icon')||model.is('nt-dynamic')||model.is('nt-contact')||model.is('nt-map')||model.is('nt-navigation')||model.is('nt-language')||model.is('nt-listing')||model.is('nt-detail-extras')||/^(P|H[1-6]|A|SPAN|STRONG|EM|B|I|BLOCKQUOTE|FIGCAPTION|TABLE|UL|OL|DETAILS|VIDEO|SVG|IFRAME)$/.test(tag)||element.classList.contains('nt-tabs')||element.classList.contains('nt-slideshow');
                const parentStyle=Object.fromEntries(['boxSizing','position','paddingTop','paddingBottom','borderTopWidth','borderBottomWidth','borderLeftWidth'].map(key=>[key,style[key]]));
                snapshots.push({model,rect:element.getBoundingClientRect(),parentRect:parent.getBoundingClientRect(),parentStyle,container:!atomic&&model.components().length>0});
                if(!atomic)model.components().forEach(capture);
            }
            capture(component);
            snapshots.reverse().forEach(snapshot=>setPlacement(true,snapshot.model,snapshot,true));
            fitFreeStages(component);syncPlacement();editor.refresh();markDirty();
            const element=component.getEl(),images=[...element.querySelectorAll('img')];if(element.tagName==='IMG')images.push(element);
            images.forEach(image=>image.addEventListener('load',()=>{if(component.parent())fitFreeStages(component);}));
        })();
        preparingComponents.add(task);task.then(()=>preparingComponents.delete(task),error=>{preparingComponents.delete(task);notice('Chưa hoàn tất bố cục: '+error.message,true);});
    }
    function fitFreeStages(component=editor.getSelected()){
        let parent=component?.parent();
        while(parent&&parent!==editor.getWrapper()){
            if(parent.getClasses().includes('nt-free-stage')){
                const element=parent.getEl(),rect=element.getBoundingClientRect(),computed=getComputedStyle(element);
                let bottom=rect.height;
                parent.components().forEach(child=>{const childEl=child.getEl();if(childEl&&child.getClasses().includes('nt-free-position')&&getComputedStyle(childEl).position==='absolute')bottom=Math.max(bottom,childEl.getBoundingClientRect().bottom-rect.top+(parseFloat(computed.borderBottomWidth)||0));});
                if(bottom>rect.height+1){const extra=computed.boxSizing==='border-box'?0:['paddingTop','paddingBottom','borderTopWidth','borderBottomWidth'].reduce((sum,key)=>sum+(parseFloat(computed[key])||0),0);parent.addStyle({'min-height':Math.ceil(bottom-extra)+'px'});}
            }
            parent=parent.parent();
        }
    }
    function enableResize(component){
        if(component.is('wrapper')||component.is('textnode'))return;
        component.set('resizable',{tl:true,tc:true,tr:true,cl:true,cr:true,bl:true,bc:true,br:true,minDim:20,maxDim:10000,step:1,ratioDefault:false,keepAutoHeight:false,keepAutoWidth:false},{silent:true});
    }
    function replaceCardPlaceholders(){
        editor.getWrapper().find('img').forEach(component=>{
            const attributes=component.getAttributes(),src=component.get('src')||attributes.src,alt=attributes.alt||component.get('alt');
            if(src==='/images/nhat-tan-logo.png'&&['Chọn hình ảnh từ thư viện','Chọn hình ảnh'].includes(alt)&&component.getEl()?.closest('.nt-card')){
                component.set('src','/images/designer-placeholder.svg');component.addAttributes({src:'/images/designer-placeholder.svg'});
            }
        });
    }
    function positionColorPicker(){
        colorPositionTask=null;
        const popup=document.querySelector('.sp-container:not(.sp-hidden)');if(!popup||!colorAnchor)return;
        if(watchedPicker!==popup){colorStyleObserver?.disconnect();watchedPicker=popup;colorStyleObserver=new MutationObserver(queueColorPicker);colorStyleObserver.observe(popup,{attributes:true,attributeFilter:['style']});}
        if(!colorAnchor.isConnected){colorAnchor=null;return;}
        const anchor=colorAnchor.getBoundingClientRect(),panel=colorAnchor.closest('.panel-content')?.getBoundingClientRect();
        if(panel&&(anchor.bottom<panel.top||anchor.top>panel.bottom)){editor.$(colorAnchor).spectrum('hide');return;}
        const box=popup.getBoundingClientRect(),gap=8;
        const left=Math.max(gap,Math.min(anchor.left,innerWidth-box.width-gap));
        const below=anchor.bottom+gap,top=below+box.height<=innerHeight-gap?below:Math.max(gap,anchor.top-box.height-gap);
        const leftValue=Math.round(left)+'px',topValue=Math.round(Math.min(top,Math.max(gap,innerHeight-box.height-gap)))+'px';
        if(popup.style.left!==leftValue)popup.style.left=leftValue;if(popup.style.top!==topValue)popup.style.top=topValue;
    }
    function queueColorPicker(){if(colorAnchor&&!colorPositionTask)colorPositionTask=requestAnimationFrame(positionColorPicker);}
    function setupColorPicker(){
        document.addEventListener('click',event=>{const anchor=event.target.closest('.gjs-field-color-picker');if(anchor){colorAnchor=anchor;queueColorPicker();}},true);
        document.addEventListener('scroll',queueColorPicker,true);window.addEventListener('resize',queueColorPicker);
        $$('.panel-content').forEach(panel=>panel.addEventListener('scroll',queueColorPicker,{passive:true}));
        const observer=new MutationObserver(queueColorPicker);observer.observe(document.body,{subtree:true,childList:true,attributes:true,attributeFilter:['class']});
        window.addEventListener('pagehide',()=>{observer.disconnect();colorStyleObserver?.disconnect();},{once:true});
    }
    function gradientValue(){
        const first=$('#gradient-start').value,last=$('#gradient-end').value,angle=Math.max(0,Math.min(360,Number($('#gradient-angle').value)||0));
        return $('#gradient-type').value==='radial'?`radial-gradient(circle, ${first}, ${last})`:`linear-gradient(${angle}deg, ${first}, ${last})`;
    }
    function gradientPreview(){
        if(!$('#gradient-preview'))return;
        $('#gradient-preview').style.backgroundImage=gradientValue();$('#gradient-angle').disabled=$('#gradient-type').value==='radial';
    }
    function syncGradient(){
        if(!$('#gradient-controls'))return;
        const component=editor.getSelected(),value=component?.getStyle()['background-image']||'';
        if(/^(linear|radial)-gradient\(/i.test(value)){
            const colors=value.match(/#[0-9a-f]{6}|rgba?\([^)]*\)/gi)||[],context=document.createElement('canvas').getContext('2d');
            if(colors.length>=2){context.fillStyle=colors[0];$('#gradient-start').value=context.fillStyle;context.fillStyle=colors[1];$('#gradient-end').value=context.fillStyle;}
            $('#gradient-type').value=value.startsWith('radial')?'radial':'linear';$('#gradient-angle').value=Number(value.match(/([\d.]+)deg/)?.[1]||135);
        }
        gradientPreview();
    }
    function applyGradient(){
        const component=editor.getSelected();if(!component||component===editor.getWrapper()){notice('Chọn thành phần muốn đổi nền trước.');return;}
        component.addStyle({'background-image':gradientValue()});markDirty();
    }
    function setupGradients(){
        if(!$('#gradient-controls'))return;
        const presets=[['Đỏ Nhật Tân – Vàng','#b91c1c','#c4a574'],['Kem dịu','#f7f5f0','#d9c7a7'],['Biển xanh','#0f4c81','#70d6d0'],['Xanh lá','#14532d','#a3e635'],['Tím hồng','#7c3aed','#fb7185'],['Đen – Vàng','#171717','#c4a574']];
        presets.forEach(([name,first,last])=>{const button=document.createElement('button');button.type='button';button.title=name;button.setAttribute('aria-label',name);button.style.backgroundImage=`linear-gradient(135deg,${first},${last})`;button.onclick=()=>{$('#gradient-start').value=first;$('#gradient-end').value=last;gradientPreview();applyGradient();};$('#gradient-presets').append(button);});
        ['gradient-type','gradient-start','gradient-end','gradient-angle'].forEach(id=>$('#'+id).addEventListener('input',gradientPreview));
        $('#apply-gradient').onclick=applyGradient;$('#remove-gradient').onclick=()=>{const component=editor.getSelected();if(component&&component!==editor.getWrapper()){component.removeStyle('background-image');markDirty();}};gradientPreview();
    }
    function insert(content,css=''){
        let parent=editor.getSelected(),position;
        if(parent&&parent!==editor.getWrapper()&&!parent.get('droppable')){position=parent.index()+1;parent=parent.parent();}
        parent=parent||editor.getWrapper();
        const added=parent.append(content,position!==undefined?{at:position}:{});
        if(css)editor.addStyle(css);if(added[0]){editor.select(added[0]);added[0].getEl()?.scrollIntoView({block:'center'});}
        added.forEach(prepareNewComponent);markDirty();return added;
    }
    function cloneHtml(html,css=''){
        const document=new DOMParser().parseFromString(html,'text/html');
        document.querySelectorAll('a[href^="/vi/"]').forEach(link=>link.setAttribute('href','/'+language+link.getAttribute('href').slice(3)));
        const remap=new Map();document.querySelectorAll('[id]').forEach(element=>{const old=element.id,next='nt-'+crypto.randomUUID().replaceAll('-','').slice(0,12);remap.set(old,next);element.id=next;});
        for(const[old,next]of remap){const escaped=old.replace(/[.*+?^${}()|[\]\\]/g,'\\$&');css=css.replace(new RegExp('#'+escaped+'(?![a-zA-Z0-9_-])','g'),'#'+next);document.querySelectorAll(`[href="#${CSS.escape(old)}"]`).forEach(link=>link.setAttribute('href','#'+next));}
        return{html:document.body.innerHTML,css};
    }
    function renderLayouts(){
        const host=$('#layout-templates');host.replaceChildren();
        window.NhatTanDesignLibrary.layouts.forEach((layout,index)=>{
            const card=document.createElement('button');card.type='button';card.className='template-card';card.dataset.template=layout.id;card.dataset.search=layout.name.toLowerCase();
            const thumb=document.createElement('div');thumb.className='template-thumbnail';thumb.innerHTML=index%3===0?'<b>NT</b>':'<span></span><span></span><span></span>';
            const title=document.createElement('strong');title.textContent=layout.name;card.append(thumb,title);
            card.onclick=()=>{const cloned=cloneHtml(layout.html);insert(cloned.html);notice('Đã chèn mẫu '+layout.name);};host.append(card);
        });
    }
    async function loadTemplates(){
        const host=$('#saved-templates');host.replaceChildren();
        try{const templates=await request('/admin/designer/templates?language='+language);if(!templates.length){host.textContent='Chưa có mẫu đã lưu.';return;}
            templates.forEach(template=>{const button=document.createElement('button');button.className='template-card';button.type='button';const label=document.createElement('strong');label.textContent=template.name;button.append(label);button.onclick=async()=>{try{const result=await request('/admin/designer/templates/'+template.id);if(!result.page)throw new Error('Mẫu này chưa có thiết kế.');const cloned=cloneHtml(result.page.html,result.page.css);if(result.page.useSiteLayout===false){data.useSiteLayout=false;if($('#use-site-layout'))$('#use-site-layout').checked=false;addChrome();}insert(cloned.html,cloned.css);notice('Đã chèn mẫu '+template.name);}catch(error){notice(error.message,true);}};host.append(button);});
        }catch{host.textContent='Mẫu đã lưu cần quyền xem thư viện mẫu.';}
    }
    async function loadMedia(modal=true){
        const query=new URLSearchParams({q:modal?$('#media-search').value:'',folder:modal?$('#media-folder').value:'',page:modal?mediaPage:1});
        const result=await request(`/admin/designer/${pageId}/media?`+query);if(modal){mediaTotal=result.total;$('#media-grid').replaceChildren();
            const current=$('#media-folder').value;$('#media-folder').replaceChildren(new Option('Tất cả thư mục',''),...result.folders.map(folder=>new Option(folder,folder)));$('#media-folder').value=current;
            result.assets.forEach(asset=>{const tile=mediaTile(asset);tile.onclick=()=>{selectedAsset=asset;$$('#media-grid .media-tile').forEach(item=>item.classList.toggle('active',item===tile));$('#asset-alt').value=asset.alt||'';};tile.ondblclick=()=>{selectedAsset=asset;$('#asset-alt').value=asset.alt||'';useAsset();};$('#media-grid').append(tile);});
            $('#media-count').textContent=`${result.total} ảnh · Trang ${mediaPage}`;$('#media-prev').disabled=mediaPage<=1;$('#media-next').disabled=mediaPage*36>=mediaTotal;
            if(!result.assets.length)$('#media-grid').textContent='Chưa có ảnh phù hợp. Bạn có thể tải ảnh lên thư viện.';
        }else{
            const host=$('#media-blocks');host.replaceChildren();result.assets.forEach(asset=>{const tile=mediaTile(asset);tile.onclick=()=>{if(editor.getSelected()?.is('image')){setImage(editor.getSelected(),asset,asset.alt);notice('Đã thay hình ảnh.');}else insert({type:'image',src:asset.src,attributes:{src:asset.src,alt:asset.alt||''}});};
                tile.addEventListener('mousedown',event=>{if(event.button!==0)return;let block=editor.BlockManager.get('media-'+asset.id);if(!block)block=editor.BlockManager.add('media-'+asset.id,{label:asset.name,content:{type:'image',src:asset.src,attributes:{src:asset.src,alt:asset.alt||''}},category:'Ảnh thư viện'});editor.BlockManager.startDrag(block,event);});host.append(tile);});
        }
    }
    function mediaTile(asset){const tile=document.createElement('button');tile.type='button';tile.className='media-tile';tile.dataset.assetId=asset.id;const image=document.createElement('img');image.src=asset.thumb;image.alt=asset.alt||asset.name;image.loading='lazy';const label=document.createElement('span');label.textContent=asset.name;tile.append(image,label);return tile;}
    function setImage(component,asset,alt){component.set('src',asset.src);component.addAttributes({src:asset.src,alt:alt||''});component.set('alt',alt||'');selectComponent(component);markDirty();}
    function openMedia(component=null,callback=null){mediaTarget=component;assetCallback=callback;selectedAsset=null;mediaPage=1;$('#asset-alt').value=component?.getAttributes()?.alt||'';$('#media-modal').showModal();loadMedia().catch(error=>notice(error.message,true));}
    function useAsset(){if(!selectedAsset){notice('Hãy chọn một hình ảnh.');return;}const alt=$('#asset-alt').value;
        if(assetCallback)assetCallback({...selectedAsset,alt});else if(mediaTarget)setImage(mediaTarget,selectedAsset,alt);else insert({type:'image',src:selectedAsset.src,attributes:{src:selectedAsset.src,alt}});
        $('#media-modal').close();markDirty();
    }
    function addChrome(){
        const doc=editor.Canvas.getDocument();if(!doc)return;
        doc.body.classList.add('signature-site','signature-'+data.module);
        for(const[position,html]of[['header',data.header],['footer',data.footer]]){
            if(!html||doc.querySelector('[data-studio-chrome='+position+']'))continue;
            const wrapper=doc.createElement('div');wrapper.dataset.studioChrome=position;wrapper.className='nt-designer-chrome';wrapper.innerHTML=html;
            wrapper.querySelectorAll('a,button,input').forEach(element=>element.tabIndex=-1);
            position==='header'?doc.body.prepend(wrapper):doc.body.append(wrapper);
        }
        doc.querySelectorAll('[data-studio-site-layout]').forEach(element=>element.hidden=!($('#use-site-layout')?.checked??data.useSiteLayout!==false));
        const heading=doc.querySelector('[data-studio-chrome=header] .page-heading'),featured=doc.querySelector('[data-studio-chrome=header] .nt-featured-image');
        if(heading)heading.hidden=!$('#show-page-heading').checked;if(featured)featured.hidden=!$('#show-featured-image').checked;
        doc.addEventListener('click',event=>{if(event.target.closest('a'))event.preventDefault();});
    }
    async function preview(){
        const target=window.open('about:blank','_blank');if(target)target.opener=null;
        try{const result=await save(true);const url=result.previewUrl||`/admin/designer/preview/${pageId}?version=${version}`;if(target)target.location=url;else window.location=url;}catch(error){target?.close();notice(error.message,true);}
    }
    async function openGlobal(){
        try{const result=await request('/admin/designer/global?language='+language);globalVersion=result.version;globalId=result.id;globalHash='';const form=$('#global-modal');Object.entries(result.design).forEach(([key,value])=>{const input=form.querySelector('[name='+key+']');if(input)input.value=value;});$$('#global-modal [data-heading-index]').forEach(input=>input.value=result.design.headingSizes[Number(input.dataset.headingIndex)]);$('#publish-global').hidden=!result.canPublish;form.showModal();}catch(error){notice(error.message,true);}
    }
    async function saveGlobal(publish=false){
        const design={};$$('#global-modal [name]').forEach(input=>design[input.name]=input.type==='number'?Number(input.value):input.value);design.headingSizes=$$('#global-modal [data-heading-index]').map(input=>Number(input.value));
        const result=await post('/admin/designer/global?'+new URLSearchParams({language,version:globalVersion}),design);globalVersion=result.version;globalId=result.id;globalHash=result.fingerprint;
        if(publish){if(!window.confirm('Áp dụng màu sắc và kiểu chữ cho toàn bộ website '+language.toUpperCase()+'?'))return;await post(`/admin/designer/global/${globalId}/apply`,{version:globalVersion,fingerprint:globalHash});globalVersion++;$('#global-modal').close();notice('Đã áp dụng thiết kế toàn website.');const frameDoc=editor.Canvas.getDocument();frameDoc.querySelectorAll('link[href*="/design/global/"]').forEach(link=>link.href='/design/global/'+language+'.css?v='+Date.now());}
        else{let style=editor.Canvas.getDocument().getElementById('nt-global-preview');if(!style){style=editor.Canvas.getDocument().createElement('style');style.id='nt-global-preview';editor.Canvas.getDocument().head.append(style);}style.textContent=result.css;notice('Đã lưu nháp thiết kế toàn website.');}
    }
    async function history(){
        try{const rows=await request(`/admin/designer/${pageId}/history`),host=$('#history-list');host.replaceChildren();rows.forEach(row=>{const item=document.createElement('div');item.className='history-row';const label=document.createElement('div'),title=document.createElement('strong'),date=document.createElement('span');title.textContent=row.title;date.textContent=new Date(row.createdAt).toLocaleString('vi-VN')+' · '+row.actor;label.append(title,date);const button=document.createElement('button');button.className='studio-button';button.textContent='Khôi phục';button.onclick=async()=>{if(!window.confirm('Khôi phục phiên bản này vào bản nháp?'))return;try{await save();await post(`/admin/designer/${pageId}/restore/${row.id}`,{version});dirty=false;location.reload();}catch(error){notice(error.message,true);}};item.append(label,button);host.append(item);});$('#history-modal').showModal();}catch(error){notice(error.message,true);}
    }
    async function boot(){
        data=await request(`/admin/designer/${pageId}/data`);version=data.version;$('#page-title').value=data.title;$('#page-slug').value=data.slug;
        $('#show-page-heading').checked=data.showPageHeading;$('#show-featured-image').checked=data.showFeaturedImage;if($('#use-site-layout'))$('#use-site-layout').checked=data.useSiteLayout!==false;
        $('#save-template').disabled=!data.canSaveTemplate;$('#global-design').disabled=!data.canGlobal;$('#upload-button').disabled=!data.canUpload;
        const sectors=[
            {id:'typography',name:'Kiểu chữ',open:true,properties:[{property:'font-family',type:'select',options:[{id:'"Be Vietnam Pro",Arial,sans-serif',label:'Be Vietnam Pro'},{id:'Arial,sans-serif',label:'Arial'},{id:'"Noto Serif",Georgia,serif',label:'Noto Serif'},{id:'Georgia,serif',label:'Georgia'},{id:'Tahoma,sans-serif',label:'Tahoma'}]},'font-size','font-weight','font-style','color','line-height','letter-spacing','text-align','text-decoration','text-transform']},
            {id:'background',name:'Màu sắc & hình nền',open:true,properties:['background-color','background-image','background-size','background-position','background-repeat']},
            {id:'border',name:'Đường viền & bóng',open:false,properties:['border','border-radius','box-shadow','opacity']},
            {id:'layout',name:'Bố cục & căn chỉnh',open:true,properties:['display','flex-direction','flex-wrap','justify-content','align-items','gap','grid-template-columns']},
            {id:'dimension',name:'Kích thước',open:true,properties:['width','min-width','max-width','height','min-height','max-height']},
            {id:'spacing',name:'Margin & Padding',open:true,properties:['margin','padding']}
        ];
        const config={container:'#grapes-editor',height:'100%',width:'auto',fromElement:false,storageManager:false,telemetry:false,noticeOnUnload:false,allowScripts:false,avoidInlineStyle:true,cssIcons:'',panels:{defaults:[]},
            colorPicker:{appendTo:'body',showInput:true,preferredFormat:'hex',palette:[['#b91c1c','#c4a574','#171717','#ffffff','#f7f5f0'],['#0f4c81','#14532d','#7c3aed','#fb7185','#70d6d0']]},
            canvas:{styles:['/lib/bootstrap/bootstrap.min.css','https://fonts.googleapis.com/css2?family=Be+Vietnam+Pro:wght@300;400;500;600;700&display=swap','/css/website.css','/css/visual-page.css','/design/global/'+language+'.css','/css/signature-fonts.css','/css/signature.css','/css/hospitality-about.css','/css/hospitality-home.css','/css/hospitality-header.css'],scripts:['/js/visual-page.js','/js/website.js']},
            canvasCss:'body{background:#fff!important}.nt-hidden{display:block!important;opacity:.25;outline:1px dashed #b91c1c}.nt-designer-chrome{pointer-events:none;user-select:none}.nt-designer-chrome .preview-notice{display:none} [data-nt-source]:empty,[data-nt-widget]:empty{min-height:100px;border:1px dashed #c4a574}',
            blockManager:{appendTo:'#blocks'},layerManager:{appendTo:'#layers',showWrapper:false},traitManager:{appendTo:'#traits'},styleManager:{appendTo:'#styles',sectors},
            selectorManager:{componentFirst:true},deviceManager:{devices:[{name:'Desktop',width:''},{name:'Tablet',width:'768px',widthMedia:'1024px'},{name:'Mobile',width:'390px',widthMedia:'768px'}]},
            parser:{optionsHtml:{allowScripts:false,allowUnsafeAttr:false,allowUnsafeAttrValue:false}},assetManager:{custom:true,upload:false,autoAdd:false,embedAsBase64:false},
            i18n:{locale:'vi',localeFallback:'en',messages:{vi:{assetManager:{addButton:'Chọn ảnh',modalTitle:'Thư viện hình ảnh'},traitManager:{empty:'Chọn thành phần để chỉnh nội dung.'},styleManager:{empty:'Chọn thành phần để chỉnh kiểu dáng.'},domComponents:{names:{'':'Thành phần',wrapper:'Trang',text:'Văn bản',image:'Hình ảnh',video:'Video',link:'Liên kết'}}}}},
            plugins:[instance=>{instance.on('component:create',enableResize);return window.NhatTanDesignLibrary.register(instance,{pageId,openMedia,insert,categories:data.categories,language});}]
        };
        const project=JSON.parse(data.projectJson||'{}');if(project.pages?.length)config.projectData=project;else{config.components=data.html;config.style=data.css;}
        editor=grapesjs.init(config);window.ntEditor=editor;
        editor.on('load',()=>{replaceCardPlaceholders();ready=true;fingerprint='';editor.UndoManager.clear();editor.clearDirtyCount();status('Sẵn sàng thiết kế · '+language.toUpperCase());addChrome();updateEmpty();selectComponent(null);showInspector('content');});
        editor.on('load',()=>{const frame=editor.Canvas.getFrameEl();if(frame){const observer=new ResizeObserver(syncPlacement);observer.observe(frame);window.addEventListener('pagehide',()=>observer.disconnect(),{once:true});}});
        editor.on('canvas:frame:load',()=>setTimeout(addChrome,100));
        editor.on('component:selected',selectComponent);editor.on('component:deselected',()=>{if(!editor.getSelected())selectComponent(null);});editor.on('update',markDirty);
        editor.on('component:drag:end component:resize:end component:styleUpdate device:select canvas:refresh undo redo',syncPlacement);
        editor.on('component:drag:end component:resize:end',()=>fitFreeStages());
        editor.on('studio:widget-render',component=>{fitFreeStages(component);editor.refresh();});
        editor.on('block:drag:stop',prepareNewComponent);
        editor.on('asset:custom',props=>{if(!props.open)return;openMedia(editor.getSelected(),asset=>{const model=editor.AssetManager.add({src:asset.src,name:asset.name});props.select(model,true);props.close();});});
        if(window.BroadcastChannel){const channel=new BroadcastChannel('nt-designer-'+pageId);channel.onmessage=event=>{const message=event.data;if(message?.type==='published'&&message.previousVersion===version&&message.fingerprint===fingerprint){version=message.version;status(dirty?'Có thay đổi mới · đang chờ lưu':'Bản đã xem trước đã được xuất bản');}};window.addEventListener('pagehide',()=>channel.close(),{once:true});}
        renderLayouts();loadTemplates();setupColorPicker();setupGradients();
        if(innerWidth<1000)document.body.classList.add('right-collapsed');
        if(innerWidth<700)document.body.classList.add('left-collapsed');
        $('#save-button').onclick=()=>save(true).then(()=>notice('Đã lưu bản nháp.')).catch(error=>notice(error.message,true));$('#preview-button').onclick=preview;
        $('#publish-button')?.addEventListener('click',async()=>{try{await save(true);$('#publish-modal').showModal();}catch(error){notice(error.message,true);}});
        $('#confirm-publish').onclick=async()=>{try{const result=await post(`/admin/designer/${pageId}/apply`,{version,fingerprint});version=result.version;$('#publish-modal').close();notice('Đã xuất bản. Website đã cập nhật.');}catch(error){notice(error.message,true);}};
        $('#undo').onclick=()=>{editor.UndoManager.undo();syncPlacement();markDirty();};$('#redo').onclick=()=>{editor.UndoManager.redo();syncPlacement();markDirty();};
        if($('#placement-mode')){
        $('#placement-mode').onchange=()=>setPlacement($('#placement-mode').value==='free');
        for(const[id,property]of[['placement-x','left'],['placement-y','top'],['placement-z','z-index']])$('#'+id).onchange=()=>{
            const component=editor.getSelected(),input=$('#'+id);if(!component?.getClasses().includes('nt-free-position'))return;
            const value=Math.max(Number(input.min),Math.min(Number(input.max),Math.round(Number(input.value)||0)));
            input.value=String(value);
            component.addStyle({[property]:String(value)+(property==='z-index'?'':'px')});syncPlacement();editor.refresh();markDirty();
        };
        $('#placement-front').onclick=()=>placementLayer(true);$('#placement-back').onclick=()=>placementLayer(false);
        $('#placement-responsive').onchange=()=>{const component=editor.getSelected();if(!component)return;if($('#placement-responsive').checked)component.addClass('nt-free-mobile-stack');else component.removeClass('nt-free-mobile-stack');syncPlacement();editor.refresh();markDirty();};
        }
        $$('button[data-device]').forEach(button=>button.onclick=()=>{editor.setDevice(button.dataset.device);$$('button[data-device]').forEach(item=>item.classList.toggle('active',item===button));$('#canvas-size').textContent=button.dataset.device+(button.dataset.device==='Mobile'?' · 390px':button.dataset.device==='Tablet'?' · 768px':' · linh hoạt');});
        $$('[data-collapse]').forEach(button=>button.onclick=()=>{const side=button.dataset.collapse;document.body.classList.toggle(side+'-collapsed');if(innerWidth<700&&!document.body.classList.contains(side+'-collapsed'))document.body.classList.add((side==='left'?'right':'left')+'-collapsed');$$(`[data-collapse=${side}]`).forEach(item=>item.setAttribute('aria-expanded',String(!document.body.classList.contains(side+'-collapsed'))));editor.refresh();});
        $$('[data-library]').forEach(button=>button.onclick=()=>{libraryTab=button.dataset.library;$$('[data-library]').forEach(item=>item.setAttribute('aria-selected',String(item===button)));$$('[data-library-panel]').forEach(panel=>panel.classList.toggle('active',panel.dataset.libraryPanel===libraryTab));if(libraryTab==='media')loadMedia(false).catch(error=>notice(error.message,true));});
        $$('[data-inspector]').forEach(button=>button.onclick=()=>showInspector(button.dataset.inspector));
        $('#block-search').oninput=()=>{const normal=value=>value.toLowerCase().replaceAll('đ','d').normalize('NFD').replace(/[\u0300-\u036f]/g,'');const term=normal($('#block-search').value);if(term&&!categoryState){categoryState=new Map();editor.BlockManager.getCategories().forEach(category=>{categoryState.set(category.getId(),category.get('open'));category.set('open',true);});}else if(!term&&categoryState){editor.BlockManager.getCategories().forEach(category=>category.set('open',categoryState.get(category.getId())??false));categoryState=null;}$$('.gjs-block').forEach(block=>block.hidden=!normal(block.textContent).includes(term));$$('.template-card[data-search]').forEach(card=>card.hidden=!normal(card.dataset.search).includes(term));};
        $('#page-title').oninput=()=>{$('#canvas-page-label').textContent=$('#page-title').value;const heading=editor.Canvas.getDocument().querySelector('[data-studio-chrome=header] .page-heading h1');if(heading)heading.textContent=$('#page-title').value;markDirty();};$('#page-slug').oninput=markDirty;
        for(const[id,selector]of[['show-page-heading','.page-heading'],['show-featured-image','.nt-featured-image']])$('#'+id).onchange=()=>{const element=editor.Canvas.getDocument().querySelector('[data-studio-chrome=header] '+selector);if(element)element.hidden=!$('#'+id).checked;markDirty();};
        $('#component-name').oninput=()=>{editor.getSelected()?.set('name',$('#component-name').value);$('#selected-name').textContent=$('#component-name').value;markDirty();};
        $('#component-text').oninput=()=>{const selected=editor.getSelected();if(!selected)return;const value=$('#component-text').value;const holder=document.createElement('span');holder.textContent=value;selected.components(holder.innerHTML);markDirty();};
        $('#image-alt').oninput=()=>{const selected=editor.getSelected();if(selected){selected.addAttributes({alt:$('#image-alt').value});selected.set('alt',$('#image-alt').value);markDirty();}};
        for(const[id,property]of[['image-ratio','aspect-ratio'],['image-fit','object-fit'],['image-position','object-position']])$('#'+id).onchange=()=>{const selected=editor.getSelected();selected?.addStyle({[property]:$('#'+id).value});if(id==='image-ratio'&&selected){selected.addStyle({height:'auto',width:'100%'});if(selected.parent()?.getClasses().includes('split-image'))selected.parent().addStyle({height:'auto'});}markDirty();};
        $('#duplicate-component').onclick=()=>{const selected=editor.getSelected();if(!selected||selected===editor.getWrapper())return;const clone=selected.clone();selected.parent().components().add(clone,{at:selected.index()+1});editor.select(clone);markDirty();};
        for(const[id,delta]of[['move-up',-1],['move-down',1]])$('#'+id).onclick=()=>{const selected=editor.getSelected();if(!selected||selected===editor.getWrapper())return;const parent=selected.parent(),at=selected.index()+delta;if(at<0||at>=parent.components().length)return;selected.move(parent,{at});markDirty();};
        $('#hide-component').onclick=()=>{const selected=editor.getSelected();if(!selected||selected===editor.getWrapper())return;selected.getClasses().includes('nt-hidden')?selected.removeClass('nt-hidden'):selected.addClass('nt-hidden');markDirty();};
        $('#delete-component').onclick=()=>{const selected=editor.getSelected();if(selected&&selected!==editor.getWrapper()){selected.remove();markDirty();}};
        $$('[data-hide-device]').forEach(input=>input.onchange=()=>{const selected=editor.getSelected();if(!selected)return;input.checked?selected.addClass('nt-hide-'+input.dataset.hideDevice):selected.removeClass('nt-hide-'+input.dataset.hideDevice);markDirty();});
        $('#component-effect').onchange=()=>{const selected=editor.getSelected();if(!selected)return;['fade','slide','zoom'].forEach(effect=>selected.removeClass('nt-effect-'+effect));if($('#component-effect').value)selected.addClass('nt-effect-'+$('#component-effect').value);markDirty();};
        $('#choose-image').onclick=()=>openMedia(editor.getSelected());$('#open-media-library').onclick=()=>openMedia();$('#use-asset').onclick=useAsset;
        $('#media-search').oninput=delay(()=>{mediaPage=1;loadMedia().catch(error=>notice(error.message,true));},300);$('#media-folder').onchange=()=>{mediaPage=1;loadMedia().catch(error=>notice(error.message,true));};
        $('#media-prev').onclick=()=>{mediaPage--;loadMedia().catch(error=>notice(error.message,true));};$('#media-next').onclick=()=>{mediaPage++;loadMedia().catch(error=>notice(error.message,true));};
        $('#upload-button').onclick=()=>$('#media-upload').click();$('#media-upload').onchange=async()=>{const files=$('#media-upload').files;if(!files.length)return;const payload=new FormData();for(const file of files)payload.append('files',file);payload.append('folder',$('#media-folder').value||'Chung');try{await request(`/admin/designer/${pageId}/upload`,{method:'POST',body:payload});await loadMedia();notice('Ảnh đã được tải lên và tối ưu WebP.');}catch(error){notice(error.message,true);}finally{$('#media-upload').value='';}};
        $('#save-template').onclick=()=>{$('#template-name').value='';$('#template-selection').checked=false;$('#template-modal').showModal();};
        $('#confirm-template').onclick=async()=>{try{const selected=$('#template-selection').checked?editor.getSelected():null;const project=editor.getProjectData();if(selected&&selected!==editor.getWrapper())project.pages[0].component.components=[selected.toJSON()];await post('/admin/designer/templates?language='+language,{name:$('#template-name').value,page:{formatVersion:1,projectJson:JSON.stringify(project),html:selected?selected.toHTML():editor.getHtml(),css:editor.getCss({avoidProtected:true})||'',useSiteLayout:selected?true:($('#use-site-layout')?.checked??data.useSiteLayout!==false)}});$('#template-modal').close();await loadTemplates();notice('Đã lưu mẫu để tái sử dụng.');}catch(error){notice(error.message,true);}};
        $('#use-site-layout')?.addEventListener('change',()=>{data.useSiteLayout=$('#use-site-layout').checked;addChrome();markDirty();});
        $('#global-design').onclick=openGlobal;$('#save-global').onclick=()=>saveGlobal().catch(error=>notice(error.message,true));$('#publish-global').onclick=()=>saveGlobal(true).catch(error=>notice(error.message,true));$('#open-history').onclick=history;
        $$('[data-close-modal]').forEach(button=>button.onclick=()=>button.closest('dialog').close());
        document.addEventListener('keydown',event=>{if((event.ctrlKey||event.metaKey)&&event.key.toLowerCase()==='s'){event.preventDefault();save(true).then(()=>notice('Đã lưu bản nháp.')).catch(error=>notice(error.message,true));}});
        window.addEventListener('beforeunload',event=>{if(dirty||saveTask){event.preventDefault();event.returnValue='';}});
    }
    boot().catch(error=>{status('Chưa mở được trình thiết kế');notice(error.message,true);console.error(error);});
})();




