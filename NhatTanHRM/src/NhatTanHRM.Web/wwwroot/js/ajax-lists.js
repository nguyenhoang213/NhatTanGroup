(() => {
    'use strict';
    const pending=new WeakMap(), timers=new WeakMap();
    const path=url=>url.pathname.replace(/\/Index$/i,'').replace(/\/$/,'').toLowerCase();
    const autoForm=control=>control.closest('form[data-ajax-auto]') || (control.form?.matches('form[data-ajax-auto]')?control.form:null);
    const filterForm=form=>form.method.toLowerCase()==='get' && !form.closest('.modal');
    function error(region,message){if(window.PageMessages){window.PageMessages.show(message,'danger');return;}let box=region.querySelector('[data-ajax-list-error]');if(!box){box=document.createElement('div');box.className='alert alert-danger';box.dataset.ajaxListError='';box.setAttribute('role','alert');region.prepend(box);}box.textContent=message;}
    async function load(region,url,{form=null,post=false,submitter=null,historyMode='push'}={}) {
        const next=new URL(url,location.href);if(next.origin!==location.origin)return;
        const previous=pending.get(region);if(previous?.post)return;previous?.controller.abort();
        const state={controller:new AbortController(),post};pending.set(region,state);region.setAttribute('aria-busy','true');
        const focused=document.activeElement,selection=focused instanceof HTMLInputElement && ['text','search'].includes(focused.type)?[focused.selectionStart,focused.selectionEnd]:null;
        const buttons=post?[...form.querySelectorAll('button[type=submit],input[type=submit]')].map(button=>({button,disabled:button.disabled})):[];
        const payload=post?(submitter?new FormData(form,submitter):new FormData(form)):null;buttons.forEach(x=>x.button.disabled=true);
        try{
            const response=await fetch(next,{method:post?'POST':'GET',body:payload,credentials:'same-origin',cache:'no-store',signal:state.controller.signal,headers:{'X-List-Refresh':'1','X-Requested-With':'XMLHttpRequest'}});
            if(!response.ok)throw new Error(window.PageMessages?await window.PageMessages.responseError(response,'Không thể tải dữ liệu. Kiểm tra kết nối và phiên đăng nhập.'):'Không thể tải dữ liệu. Kiểm tra kết nối và phiên đăng nhập.');
            const doc=new DOMParser().parseFromString(await response.text(),'text/html');const fresh=doc.querySelector('[data-ajax-region="'+CSS.escape(region.dataset.ajaxRegion)+'"]');
            if(!fresh || new URL(response.url).origin!==location.origin || path(new URL(response.url))!==path(next))throw new Error('Phiên đăng nhập hoặc nội dung đã thay đổi. Tải lại trang để tiếp tục.');
            if(pending.get(region)!==state)return;
            window.PageMessages?.take(doc);
            // Keep filter controls and their existing feature handlers. New result rows are rendered by MVC.
            const oldForms=[...region.querySelectorAll('form')].filter(filterForm);
            const expanded=new Set([...region.querySelectorAll('details[open][data-ajax-detail-key]')].map(d=>d.dataset.ajaxDetailKey));
            fresh.querySelectorAll('details[data-ajax-detail-key]').forEach(d=>d.open=expanded.has(d.dataset.ajaxDetailKey));
            [...fresh.querySelectorAll('form')].filter(filterForm).forEach((newForm,index)=>{
                const old=oldForms[index];if(!old)return;
                const count=old.querySelector('[data-server-count]'),freshCount=newForm.querySelector('[data-server-count]');if(count&&freshCount)count.textContent=freshCount.textContent;
                if(form!==old || post){const values=new FormData(newForm);for(const element of old.elements){if(!element.name || element.type==='file')continue;if(element.type==='checkbox'||element.type==='radio')element.checked=values.getAll(element.name).includes(element.value);else if(element instanceof HTMLSelectElement && element.multiple){for(const option of element.options)option.selected=values.getAll(element.name).includes(option.value);}else if(element.matches('input,select,textarea'))element.value=values.get(element.name)??'';}}
                newForm.replaceWith(old);
            });
            // Keep Bootstrap modal instances and controls whose feature handlers hold references.
            for(const old of region.querySelectorAll('[data-ajax-preserve][id],.modal[id]')){
                const replacement=fresh.querySelector('#'+CSS.escape(old.id));if(replacement)replacement.replaceWith(old);
            }
            for(const attribute of [...region.attributes])if(attribute.name.startsWith('data-') && attribute.name!=='data-ajax-region' && !fresh.hasAttribute(attribute.name))region.removeAttribute(attribute.name);
            for(const attribute of fresh.attributes)if(attribute.name.startsWith('data-'))region.setAttribute(attribute.name,attribute.value);
            region.replaceChildren(...fresh.childNodes);
            if(focused.isConnected && focused!==document.body){focused.focus({preventScroll:true});if(selection)focused.setSelectionRange(...selection);}
            let announcer=document.getElementById('ajax-list-status');if(!announcer){announcer=document.createElement('p');announcer.id='ajax-list-status';announcer.className='visually-hidden';announcer.setAttribute('role','status');document.body.append(announcer);}announcer.textContent='Đã cập nhật dữ liệu.';
            if(historyMode!=='none'){const target=post?response.url:next.href;history[historyMode==='replace'?'replaceState':'pushState']({...history.state,ajaxList:region.dataset.ajaxRegion},'',target);}
            document.dispatchEvent(new CustomEvent('ajax-list-refreshed',{detail:{region:region.dataset.ajaxRegion}}));document.dispatchEvent(new Event('mobile-lists:refresh'));
            document.dispatchEvent(new Event('server-list-refreshed'));
            if(post)document.dispatchEvent(new Event('notifications-changed'));
        }catch(reason){if(reason.name!=='AbortError' && pending.get(region)===state)error(region,reason.message);}
        finally{if(pending.get(region)===state){pending.delete(region);region.removeAttribute('aria-busy');}buttons.forEach(x=>x.button.disabled=x.disabled);}
    }
    document.addEventListener('submit',event=>{
        const form=event.target,region=form.closest('[data-ajax-region]');if(!region || event.defaultPrevented || event.submitter?.hasAttribute('formaction'))return;
        const post=form.method.toLowerCase()==='post';if(post && !form.hasAttribute('data-ajax-post'))return;
        event.preventDefault();
        if(post && (form.dataset.confirm || event.submitter?.value==='delete') && !confirm(form.dataset.confirm||'Xóa thông báo này?'))return;
        const url=new URL(form.action||location.href,location.origin);if(!post)url.search=new URLSearchParams(new FormData(form)).toString();
        clearTimeout(timers.get(region));load(region,url,{form,post,submitter:event.submitter});
    });
    document.addEventListener('click',event=>{
        const link=event.target.closest('[data-ajax-region] a[href]');if(!link || event.defaultPrevented || event.button!==0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey || link.target || link.hasAttribute('download'))return;
        const url=new URL(link.href,location.href),current=new URL(location.href);if(url.origin!==current.origin || path(url)!==path(current) || url.hash && !link.hasAttribute('data-ajax-link') || link.matches('[aria-disabled=true]'))return;
        event.preventDefault();const region=link.closest('[data-ajax-region]');clearTimeout(timers.get(region));load(region,url);
    });
    document.addEventListener('change',event=>{const form=autoForm(event.target),region=form?.closest('[data-ajax-region]');if(region && !event.defaultPrevented && event.target.matches('select,input[type=date],input[type=month],input[type=checkbox],input[type=radio],input[type=number]')){clearTimeout(timers.get(region));form.requestSubmit();}});
    document.addEventListener('input',event=>{const form=autoForm(event.target),region=form?.closest('[data-ajax-region]');if(!region || event.defaultPrevented || event.isComposing || !event.target.matches('input:not([type]),input[type=text],input[type=search]'))return;clearTimeout(timers.get(region));timers.set(region,setTimeout(()=>{if(form.isConnected)form.requestSubmit();},350));});
    window.addEventListener('popstate',()=>{const region=document.querySelector('[data-ajax-region]');if(region)load(region,location.href,{historyMode:'none'});});
    document.addEventListener('record-saved',()=>{const region=document.querySelector('main.content [data-ajax-region]');if(region)load(region,location.href,{historyMode:'none'});});
})();
