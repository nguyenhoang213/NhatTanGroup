(() => {
    'use strict';
    const mounted = new WeakSet(), loaded = new Map(), dialogs = new Map();
    let sequence = 0;
    const normalize = text => text.toLocaleLowerCase('vi').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g,'d');
    const local = value => { const url = new URL(value, location.href); if (url.origin !== location.origin) throw new Error('Đường dẫn danh mục không hợp lệ.'); return url; };
    async function request(url, options = {}) {
        const response = await fetch(local(url), { cache: 'no-store', credentials: 'same-origin', ...options });
        if (response.redirected && /\/Account\/(Login|AccessDenied)/i.test(response.url) || response.status === 401) throw new Error('Phiên đăng nhập hết hạn hoặc không có quyền truy cập.');
        if (response.status === 403) throw new Error('Bạn không có quyền tạo hoặc chọn danh mục trong phạm vi này.');
        return response;
    }
    async function script(src) {
        const url = local(src).href;
        if ([...document.scripts].some(s => s.src === url)) return;
        if (!loaded.has(url)) loaded.set(url, new Promise((resolve,reject) => {
            const s=document.createElement('script');s.src=url;s.onload=resolve;s.onerror=()=>{s.remove();loaded.delete(url);reject(new Error('Không tải được biểu mẫu.'));};document.body.append(s);
        }));
        await loaded.get(url);
    }
    const labels = { branch:'chi nhánh',department:'phòng ban',position:'chức vụ','contract-type':'loại hợp đồng',shift:'ca làm việc','salary-component':'thành phần lương','salary-template':'mẫu lương','work-group':'nhóm công việc','personal-group':'nhóm cá nhân','work-label':'nhãn công việc','work-status':'trạng thái công việc' };
    function parentValue(select, name) {
        const form = select.closest('form'), root = select.closest('[data-record-fragment]') || document;
        const field = form?.querySelector('[name="'+name+'" i]') || root.querySelector('[name="'+name+'" i]');
        return field?.value || select.dataset.lookupWorkspace || '';
    }
    function mount(scope = document) {
        scope.querySelectorAll('select[data-lookup-kind]').forEach(select => {
            if (mounted.has(select)) return; mounted.add(select);
            const kind=select.dataset.lookupKind, title=labels[kind] || 'danh mục';
            const wrapper=document.createElement('div');wrapper.className='lookup-select'; select.before(wrapper);wrapper.append(select);
            const actions=document.createElement('div');actions.className='lookup-select-actions';wrapper.append(actions);
            const status=document.createElement('span');status.className='lookup-status small';status.setAttribute('role','status');wrapper.append(status);
            const search=document.createElement('input');search.type='search';search.className='form-control form-control-sm lookup-search';search.placeholder='Tìm '+title+'…';search.setAttribute('aria-label','Tìm '+title);search.hidden=true;wrapper.append(search);
            function button(text,label) { const b=document.createElement('button');b.type='button';b.className='btn btn-light';b.textContent=text;b.setAttribute('aria-label',label);actions.append(b);return b; }
            const find=button('⌕','Tìm '+title), clear=button('×','Xóa lựa chọn '+title);
            find.addEventListener('click',()=>{search.hidden=!search.hidden;if(!search.hidden)search.focus();else{search.value='';search.dispatchEvent(new Event('input'));}});
            search.addEventListener('keydown',event=>{if(event.key==='Enter')event.preventDefault();if(event.key==='Escape'){search.value='';search.dispatchEvent(new Event('input'));search.hidden=true;select.focus();}});
            search.addEventListener('input',()=>{const term=normalize(search.value);let count=0;[...select.options].forEach(o=>{o.hidden=!!o.value&&!o.selected&&!normalize(o.text).includes(term);if(!o.hidden)count++;});status.textContent=term?count+' lựa chọn phù hợp':'';});
            clear.addEventListener('click',()=>{
                if(select.disabled)return;
                if(select.multiple)[...select.options].forEach(o=>o.selected=false);
                else {if(![...select.options].some(o=>o.value===''))select.prepend(new Option('Chọn '+title,''));select.value='';}
                select.dispatchEvent(new Event('change',{bubbles:true}));
            });
            let create;
            if(select.dataset.lookupCreate){create=button('+','Tạo '+title);create.classList.replace('btn-light','btn-outline-danger');create.addEventListener('click',()=>open(select,status));}
            function sync(){[find,clear,create,search].filter(Boolean).forEach(b=>b.disabled=select.disabled);}
            new MutationObserver(sync).observe(select,{attributes:true,attributeFilter:['disabled']});sync();
        });
    }
    async function refresh(state, id) {
        const select=state.select;
        if (select.lookupReload) {
            await select.lookupReload();
            const option=[...select.options].find(o=>o.value===String(id));
            if (!option) { state.status.textContent='Đã tạo ca; ca chưa khả dụng cho chi nhánh đang chọn.'; return; }
            select.value=option.value; select.dispatchEvent(new Event('change',{bubbles:true}));state.status.textContent='Đã tạo và chọn '+option.text;return;
        }
        const response=await request(select.dataset.lookupRefresh,{headers:{'X-Record-Modal':'1','X-Requested-With':'XMLHttpRequest'}});
        if(!response.ok)throw new Error('Đã tạo danh mục; chưa tải lại được lựa chọn. Không bấm lưu lại.');
        const doc=new DOMParser().parseFromString(await response.text(),'text/html');
        const candidates=[...doc.querySelectorAll('select[data-lookup-kind]')].filter(s=>s.dataset.lookupKind===select.dataset.lookupKind);
        const source=candidates.find(s=>s.name===select.name && s.id===select.id) || candidates.find(s=>s.name===select.name) || candidates[0];
        if(!source)throw new Error('Đã tạo danh mục; danh sách hiện tại chưa cung cấp lựa chọn mới. Giữ nguyên dữ liệu đang nhập.');
        const old=new Set([...select.options].map(o=>o.value));
        const newOptions=[...source.options].filter(o=>o.value&&!old.has(o.value));
        const created=(select.dataset.lookupKind === 'salary-template'
            ? [...source.options].find(o=>id!=null&&o.dataset.templateId===String(id)&&!old.has(o.value))
            : [...source.options].find(o=>id!=null&&o.value===String(id))) || (newOptions.length===1?newOptions[0]:null);
        // Propagate only options rendered by the original authorized form; never manufacture access to a new object.
        for(const target of document.querySelectorAll('select[data-lookup-kind]')) {
            if(target.dataset.lookupKind!==select.dataset.lookupKind || target.dataset.lookupRefresh!==select.dataset.lookupRefresh)continue;
            const selected=[...target.selectedOptions].map(o=>o.value);
            for(const option of source.options){if(![...target.options].some(o=>o.value===option.value)){const clone=option.cloneNode(true);clone.selected=false;target.append(clone);}}
            [...target.options].forEach(o=>o.selected=selected.includes(o.value));
        }
        if(!created){state.status.textContent='Đã tạo. Đối tượng chưa khả dụng trong phạm vi hoặc điều kiện lựa chọn hiện tại.';return;}
        if(!select.multiple)select.value=created.value;else [...select.options].find(o=>o.value===created.value).selected=true;
        select.dispatchEvent(new CustomEvent('lookup-created',{bubbles:true,detail:{kind:select.dataset.lookupKind,value:created.value,label:created.text,catalogs:Object.fromEntries([...doc.querySelectorAll('script[type="application/json"][id]')].map(s=>{try{return [s.id,JSON.parse(s.textContent)];}catch{return [s.id,null];}}))}}));
        select.dispatchEvent(new Event('change',{bubbles:true}));
        state.status.textContent='Đã tạo và chọn '+created.text+'.';
    }
    async function render(state,html) {
        const doc=new DOMParser().parseFromString(html,'text/html');
        window.PageMessages?.take(doc);
        let fragment=doc.querySelector('[data-record-fragment]') || doc.querySelector('main.content') || doc.querySelector('main');
        if(!fragment)throw new Error('Không tải được biểu mẫu danh mục.');
        const kind=state.select.dataset.lookupKind;
        if(kind==='work-label'||kind==='work-status'){
            const value=kind==='work-label'?'label':'status';
            const form=[...fragment.querySelectorAll('form')].find(f=>f.querySelector('[name=Kind]')?.value===value&&f.querySelector('[name=Id]')?.value==='0');
            if(!form)throw new Error('Bạn không có quyền cấu hình danh mục trong không gian này.');
            fragment=document.createElement('section');fragment.append(form);
        } else if(kind==='work-group'||kind==='personal-group'){
            const form=[...fragment.querySelectorAll('#wmGroupTools form')].find(f=>/\/(SaveGroup|CreateGroup)$/i.test(f.getAttribute('action')||''));
            if(!form)throw new Error('Bạn không có quyền tạo nhóm trong không gian này.');
            fragment=document.createElement('section');fragment.append(form);
        }
        fragment.dataset.recordFragment='';fragment.dataset.lookupFragment=state.key;
        window.RecordModal?.compact(fragment);
        const files=[...doc.querySelectorAll('script[src]')].map(s=>s.getAttribute('src')).filter(src=>/\/js\/(payroll-setup|work-shift|employee-address)\.js/.test(src));
        fragment.querySelectorAll('script:not([type="application/json"])').forEach(s=>s.remove());
        for(const link of fragment.querySelectorAll('a[href]'))if(/quay lại|trở về|hủy bỏ/i.test(link.textContent))link.remove();
        for(const style of doc.querySelectorAll('link[rel=stylesheet]')){
            const href=local(style.getAttribute('href')).href;
            if(![...document.styleSheets].some(s=>s.href===href)){style.href=href;document.head.append(style);}
        }
        state.content.replaceChildren(fragment);
        for(const src of files)await script(src);
        window.AppForms?.mount(fragment);mount(fragment);
        // Fill parent references only when the actual business form exposes them.
        const branch=parentValue(state.select,'BranchId') || state.select.dataset.lookupBranch;
        if(branch){const input=fragment.querySelector('select[name=BranchId],select[name=BranchIds]');if(input&&[...input.options].some(o=>o.value===branch)){input.value=branch;input.dispatchEvent(new Event('change',{bubbles:true}));}}
        fragment.querySelector('.input-validation-error,input:not([type=hidden]):not([readonly]),select,textarea')?.focus({preventScroll:true});
    }
    function error(state,text){state.error.textContent=text;state.error.hidden=false;}
    async function saved(fragment,detailUrl) {
        const state=dialogs.get(fragment.dataset.lookupFragment);if(!state)return;
        state.persisted=true;
        fragment.querySelectorAll('form').forEach(form=>form.dataset.saved='true');
        const id=detailUrl?local(detailUrl).searchParams.get('id') || local(detailUrl).pathname.split('/').pop():null;
        try{await refresh(state,id);state.modal.hide();}catch(e){error(state,e.message);state.content.querySelectorAll('button[type=submit]').forEach(b=>b.disabled=true);}
    }
    async function open(select,status) {
        if(select.disabled)return;
        const key='lookup-'+(++sequence),parent=select.closest('.modal.show');
        const node=document.createElement('div');node.className='modal fade lookup-modal';node.tabIndex=-1;node.setAttribute('aria-labelledby',key+'-title');
        const depth=document.querySelectorAll('.modal.show').length;node.style.zIndex=String(1055+depth*20);
        node.innerHTML='<div class="modal-dialog modal-xl modal-dialog-centered modal-dialog-scrollable"><div class="modal-content"><div class="modal-header"><h2 class="modal-title" id="'+key+'-title"></h2><button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Đóng"></button></div><div class="modal-body"><div class="alert alert-danger" role="alert" hidden></div><div data-lookup-body role="region"></div></div></div></div>';
        node.querySelector('.modal-title').textContent='Tạo '+labels[select.dataset.lookupKind];document.body.append(node);
        const state={key,select,status,node,content:node.querySelector('[data-lookup-body]'),error:node.querySelector('[role=alert]'),modal:bootstrap.Modal.getOrCreateInstance(node),busy:false,persisted:false};dialogs.set(key,state);
        node.addEventListener('hide.bs.modal',event=>{if(!state.persisted&&(state.busy||state.content.querySelector('form[data-saving="true"]')))event.preventDefault();});
        node.addEventListener('hidden.bs.modal',()=>{
            dialogs.delete(key);state.modal.dispose();node.remove();
            if(parent){parent.inert=false;parent.removeAttribute('aria-hidden');document.body.classList.add('modal-open');bootstrap.Modal.getInstance(parent)?._focustrap?.activate();}
            select.focus({preventScroll:true});
        });
        if(parent)parent.inert=true;state.modal.show();
        const backdrop=[...document.querySelectorAll('.modal-backdrop')].pop();if(backdrop)backdrop.style.zIndex=String(1050+depth*20);
        state.content.textContent='Đang tải biểu mẫu…';
        let url=local(select.dataset.lookupCreate),workspace=parentValue(select,'WorkspaceId');
        if(select.dataset.lookupKind==='work-group'){url.searchParams.set('space','shared');url.searchParams.set('workspaceId',workspace);}
        if(select.dataset.lookupKind==='personal-group')url.searchParams.set('space','personal');
        if(['work-label','work-status'].includes(select.dataset.lookupKind))url.searchParams.set('id',workspace);
        state.url=url.href;
        try{const response=await request(url,{headers:{'X-Record-Modal':'1'}});if(!response.ok)throw new Error('Không tải được biểu mẫu danh mục.');await render(state,await response.text());}catch(e){state.content.replaceChildren();error(state,e.message);}
        node.addEventListener('submit',async event=>{
            if(event.defaultPrevented)return;
            const form=event.target;event.preventDefault();event.stopPropagation();
            if(state.busy||state.persisted||!form.reportValidity())return;
            state.busy=true;state.error.hidden=true;node.setAttribute('aria-busy','true');status.textContent='Đang tạo danh mục…';const buttons=[...form.querySelectorAll('button')];buttons.forEach(b=>b.disabled=true);
            const data=new FormData(form,event.submitter);const name=form.querySelector('[name=Name i],[name=BranchName],[name=DepartmentName],[name=PositionName],[name=ContractTypeName]');state.createdName=name?.value;
            try{
                const response=await request(form.getAttribute('action')||state.url,{method:'POST',body:data,headers:{'X-Record-Modal':'1','X-Requested-With':'XMLHttpRequest','X-Work-Ajax':'1'}});
                if((response.headers.get('content-type')||'').includes('application/json')){
                    const payload=await response.json();if(!response.ok||payload.success===false)throw new Error(payload.message||'Dữ liệu không hợp lệ.');
                    state.persisted=true;await refresh(state,payload.id);if(payload.message)window.PageMessages?.show(payload.message);state.busy=false;state.modal.hide();
                }else{
                    const html=await response.text();if(!response.ok)throw new Error(html.startsWith('<')?'Không lưu được danh mục. Kiểm tra dữ liệu và quyền.':html);
                    if(response.redirected){state.persisted=true;await refresh(state,null);state.busy=false;state.modal.hide();}
                    else await render(state,html);
                }
            }catch(e){error(state,(state.persisted?'Đã tạo danh mục. ':'')+e.message);}
            finally{state.busy=false;node.removeAttribute('aria-busy');buttons.forEach(b=>b.disabled=state.persisted);if(!state.persisted)status.textContent='Chưa có xác nhận tạo thành công.';}
        });
    }
    window.LookupSelect={mount,saved};
    window.AppForms?.register('lookup-select',mount);
    new MutationObserver(records=>records.forEach(r=>r.addedNodes.forEach(n=>{if(n.nodeType===1)mount(n.parentElement||document);}))).observe(document.body,{childList:true,subtree:true});
    mount();
})();
