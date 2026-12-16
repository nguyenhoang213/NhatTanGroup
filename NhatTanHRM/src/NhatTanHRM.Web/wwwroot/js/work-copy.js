(() => {
    const mounted = new WeakSet();
    let sequence = 0;
    function bindEditor(form) {
        if (!form?.matches('[data-copy-composer]')) return;
        const blueprint = JSON.parse(form.querySelector('[data-copy-blueprint]').textContent);
        if(!window.workCopyComposerLoad)throw new Error('Chưa tải được bộ soạn thảo công việc. Hãy tải lại trang.');
        window.workCopyComposerLoad(form,blueprint);
        const destination=form.elements.DestinationWorkspaceId;
        function syncDestination(){
            const shared=!!destination.value;
            form.querySelector('[data-copy-shared-group]').hidden=!shared;
            form.querySelector('[data-copy-personal-group]').hidden=shared;
            form.elements.WorkGroupId.disabled=!shared;
            form.elements.PersonalGroupId.disabled=shared;
        }
        destination.addEventListener('change',syncDestination);syncDestination();
        const input=form.querySelector('#employeeSearch');let timer,request=0;
        input?.addEventListener('input',()=>{
            clearTimeout(timer);const current=++request;
            timer=setTimeout(async()=>{
                try{
                    const url=new URL(input.dataset.url,location.origin);url.searchParams.set('q',input.value);
                    if(destination.value)url.searchParams.set('workspaceId',destination.value);else url.searchParams.delete('workspaceId');
                    const response=await fetch(url,{credentials:'same-origin',cache:'no-store'});
                    if(!response.ok || response.redirected)return;
                    const people=await response.json();if(current!==request || !form.isConnected)return;
                    for(const name of ['AssignedToEmployeeId','ReviewerEmployeeId']){
                        const select=form.elements[name];if(!select)continue;
                        const selected=[...select.selectedOptions].map(option=>new Option(option.text,option.value,true,true));
                        const ids=new Set(selected.map(option=>option.value));
                        select.replaceChildren(...selected,...people.filter(person=>!ids.has(String(person.id))).map(person=>new Option(person.name+' · '+person.code,person.id)));
                        if(name==='ReviewerEmployeeId'&&!ids.has(''))select.prepend(new Option('Người giao',''));
                    }
                }catch { /* Keep existing authorized source selections. */ }
            },250);
        });
    }
    function getModal() {
        let node = document.getElementById('wmCreateModal');
        if (!node) {
            node = document.createElement('div');
            node.id = 'wmCreateModal';
            node.className = 'modal fade';
            node.tabIndex = -1;
            node.setAttribute('aria-labelledby', 'wmCreateModalTitle');
            node.innerHTML = '<div class="modal-dialog modal-dialog-centered wm-create-dialog"><div class="modal-content"><div class="modal-body p-0" id="wmCreateBody"></div></div></div>';
            document.body.append(node);
        }
        if (!mounted.has(node)) {
            mounted.add(node);
            node.addEventListener('input', event => {
                const form = event.target.closest('.wm-copy-form');
                if (form) form.dataset.dirty = 'true';
            });
            node.addEventListener('change', event => {
                const form = event.target.closest('.wm-copy-form');
                if (form) form.dataset.dirty = 'true';
            });
            node.addEventListener('hide.bs.modal', event => {
                const form = node.querySelector('.wm-copy-form');
                if (!form) return;
                if (form.dataset.submitting === 'true' && form.dataset.saved !== 'true') { event.preventDefault(); return; }
                if (form.dataset.dirty === 'true' && !confirm('Có nội dung chưa lưu. Đóng biểu mẫu sao chép?')) event.preventDefault();
            });
            node.addEventListener('hidden.bs.modal', () => { sequence++; node.querySelector('#wmCreateBody').replaceChildren(); });
            node.addEventListener('work-copy-saved', async () => {
                bootstrap.Modal.getOrCreateInstance(node).hide();
                window.PageMessages?.show('Đã sao chép công việc.');
                if (window.refreshWorkList) {
                    try { await window.refreshWorkList(); }
                    catch { window.PageMessages?.show('Đã tạo bản sao. Tải lại danh sách để xem công việc mới.'); }
                }
            });
        }
        return node;
    }
    document.addEventListener('click', async event => {
        const link = event.target.closest('.wm-copy-open');
        if (!link || !window.bootstrap) return;
        event.preventDefault();
        const url = new URL(link.href, location.href);
        if (url.origin !== location.origin) return;
        const modal = getModal();
        const body = modal.querySelector('#wmCreateBody');
        const request = ++sequence;
        body.textContent = 'Đang tải biểu mẫu sao chép…';
        bootstrap.Modal.getOrCreateInstance(modal).show();
        try {
            const response = await fetch(url, { headers: { 'X-Work-Modal': '1' }, credentials: 'same-origin', cache: 'no-store' });
            if (!response.ok || response.redirected) throw new Error('Không thể tải công việc nguồn. Kiểm tra quyền truy cập và thử lại.');
            const markup = await response.text();
            if (request !== sequence) return;
            const parsed = new DOMParser().parseFromString(markup, 'text/html');
            if (!parsed.querySelector('.wm-copy-form')) throw new Error('Biểu mẫu sao chép không hợp lệ. Vui lòng tải lại trang.');
            body.innerHTML = markup;
            bindEditor(body.querySelector('.wm-copy-form'));
            document.dispatchEvent(new Event('work-tools-updated'));
            body.querySelector('[name="Title"]')?.focus();
        } catch (error) {
            if (request !== sequence) return;
            body.replaceChildren();
            const message = document.createElement('p');message.className = 'alert alert-danger m-3';message.setAttribute('role', 'alert');message.textContent = error.message;
            const close = document.createElement('button');close.type = 'button';close.className = 'btn btn-light m-3';close.dataset.bsDismiss = 'modal';close.textContent = 'Đóng';
            body.append(message, close);
        }
    });
})();
