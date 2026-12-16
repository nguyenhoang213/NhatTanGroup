(() => {
    'use strict';
    const element=document.getElementById('wmToolsModal'),body=document.getElementById('wmToolsModalBody');if(!element || !body || !window.bootstrap)return;
    const modal=bootstrap.Modal.getOrCreateInstance(element),title=document.getElementById('wmToolsModalTitle'),back=element.querySelector('[data-tools-back]'),status=element.querySelector('.wm-tools-status');
    let managerUrl='',currentUrl='',loading=0,searchTimer;
    function dirty(){return !!body.querySelector('form[data-dirty="true"]');}
    async function load(url,heading,reset=false){
        const sequence=++loading,next=new URL(url,location.origin);if(next.origin!==location.origin)throw new Error('Đường dẫn công cụ không hợp lệ.');
        body.inert=true;body.setAttribute('aria-busy','true');
        try{
        if(next.pathname.includes('/Repeating') && element.dataset.mode==='templates')next.searchParams.set('section','templates');
        status.textContent='Đang tải…';const response=await fetch(next,{credentials:'same-origin',cache:'no-store',headers:{'X-Work-Tools':'1'}});
        if(!response.ok || response.redirected)throw new Error(await response.text().then(t=>t && !t.trimStart().startsWith('<')?t:'Không thể mở nội dung. Kiểm tra quyền và phiên đăng nhập.'));
        const html=await response.text();if(sequence!==loading)return;body.innerHTML=html;if(body.querySelector('.wm-library-manager'))managerUrl=next.href;currentUrl=next.href;title.textContent=heading||(element.dataset.mode==='recurring'?'Qu\u1ea3n l\u00fd c\u00f4ng vi\u1ec7c \u0111\u1ecbnh k\u1ef3':'Qu\u1ea3n l\u00fd m\u1eabu');status.textContent='';back.hidden=reset || next.href===managerUrl;back.textContent=element.dataset.mode==='templates' && next.pathname.endsWith('/Library')?'Danh s\u00e1ch m\u1eabu':'Quay l\u1ea1i';document.getElementById('wmToolsSave').hidden=true;
        body.querySelectorAll('form').forEach(form=>form.dataset.dirty='false');body.scrollTop=0;document.dispatchEvent(new Event('work-tools-updated'));
        if(next.hash){const target=body.querySelector('#'+CSS.escape(next.hash.slice(1)));target?.scrollIntoView({block:'start'});}
        }finally{if(sequence===loading){body.inert=false;body.removeAttribute('aria-busy');}}
    }
    function error(reason){status.textContent=reason.message;}
    document.addEventListener('click',event=>{
        const open=event.target.closest('.wm-tools-open');if(open){event.preventDefault();if(dirty() && !confirm('Bỏ các thay đổi chưa lưu?'))return;element.dataset.mode=open.dataset.toolsMode||'templates';const initial=new URL(open.href,location.origin);managerUrl=initial.href;if(initial.pathname.endsWith('/Library') && initial.searchParams.has('panel')){const manager=new URL(initial);manager.searchParams.delete('panel');manager.searchParams.delete('id');manager.searchParams.delete('sourceTaskId');managerUrl=manager.href;}modal.show();load(initial.href,open.dataset.toolsTitle||open.textContent.trim(),true).catch(error);return;}
        const link=event.target.closest('#wmToolsModal .wm-tools-link');if(!link)return;event.preventDefault();if(dirty() && !confirm('Bỏ các thay đổi chưa lưu?'))return;clearTimeout(searchTimer);load(link.href,link.dataset.toolsTitle).catch(error);
    });
    back.addEventListener('click',()=>{if(dirty() && !confirm('Bỏ các thay đổi chưa lưu?'))return;load(managerUrl,element.dataset.mode==='recurring'?'Quản lý công việc định kỳ':'Mẫu công việc',true).catch(error);});
    element.addEventListener('hide.bs.modal',event=>{if(dirty() && !confirm('Bỏ các thay đổi chưa lưu?'))event.preventDefault();});
    element.addEventListener('hidden.bs.modal',()=>{++loading;body.replaceChildren();status.textContent='';});
    for(const type of ['input','change'])body.addEventListener(type,event=>{const form=event.target.closest('form');if(form && !form.hasAttribute('data-tools-filter'))form.dataset.dirty='true';});
    body.addEventListener('submit',event=>{const form=event.target.closest('[data-tools-filter]');if(!form)return;event.preventDefault();const url=new URL(form.action,location.origin);for(const [key,value] of new FormData(form))url.searchParams.set(key,String(value));load(url,title.textContent).catch(error);});
    body.addEventListener('input',event=>{const form=event.target.closest('[data-tools-filter]');if(!form || event.target.name!=='keyword')return;clearTimeout(searchTimer);searchTimer=setTimeout(()=>{if(form.isConnected)form.requestSubmit();},300);});
    document.addEventListener('work-tools-saved',event=>{if(!body.contains(event.target))return;body.querySelectorAll('form').forEach(form=>form.dataset.dirty='false');load(managerUrl,element.dataset.mode==='recurring'?'Quản lý công việc định kỳ':'Mẫu công việc',true).then(()=>{status.textContent='Đã lưu thay đổi';window.refreshWorkList?.().catch(error);}).catch(error);});
    window.workTools={load,manager:()=>managerUrl,current:()=>currentUrl,status:message=>status.textContent=message};
    if(['recurring','templates'].includes(new URL(location.href).searchParams.get('tools'))){
        const open=document.querySelector('.wm-tools-open[data-tools-mode='+new URL(location.href).searchParams.get('tools')+']');
        if(open){open.click();const clean=new URL(location.href);clean.searchParams.delete('tools');history.replaceState(history.state,'',clean);}
    }
})();
