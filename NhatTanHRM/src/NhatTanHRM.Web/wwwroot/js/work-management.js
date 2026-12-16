(() => {
    const page = document.querySelector('.wm-page');
    const panel = document.getElementById('wmDetailPanel');
    const body = document.getElementById('wmDetailBody');
    const backdrop = document.getElementById('wmDetailBackdrop');
    if (!page || !panel || !body || !backdrop) return;
    // The server restores per-user/per-workspace preferences after checking membership.
    // A bare /MyWork link always opens Personal rather than an old session URL.
    const statusChoices = {
        Todo: ['InProgress', 'Cancelled'],
        InProgress: ['Blocked', 'OnHold', 'PendingReview', 'Completed', 'Cancelled'],
        Blocked: ['InProgress', 'Cancelled'],
        OnHold: ['InProgress', 'Cancelled'],
        PendingReview: ['Completed', 'InProgress'],
        Completed: [],
        Cancelled: []
    };
    const statusNames = {
        Todo: 'Chưa thực hiện', InProgress: 'Đang thực hiện', Blocked: 'Đang vướng mắc',
        PendingReview: 'Chờ nghiệm thu', Completed: 'Hoàn thành', OnHold: 'Tạm dừng', Cancelled: 'Đã hủy'
    };
    const token = () => document.querySelector('#wmKanbanToken input[name="__RequestVerificationToken"]')?.value || '';
    let listSequence=0, listController;
    async function refreshList(url, navigate=false, syncFilters=false) {
        if (page.hasAttribute('data-schedule-details')) { document.dispatchEvent(new Event('record-saved')); return; }
        const serial=++listSequence;listController?.abort();listController=new AbortController();
        const scrollY = window.scrollY;
        const groupKey=g=>g.dataset.displayGroup!==undefined?`${page.dataset.groupBy}:${g.dataset.displayGroup}`:g.dataset.sourceGroup!==undefined?'shared:'+g.dataset.sourceGroup:'personal:'+g.dataset.personalGroup;
        const groups=new Map([...page.querySelectorAll('.wm-group')].map(g=>[groupKey(g),g.open]));
        const collapsed=new Set([...page.querySelectorAll('.wm-child-toggle[aria-expanded="false"]')].map(b=>b.getAttribute('aria-controls')));
        const horizontal=page.querySelector('#wmRefreshArea')?.scrollLeft||0;
        const response = await fetch(url || page.dataset.listUrl || location.pathname + location.search, { signal:listController.signal, credentials: 'same-origin', cache: 'no-store', headers: { 'X-Work-List': '1' } });
        if (!response.ok || response.redirected) throw new Error('Đã lưu nhưng không thể cập nhật danh sách. Vui lòng tải lại trang.');
        const doc = new DOMParser().parseFromString(await response.text(), 'text/html');
        if(serial!==listSequence)return;
        const nextPage = doc.querySelector('.wm-page');
        if (!nextPage) throw new Error('Không thể cập nhật danh sách. Hãy kiểm tra phiên đăng nhập.');
        for (const [key,value] of Object.entries(nextPage.dataset)) page.dataset[key] = value;
        const heading=page.querySelector('.ws-heading'), nextHeading=nextPage.querySelector('.ws-heading');
        if(heading && nextHeading)heading.replaceWith(nextHeading);
        else if(heading)heading.remove();
        else if(nextHeading)page.querySelector('.wm-workspace-top')?.after(nextHeading);
        for (const selector of ['.wm-workspace-top', '.wm-role-toolbar', '.wm-role-tabs', '.wm-summary', '#wmRefreshArea']) {
            const current = page.querySelector(selector), next = doc.querySelector(selector);
            if (selector === '#wmRefreshArea' && current && next) {
                const tools=current.querySelector('#wmGroupTools'), placeholder=next.querySelector('#wmGroupTools');
                if(tools && placeholder)placeholder.replaceWith(tools);
            }
            if (current && next) current.replaceWith(next);
        }
        page.querySelectorAll('.wm-group').forEach(g=>{if(groups.has(groupKey(g)))g.open=groups.get(groupKey(g));});
        page.querySelectorAll('.wm-child-toggle').forEach(b=>{if(collapsed.has(b.getAttribute('aria-controls'))){const children=document.getElementById(b.getAttribute('aria-controls'));if(children)children.hidden=true;b.setAttribute('aria-expanded','false');b.querySelector('i')?.classList.replace('bi-chevron-down','bi-chevron-right');}});
        const freshOptions=doc.querySelector('#wmTableOptions'), options=page.querySelector('#wmTableOptions');
        if(options&&freshOptions){options.dataset.version=freshOptions.dataset.version;options.dataset.tab=freshOptions.dataset.tab;options.dataset.view=freshOptions.dataset.view;options.dataset.filters=freshOptions.dataset.filters;}
        if(navigate || syncFilters){
            page.dataset.listUrl=new URL(url,location.origin).pathname+new URL(url,location.origin).search;
            if(navigate)history.pushState(null,'',page.dataset.listUrl);
            for(const selector of ['.wm-toolbar','.wm-scope-filters','.wm-metadata-filters','.wm-system-filter']){
                const currentForm=page.querySelector(selector),nextForm=doc.querySelector(selector);
                if(currentForm&&nextForm)for(const input of currentForm.elements){
                    const next=nextForm.elements.namedItem(input.name);
                    if(!next || document.activeElement===input || !('value' in input))continue;
                    if(input.type==='checkbox')input.checked=next.checked;
                    else input.value=next.value;
                }
            }
            page.querySelector('.wm-view-switch')?.replaceWith(doc.querySelector('.wm-view-switch'));
        }
        page.querySelector('#wmRefreshArea')?.scrollTo({left:horizontal});
        setupKanban();
        document.dispatchEvent(new Event('work-list-refreshed'));
        window.scrollTo({ top: scrollY, behavior: 'instant' });
    }
    window.refreshWorkList = (url,navigate=false) => refreshList(url,navigate);
    function listError(error){if(error.name==='AbortError')return;let box=page.querySelector('.wm-list-error');if(!box){box=document.createElement('div');box.className='wm-list-error alert alert-danger';box.setAttribute('role','alert');(page.querySelector('.wm-filter-toolbar')||page.firstElementChild).after(box);}box.textContent=error.message;}
    function filterUrl(form){const url=new URL(page.dataset.listUrl||location.href,location.origin);url.searchParams.delete('due');url.searchParams.delete('sort');for(const [key,value] of new FormData(form))url.searchParams.set(key,String(value));for(const input of form.querySelectorAll('input[type=checkbox][name]'))if(!input.disabled&&!input.checked)url.searchParams.set(input.name,'false');url.searchParams.set('page','1');return url;}
    let filterSnapshot=[];
    const filterDialog=page.querySelector('.wm-filter-dialog');
    filterDialog?.addEventListener('close',()=>{if(filterDialog.dataset.applied!=='true')for(const [input,value,checked] of filterSnapshot){input.value=value;input.checked=checked;input.setCustomValidity?.('');}delete filterDialog.dataset.applied;page.querySelector('[data-work-filter-open]')?.focus();});
    page.addEventListener('click',event=>{
        if(event.target.closest('[data-work-filter-open]') && filterDialog){filterSnapshot=[...filterDialog.querySelector('form').elements].filter(e=>e.name).map(e=>[e,e.value,e.checked]);filterDialog.showModal();}
        if(event.target.closest('[data-work-filter-close]'))filterDialog?.close();
    });
    page.addEventListener('submit',async event=>{const form=event.target.closest('.wm-toolbar,.wm-metadata-filters,.wm-scope-filters,.wm-system-filter,[data-server-paging] > form');if(!form)return;event.preventDefault();try{await refreshList(filterUrl(form),true);if(form.closest('.wm-filter-dialog')){filterDialog.dataset.applied='true';filterDialog.close();}}catch(error){listError(error);}});
    page.addEventListener('change',event=>{
        if(!event.target.matches('.wm-toolbar select,.wm-toolbar input:not([type="hidden"]),.wm-search input[form="wmTaskFilterForm"]'))return;
        const form=event.target.form, preset=form.elements.namedItem('datePreset');
        if(!preset){if(!form.closest('.wm-filter-dialog'))refreshList(filterUrl(form),true).catch(listError);return;}
        if(['fromDate','toDate'].includes(event.target.name))preset.value='custom';
        const start=form.elements.namedItem('fromDate'),end=form.elements.namedItem('toDate');
        end.setCustomValidity(preset.value==='custom' && start.value && end.value && start.value>end.value
            ?'Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.':'');
        if(form.closest('.wm-filter-dialog'))return;
        if(!form.reportValidity())return;
        const url=filterUrl(form);
        if(['fromDate','toDate','datePreset'].includes(event.target.name))url.searchParams.delete('date');
        refreshList(url,true).catch(listError);
    });
    const groupSaves = new WeakMap();
    async function savePersonalGroup(form) {
        if (!form.reportValidity()) return;
        const pending = groupSaves.get(form);
        if (pending) { pending.again = true; return; }
        const state = { again: false }; groupSaves.set(form,state);
        let status = form.querySelector('.wm-group-save-status');
        if (!status) { status=document.createElement('span');status.className='wm-group-save-status small';status.setAttribute('role','status');form.append(status); }
        status.textContent='Đang lưu…';
        try {
            const response=await fetch(form.action,{method:'POST',body:new FormData(form),credentials:'same-origin',headers:{'X-Work-Ajax':'1'}});
            if (!response.ok || response.redirected || !(response.headers.get('content-type')||'').includes('application/json')) throw new Error(await messageFrom(response,'Không thể lưu nhóm.'));
            const saved=await response.json();
            if (form.classList.contains('wm-group-autosave')) {
                form.elements.namedItem('rowVersion').value=saved.rowVersion;
                status.textContent='Đã lưu';
                const group=page.querySelector('[data-personal-group="'+saved.id+'"]');
                if(group)group.open=!form.elements.namedItem('isCollapsed').checked;
                await refreshList().catch(listError);
            } else {
                const response=await fetch(page.dataset.listUrl||location.href,{credentials:'same-origin',cache:'no-store'});
                if(!response.ok || response.redirected)throw new Error('Đã tạo nhóm nhưng chưa cập nhật được danh sách.');
                const doc=new DOMParser().parseFromString(await response.text(),'text/html');
                const next=doc.querySelector('#wmGroupTools');if(!next)throw new Error('Không thể cập nhật nhóm.');
                next.open=true;page.querySelector('#wmGroupTools').replaceWith(next);
                await refreshList();
            }
        } catch(error) { status.textContent=error.message;state.again=false; }
        finally { groupSaves.delete(form);if(state.again && form.isConnected)savePersonalGroup(form); }
    }
    page.addEventListener('change',event=>{const form=event.target.closest('.wm-group-autosave');if(form)savePersonalGroup(form);});
    page.addEventListener('submit',event=>{const form=event.target.closest('#wmGroupTools form');if(!form || page.dataset.space!=='personal')return;event.preventDefault();savePersonalGroup(form);});
    page.addEventListener('click',event=>{const link=event.target.closest('.wm-role-tabs a,[data-server-paging] a,.wm-view-switch a,.wm-calendar-toolbar a,.wm-summary a');if(link){event.preventDefault();const url=link.closest('.wm-summary')?filterUrl(page.querySelector('.wm-toolbar')):new URL(link.href);for(const key of ['groupBy','fromDate','toDate','datePreset'])url.searchParams.set(key,page.querySelector('.wm-toolbar')?.elements.namedItem(key)?.value||'');if(link.closest('.wm-summary'))url.searchParams.set('status',new URL(link.href).searchParams.get('status')||'');refreshList(url,true).catch(listError);}});
    function messageFrom(response, fallback) { return response.text().then(text => text && !text.trimStart().startsWith('<') ? text : fallback); }
    page.addEventListener('click', async event => {
        const deleteButton = event.target.closest('.wm-delete-button');
        if (deleteButton) {
            if (!confirm('Xóa công việc này? Công việc sẽ được lưu trữ và giữ lịch sử.')) return;
            deleteButton.disabled = true;
            const data = new FormData(); data.set('id', deleteButton.dataset.taskId); data.set('rowVersion', deleteButton.closest('.wm-task-row')?.dataset.version || '');
            data.set('__RequestVerificationToken', token());
            try {
                const response = await fetch(page.dataset.deleteUrl, { method: 'POST', body: data, credentials: 'same-origin', headers: { 'X-Work-Ajax': '1' } });
                if (!response.ok) throw new Error(await messageFrom(response, 'Không thể xóa công việc.'));
                await refreshList();
            } catch (error) { alert(error.message); deleteButton.disabled = false; }
            return;
        }
        const row = event.target.closest('.wm-task-row');
        if (row && !event.target.closest('a,button,input,select,textarea,form')) row.querySelector('.wm-open-detail')?.click();
    });
    document.querySelector('.wm-heading a[href="#wmGroupTools"]')?.addEventListener('click', event => {
        event.preventDefault();
        const tools = page.querySelector('.wm-group-tools');
        if (tools) { tools.open = true; tools.scrollIntoView({ block: 'nearest' }); tools.querySelector('input[name="Name"]')?.focus(); }
    });

    let statusMenu, statusBusy=false;
    function dismissStatus(){statusMenu?.remove();statusMenu=null;}
    function statusFields(previous,next){
        const reason=['Blocked','OnHold','Cancelled'].includes(next)||previous==='PendingReview'&&next==='InProgress';
        const rating=previous==='PendingReview'&&next==='Completed';
        if(!reason&&!rating)return Promise.resolve({note:'',rating:''});
        return new Promise(resolve=>{
            const dialog=document.createElement('dialog');dialog.className='wm-status-dialog';
            const form=document.createElement('form');form.method='dialog';
            const heading=document.createElement('h3');heading.textContent=statusNames[next];form.append(heading);
            const note=document.createElement('textarea');note.maxLength=1000;note.required=reason;note.placeholder=reason?'Nhập lý do':'Nhận xét (tùy chọn)';note.className='form-control mb-2';note.setAttribute('aria-label',note.placeholder);
            const stars=document.createElement('select');stars.className='form-select mb-2';stars.required=rating;stars.setAttribute('aria-label','Đánh giá chất lượng');stars.add(new Option('Chọn 1–5 sao',''));for(let i=1;i<=5;i++)stars.add(new Option(i+' sao',i));
            if(rating)form.append(stars);form.append(note);
            const save=document.createElement('button');save.className='btn btn-danger';save.textContent='Xác nhận';save.value='save';
            const cancel=document.createElement('button');cancel.type='button';cancel.className='btn btn-light';cancel.textContent='Hủy';cancel.onclick=()=>dialog.close('cancel');form.append(save,cancel);dialog.append(form);document.body.append(dialog);
            dialog.addEventListener('close',()=>{const result=dialog.returnValue==='save'?{note:note.value,rating:rating?stars.value:''}:null;dialog.remove();resolve(result);},{once:true});dialog.showModal();
        });
    }
    async function changeTaskStatus(id,version,previous,next,custom='',inDetail=false){
        if(statusBusy){alert('Đang lưu trạng thái, vui lòng chờ.');return;}
        if(!id||!version){alert('Thiếu thông tin công việc. Vui lòng tải lại trang.');return;}
        if(inDetail&&!confirmLeave())return;
        statusBusy=true;
        try{
            const fields=await statusFields(previous,next);if(!fields)return;
            const data=new FormData();data.set('Id',id);data.set('RowVersion',version);data.set('Status',next);data.set('CustomStatusId',custom);data.set('Note',fields.note);data.set('Rating',fields.rating);data.set('__RequestVerificationToken',token());
            const response=await fetch(page.dataset.statusUrl,{method:'POST',body:data,credentials:'same-origin',headers:{'X-Work-Ajax':'1'}});
            if(!response.ok)throw new Error(await messageFrom(response,'Không thể đổi trạng thái. Kiểm tra quyền và điều kiện nghiệp vụ.'));
            if(response.redirected || !(response.headers.get('content-type')||'').includes('application/json')){
                const raw=await response.text();
                const doc=new DOMParser().parseFromString(raw,'text/html');
                const message=doc.querySelector('.validation-summary-errors,.alert-danger,.field-validation-error')?.textContent?.trim();
                console.error('ChangeStatus unexpected response',{status:response.status,url:response.url,redirected:response.redirected,contentType:response.headers.get('content-type')});
                throw new Error(message || 'Đổi trạng thái chưa được xác nhận (HTTP '+response.status+', '+new URL(response.url,location.origin).pathname+'). Kiểm tra request ChangeStatus trong Network.');
            }
            const saved=await response.json();
            if(saved.status!==next)throw new Error('Máy chủ chưa xác nhận trạng thái '+statusNames[next]+'.');
            if(inDetail&&!panel.hidden){
                const serial=sequence, url=detailUrl;
                const response=await fetch(url,{headers:{'X-Work-Panel':'1'},credentials:'same-origin',cache:'no-store'});
                if(!response.ok || response.redirected && response.url.includes('/Account/'))throw new Error('Đã lưu trạng thái nhưng chưa cập nhật được chi tiết.');
                const template=document.createElement('template');template.innerHTML=await response.text();
                if(serial===sequence&&!panel.hidden){
                    const active=body.querySelector('.wm-detail-tabs a.active')?.getAttribute('href')||'#wm-overview';
                    const scroll=panel.scrollTop;
                    template.content.querySelectorAll('.wm-detail-tabs a').forEach(a=>{a.classList.toggle('active',a.getAttribute('href')===active);a.setAttribute('aria-current',String(a.getAttribute('href')===active));});
                    template.content.querySelectorAll('.wm-detail-section').forEach(section=>section.hidden='#'+section.id!==active);
                    body.replaceChildren(template.content);panel.scrollTop=scroll;
                    document.dispatchEvent(new Event('work-task-panel-updated'));
                }
            }
            await refreshList();
        }catch(error){alert(error.message);}finally{statusBusy=false;}
    }
    document.addEventListener('click',event=>{
        const button=event.target.closest('.wm-status-button');
        if(!button){if(!event.target.closest('.wm-status-menu'))dismissStatus();return;}
        if(!page.contains(button)&&!panel.contains(button))return;
        event.preventDefault();dismissStatus();
        const previous=button.dataset.status;
        const choices=button.dataset.choices!==undefined?button.dataset.choices.split(',').filter(Boolean):statusChoices[previous]||[];
        if(!choices.length)return;
        const menu=document.createElement('div');menu.className='wm-status-menu';statusMenu=menu;
        const rect=button.getBoundingClientRect();const anchorLeft=button.closest('.wm-detail-toolbar')?rect.right-210:rect.left;menu.style.left=Math.max(8,Math.min(anchorLeft,innerWidth-220))+'px';menu.style.top=Math.max(8,Math.min(rect.bottom+4,innerHeight-choices.length*36-16))+'px';
        for(const next of choices){const item=document.createElement('button');item.type='button';item.textContent=statusNames[next];item.className='status-'+next.toLowerCase();item.onclick=()=>{dismissStatus();changeTaskStatus(button.dataset.taskId,button.dataset.version||button.closest('.wm-task-row')?.dataset.version||'',previous,next,'',panel.contains(button));};menu.append(item);}
        document.body.append(menu);menu.querySelector('button')?.focus({preventScroll:true});
    });
    document.addEventListener('keydown',event=>{if(event.key==='Escape'&&statusMenu){dismissStatus();event.stopImmediatePropagation();}},true);
    window.addEventListener('resize',dismissStatus);
    document.addEventListener('scroll',event=>{if(statusMenu && !statusMenu.contains(event.target instanceof Node?event.target:null))dismissStatus();},true);

    function setupKanban() {
    const kanban = page.querySelector('.wm-kanban');
    if (kanban && kanban.dataset.bound!=='true') {
        kanban.dataset.bound='true';
        let dragged, statusPosting=false;
        kanban.querySelectorAll('.wm-kanban-card').forEach(card => {
            if(card.dataset.readOnly === 'true') return;
            card.draggable = true;
            card.addEventListener('dragstart', event => { dragged = card; event.dataTransfer.effectAllowed = 'move'; event.dataTransfer.setData('text/plain', card.dataset.taskId); });
            card.addEventListener('dragend', () => { dragged = null; kanban.querySelectorAll('.wm-kanban-column').forEach(column => column.classList.remove('wm-drop-target')); });
        });
        kanban.querySelectorAll('.wm-kanban-column').forEach(column => {
            column.addEventListener('dragover', event => { if (!dragged) return; event.preventDefault(); column.classList.add('wm-drop-target'); });
            column.addEventListener('dragleave', () => column.classList.remove('wm-drop-target'));
            column.addEventListener('drop', async event => {
                event.preventDefault(); column.classList.remove('wm-drop-target');
                if (statusPosting || !dragged || dragged.closest('.wm-kanban-column') === column) return;
                const status = column.dataset.status;
                if (!status) return;
                const previousStatus=dragged.dataset.status || dragged.closest('.wm-kanban-column')?.dataset.status;
                statusPosting=true;
                try{await changeTaskStatus(dragged.dataset.taskId,dragged.dataset.version||'',previousStatus,status,column.dataset.customStatusId||'');}
                finally { statusPosting=false; }
            });
        });
    }
    }
    setupKanban();
    document.addEventListener('work-list-refreshed', setupKanban);
    let previousFocus, detailUrl='', sequence=0, requestController;
    const breadcrumb=[];
    function showBreadcrumb(){const nav=body.querySelector('.wm-detail-breadcrumb');if(!nav)return;nav.replaceChildren();for(const item of breadcrumb){const link=document.createElement('a');link.className='wm-open-detail';link.href=item.url;link.textContent=item.title;nav.append(link,document.createTextNode(' / '));}}
    const hasUnsaved=()=>[...body.querySelectorAll('form')].some(form=>form.dataset.dirty==='true');
    function confirmLeave(){return !hasUnsaved() || confirm('Có nội dung chưa lưu. Tiếp tục rời nội dung đang sửa?');}
    function close(updateHistory=true){
        if(!confirmLeave())return false;
        ++sequence;requestController?.abort();panel.hidden=true;backdrop.hidden=true;body.replaceChildren();document.body.classList.remove('wm-panel-open');
        if(updateHistory)history.replaceState(null,'',page.dataset.listUrl || location.pathname+location.search);
        previousFocus?.focus();return true;
    }
    async function render(url,edit=false,push=true){
        const serial=++sequence;requestController?.abort();requestController=new AbortController();
        panel.hidden=false;backdrop.hidden=false;document.body.classList.add('wm-panel-open');body.innerHTML='<div class="wm-detail-loading" role="status" aria-label="Đang tải công việc"><span class="wm-detail-spinner" aria-hidden="true"></span></div>';
        const response=await fetch(url,{headers:{'X-Work-Panel':'1'},credentials:'same-origin',cache:'no-store',signal:requestController.signal});
        if(!response.ok || response.redirected && response.url.includes('/Account/'))throw new Error('Không thể mở công việc. Kiểm tra quyền hoặc tải lại trang.');
        const html=await response.text();if(serial!==sequence)return;
        body.innerHTML=html;detailUrl=body.querySelector('[data-detail-url]')?.dataset.detailUrl || detailUrl;
        if(!edit)detailUrl=url;
        if(push)history.pushState({wmDetailUrl:url,wmDetailEdit:edit},'',page.dataset.listUrl || location.pathname+location.search);
        body.querySelector('.wm-detail-tabs a.active')?.click();
        showBreadcrumb();panel.scrollTop=0;document.dispatchEvent(new Event('work-task-panel-updated'));document.getElementById('wmCloseDetail')?.focus();
    }
    document.getElementById('wmCloseDetail')?.addEventListener('click',()=>close());
    for(const name of ['input','change'])body.addEventListener(name,event=>{const form=event.target.closest('form');if(form)form.dataset.dirty='true';});
    backdrop.addEventListener('click',()=>close());
    document.addEventListener('keydown',event=>{if(event.key==='Escape' && !panel.hidden && !document.querySelector('.modal.show,dialog[open]'))close();});
    window.addEventListener('beforeunload',event=>{if(hasUnsaved()){event.preventDefault();event.returnValue='';}});
    document.addEventListener('click',async event=>{
        const link=event.target.closest('.wm-open-detail,.wm-edit-task');if(!link || !page.contains(link) && !panel.contains(link))return;
        event.preventDefault();if(!confirmLeave())return;
        if(panel.contains(link)&&!link.closest('.wm-detail-breadcrumb')){const title=body.querySelector('.wm-detail-heading h1')?.textContent;if(title&&detailUrl&&!breadcrumb.some(item=>item.url===detailUrl))breadcrumb.push({url:detailUrl,title});}else if(link.closest('.wm-detail-breadcrumb')){const index=breadcrumb.findIndex(item=>item.url===link.href);if(index>=0)breadcrumb.splice(index);}else breadcrumb.length=0;
        previousFocus=link;if(page.hasAttribute('data-schedule-details'))page.dataset.listUrl=location.pathname+location.search;else page.dataset.listUrl ||= location.pathname+location.search;
        try{await render(link.href,link.classList.contains('wm-edit-task'));const target=link.dataset.detailTab;if(target)[...body.querySelectorAll('.wm-detail-tabs a,.wm-report-config-open')].find(item=>item.getAttribute('href')===target)?.click();}catch(error){if(error.name!=='AbortError')body.textContent=error.message;}
    });
    body.addEventListener('click',event=>{
        const row=event.target.closest('.wm-subtree-node > summary');
        if(row){
            const toggle=event.target.closest('.wm-subtree-toggle');
            if(toggle){event.preventDefault();const node=row.parentElement;node.open=!node.open;toggle.setAttribute('aria-expanded',String(node.open));return;}
            if(!event.target.closest('a,button,input,select,textarea')){event.preventDefault();row.querySelector('.wm-open-detail')?.click();return;}
        }
        const shortcut=event.target.closest('.wm-items-link');if(shortcut){event.preventDefault();body.querySelector('.wm-detail-tabs a[href="#wm-items"]')?.click();return;}
        const tab=event.target.closest('.wm-detail-tabs a,.wm-report-config-open');if(!tab)return;
        event.preventDefault();
        const target=tab.getAttribute('href');
        const sections=[...body.querySelectorAll('.wm-detail-section')];
        if(!sections.some(section=>'#'+section.id===target))return;
        body.querySelectorAll('.wm-detail-tabs a').forEach(a=>{a.classList.toggle('active',a===tab);a.setAttribute('aria-current',a===tab?'true':'false');});
        sections.forEach(section=>{section.hidden='#'+section.id!==target;});
        panel.scrollTop=0;
    });
    panel.addEventListener('submit',async event=>{
        const form=event.target.closest('form');if(!form || form.method.toLowerCase()!=='post' || form.matches('.wm-quick-form') || event.defaultPrevented)return;
        event.preventDefault();if(form.dataset.submitting==='true')return;
        if(form.dataset.confirm && !confirm(form.dataset.confirm))return;
        if([...body.querySelectorAll('form')].some(other=>other!==form && other.dataset.dirty==='true') && !confirm('Có biểu mẫu khác chưa lưu. Chỉ lưu biểu mẫu này?'))return;
        form.dataset.submitting='true';const payload=new FormData(form);if(event.submitter?.name)payload.set(event.submitter.name,event.submitter.value);
        const controls=[...body.querySelectorAll('input,select,textarea,button')].map(control=>({control,disabled:control.disabled}));controls.forEach(item=>item.control.disabled=true);
        const oldTab=body.querySelector('.wm-detail-tabs a.active')?.getAttribute('href');
        try{
            const response=await fetch(form.action,{method:'POST',body:payload,credentials:'same-origin',headers:{'X-Work-Ajax':'1'}});
            if(!response.ok){
                let message=response.status===409?'Dữ liệu đã thay đổi ở phiên khác. Nội dung đang nhập được giữ lại; hãy tải lại dữ liệu và đối chiếu.':'Không thể lưu thay đổi. Kiểm tra quyền, dữ liệu và phiên bản.';
                if((response.headers.get('content-type')||'').includes('application/json')){const data=await response.json();if(data.errors)message=Object.values(data.errors).flat().join(' ');}
                else{const text=await response.text();if(text && !text.trimStart().startsWith('<'))message=text;}
                throw new Error(message);
            }
            if(response.redirected && response.url.includes('/Account/'))throw new Error('Phiên đăng nhập đã hết hạn. Nội dung chưa bị xóa.');
            form.dataset.dirty='false';
            if(form.classList.contains('wm-delete-form')){body.querySelectorAll('form').forEach(f=>f.dataset.dirty='false');close();await refreshList();return;}
            const id=form.querySelector('[name="Id"],[name="id"],[name="TaskId"],[name="taskId"]')?.value;
            const url=detailUrl || new URL(`${page.dataset.detailUrl}/${encodeURIComponent(id)}`,location.origin).href;
            if(oldTab==='#wm-items'||oldTab==='#wm-overview'){
                const currentSequence=sequence;
                const scrollTop=panel.scrollTop;
                const response=await fetch(url,{headers:{'X-Work-Panel':'1'},credentials:'same-origin',cache:'no-store'});
                if(!response.ok || response.redirected && response.url.includes('/Account/'))throw new Error('Đã lưu checklist nhưng chưa cập nhật được giao diện. Vui lòng tải lại.');
                const template=document.createElement('template');template.innerHTML=await response.text();
                if(currentSequence!==sequence || panel.hidden)return;
                const activeTab=body.querySelector('.wm-detail-tabs a.active')?.getAttribute('href') || oldTab;
                const tabs=[...template.content.querySelectorAll('.wm-detail-tabs a')];
                const sections=[...template.content.querySelectorAll('.wm-detail-section')];
                if(!tabs.some(a=>a.getAttribute('href')===activeTab)||!sections.some(section=>'#'+section.id===activeTab))throw new Error('Đã lưu nhưng không thể cập nhật chi tiết. Vui lòng tải lại.');
                tabs.forEach(a=>{const active=a.getAttribute('href')===activeTab;a.classList.toggle('active',active);a.setAttribute('aria-current',active?'true':'false');});
                sections.forEach(section=>{section.hidden='#'+section.id!==activeTab;});
                if(oldTab==='#wm-items'){const target=body.querySelector('#wm-items'),next=template.content.querySelector('#wm-items');const expanded=[...target.querySelectorAll('.wm-items-block')].map(d=>d.open);target.replaceChildren(...next.childNodes);target.querySelectorAll('.wm-items-block').forEach((d,i)=>d.open=expanded[i]??true);for(const selector of ['.wm-item-summary','.wm-detail-facts','.wm-progress-editor','.wm-progress-value','.wm-detail-header-summary','.wm-detail-tabs a[href="#wm-items"] .wm-tab-count']){const current=body.querySelector(selector),fresh=template.content.querySelector(selector);if(current&&fresh)current.replaceWith(fresh);}const version=template.content.querySelector('input[name="RowVersion"]')?.value;if(version)body.querySelectorAll('input[name="RowVersion"],input[name="rowVersion"]').forEach(input=>input.value=version);}else body.replaceChildren(template.content);
                showBreadcrumb();panel.scrollTop=scrollTop;
                document.dispatchEvent(new Event('work-task-panel-updated'));
                await refreshList();
                return;
            }
            await render(url,false,false);history.replaceState({wmDetailUrl:url,wmDetailEdit:false},'',page.dataset.listUrl || location.pathname+location.search);await refreshList();
            if(oldTab){const link=[...body.querySelectorAll('.wm-detail-tabs a')].find(a=>a.getAttribute('href')===oldTab);link?.click();}
            const notice=document.createElement('div');notice.className='alert alert-success mx-3 mt-2 py-2';notice.textContent='Đã lưu thay đổi.';body.prepend(notice);
        }catch(error){
            const box=document.createElement('div');box.className='alert alert-danger';box.setAttribute('role','alert');box.textContent=error.message;form.prepend(box);
        }finally{controls.forEach(item=>{if(item.control.isConnected)item.control.disabled=item.disabled;});delete form.dataset.submitting;}
    });
    function restoreDetail(state){
        if(!state?.wmDetailUrl)return;
        const url=new URL(state.wmDetailUrl,location.origin);
        if(url.origin!==location.origin)return;
        render(url.href,!!state.wmDetailEdit,false).catch(error=>{if(error.name!=='AbortError')body.textContent=error.message;});
    }
    window.addEventListener('popstate',()=>{
        if(!panel.hidden && !close(false)){
            if(detailUrl)history.pushState({wmDetailUrl:detailUrl,wmDetailEdit:false},'',page.dataset.listUrl || location.pathname+location.search);
            return;
        }
        if(history.state?.wmDetailUrl)restoreDetail(history.state);else refreshList(location.href,false,true).catch(listError);
    });
    document.addEventListener('work-child-created',async event=>{
        if(panel.hidden || body.querySelector('.wm-detail')?.dataset.taskId!==event.detail.parentId)return;
        const serial=sequence;
        try{
            const response=await fetch(detailUrl,{headers:{'X-Work-Panel':'1'},credentials:'same-origin',cache:'no-store'});
            if(!response.ok||response.redirected)throw new Error('Đã tạo công việc con nhưng chưa cập nhật được hạng mục.');
            const doc=new DOMParser().parseFromString(await response.text(),'text/html');
            if(serial!==sequence||panel.hidden)return;
            for(const selector of ['#wm-subtasks','#wm-checklist','.wm-item-summary','.wm-detail-facts','.wm-progress-value','.wm-detail-header-summary','.wm-detail-tabs a[href="#wm-items"] .wm-tab-count']){
                const current=body.querySelector(selector),next=doc.querySelector(selector);
                if(current&&next)current.replaceWith(next);
            }
            const version=doc.querySelector('input[name="RowVersion"]')?.value;
            if(version)body.querySelectorAll('input[name="RowVersion"],input[name="rowVersion"]').forEach(input=>input.value=version);
            document.dispatchEvent(new Event('work-task-panel-updated'));
        }catch(error){listError(error);}
    });
    restoreDetail(history.state);
})();

document.addEventListener('input',event=>{const input=event.target;if(!input.matches('.wm-progress-slider,.wm-progress-number'))return;const form=input.closest('form');const slider=form?.querySelector('.wm-progress-slider');const number=form?.querySelector('.wm-progress-number');if(!slider||!number)return;if(input===slider){number.value=slider.value;}else if(number.validity.valid && number.value!==''){slider.value=number.value;}slider.style.setProperty('--wm-progress',slider.value+'%');});
