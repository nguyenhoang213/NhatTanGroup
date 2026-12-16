(() => {
    const page = document.querySelector('.wm-page');
    const modalElement = document.getElementById('wmCreateModal');
    const modalBody = document.getElementById('wmCreateBody');
    const template = document.getElementById('wmQuickTemplate');
    if (!page || !modalElement || !modalBody || !template || !window.bootstrap) return;
    const modal = bootstrap.Modal.getOrCreateInstance(modalElement);
    const listUrl = location.pathname + location.search;
    let lastCreateUrl = '';
    let searchTimer;

    function employeeSearch(input, assignee, reviewer) {
        input.addEventListener('input', () => {
            clearTimeout(searchTimer);
            searchTimer = setTimeout(async () => {
                try {
                    const response = await fetch(`${input.dataset.url}${input.dataset.url.includes('?') ? '&' : '?'}q=${encodeURIComponent(input.value.trim())}`, { credentials: 'same-origin' });
                    if (!response.ok) return;
                    const people = await response.json();
                    const selected = assignee.value;
                    assignee.replaceChildren(...people.map(person => new Option(`${person.name} (${person.code}) · ${person.department ?? ''} · ${person.branch ?? ''}`, person.id)));
                    if ([...assignee.options].some(option => option.value === selected)) assignee.value = selected;
                    if (reviewer) {
                        const reviewSelected = reviewer.value;
                        reviewer.replaceChildren(new Option('Người giao', ''), ...people.map(person => new Option(`${person.name} (${person.code})`, person.id)));
                        if ([...reviewer.options].some(option => option.value === reviewSelected)) reviewer.value = reviewSelected;
                    }
                } catch { /* Keep the current selection when search is unavailable. */ }
            }, 250);
        });
    }

    async function refreshList(){ await window.refreshWorkList(); }

    async function submit(form, continueCreating) {
        if(form.matches('[data-work-composer]') && !window.workComposer.prepare(form))return false;
        const quickGroup = form.classList.contains('wm-quick-form') ? (form.querySelector('[name="Space"]')?.value === 'shared' ? form.querySelector('[name="WorkGroupId"]')?.value : form.querySelector('[name="PersonalGroupId"]')?.value) : null;
        const quickParent = form.classList.contains('wm-quick-form') ? form.querySelector('[name="ParentTaskId"]')?.value : null;
        const errorBox = form.querySelector('.wm-quick-error') || form.querySelector('[data-valmsg-summary]');
        if (form.dataset.submitting === 'true') return false;
        form.dataset.submitting = 'true';
        const payload=new FormData(form);if(form.matches('[data-work-composer]'))window.workComposer.appendFiles(form,payload);
        const controls=[...form.elements].filter(item=>'disabled' in item).map(item=>({item,disabled:item.disabled}));
        controls.forEach(control=>control.item.disabled=true);
        if (errorBox) errorBox.textContent = '';
        form.querySelectorAll('[data-valmsg-for]').forEach(item => item.textContent = '');
        try {
            const response = await fetch(form.action, { method: 'POST', body: payload, headers: { 'X-Work-Ajax': '1' }, credentials: 'same-origin' });
            if (!response.ok) {
                let message = 'Không thể tạo công việc. Kiểm tra quyền và dữ liệu nhập.';
                const type = response.headers.get('content-type') || '';
                if (type.includes('application/json')) {
                    const data = await response.json();if(form.matches('[data-work-composer]'))window.workComposer.showError(form,data);
                    if (data.errors) {
                        for (const [field, errors] of Object.entries(data.errors)) {
                            const target = [...form.querySelectorAll('[data-valmsg-for]')].find(item => item.dataset.valmsgFor === field);
                            if (target) target.textContent = errors.join(' ');
                            const input=form.elements[field];
                            if(input){input.setCustomValidity?.(errors.join(' '));input.dispatchEvent(new Event('invalid'));input.focus();}
                        }
                        message = Object.values(data.errors).flat().join(' ');
                    }
                } else if (response.status === 400) message = await response.text();
                throw new Error(message);
            }
            if (!(response.headers.get('content-type') || '').includes('application/json')) throw new Error('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.');
            const created=await response.json();
            form.dataset.dirty='false';
            await refreshList();
            if(form.elements.ParentTaskId?.value){document.dispatchEvent(new CustomEvent('work-child-created',{detail:{parentId:form.elements.ParentTaskId.value}}));}
            if (quickGroup !== null && continueCreating) {
                const buttons = [...page.querySelectorAll('.wm-quick-add')];
                const target = buttons.find(item => quickParent ? item.dataset.parentId === quickParent : (item.dataset.groupId || item.dataset.workGroupId || '') === quickGroup && !item.dataset.parentId);
                if (target) target.after(form);
            }
            if (continueCreating) {
                form.querySelector('[name="RequestId"]').value = crypto.randomUUID();
                form.querySelector('[name="Title"]').value = '';
                form.querySelector('[name="Title"]').focus();
                if (errorBox) errorBox.textContent = 'Đã tạo công việc.';
            } else if (modalElement.contains(form)) modal.hide();
            else form.remove();
            return true;
        } catch (error) {
            if (errorBox) errorBox.textContent = error.message;
            else { const box = document.createElement('div'); box.className = 'alert alert-danger m-3'; box.textContent = error.message; form.prepend(box); }
            return false;
        } finally {
            form.dataset.submitting = 'false';
            controls.forEach(control=>control.item.disabled=control.disabled);
            if(continueCreating && form.isConnected)form.querySelector('[name="Title"]')?.focus();
        }
    }

    modalElement.addEventListener('hide.bs.modal',event=>{
        const form=modalBody.querySelector('form');if(form?.matches('.wm-copy-form'))return;if(form?.dataset.dirty==='true' && !confirm('Có nội dung chưa lưu. Đóng biểu mẫu tạo công việc?'))event.preventDefault();
    });
    modalElement.addEventListener('hidden.bs.modal',()=>modalBody.replaceChildren());
    modalElement.addEventListener('input',event=>{const form=event.target.closest('form');if(form)form.dataset.dirty='true';});
    document.addEventListener('input', event => {
        if (event.target.closest('#workCreateForm,.wm-quick-form')) event.target.setCustomValidity?.('');
    });
    modalElement.addEventListener('change',async event=>{
        const select=event.target.closest('.wm-create-workspace');if(!select)return;
        const form=select.closest('form');if(form.dataset.submitting==='true')return;
        const fields=['Title','Description','StartAt','DueAt','Priority'];const values=Object.fromEntries(fields.map(key=>[key,form.elements[key]?.value]));
        const controls=[...form.elements].filter(item=>'disabled' in item).map(item=>({item,disabled:item.disabled}));controls.forEach(control=>control.item.disabled=true);
        const url=new URL(select.dataset.createUrl,location.origin);if(select.value){url.searchParams.set('workspaceId',select.value);url.searchParams.set('space','shared');}
        try{
            const response=await fetch(url,{headers:{'X-Work-Modal':'1'},credentials:'same-origin'});if(!response.ok)throw new Error('Không thể tạo trong không gian này. Nội dung hiện tại được giữ lại.');
            const markup=await response.text();
            if(!new DOMParser().parseFromString(markup,'text/html').querySelector('#workCreateForm'))throw new Error('Phiên đăng nhập đã hết hạn hoặc biểu mẫu không hợp lệ. Nội dung hiện tại được giữ lại.');
            modalBody.innerHTML=markup;
            window.workPeoplePicker?.mount(modalBody);
            const next=modalBody.querySelector('form');for(const [key,value] of Object.entries(values))if(next.elements[key] && value!=null)next.elements[key].value=value;
            if(form.matches('[data-work-composer]'))window.workComposer.transfer(form,next);next.dataset.dirty='true';lastCreateUrl=url.pathname+url.search;
            employeeSearch(next.querySelector('#employeeSearch'),next.querySelector('#AssignedToEmployeeId'),next.querySelector('#ReviewerEmployeeId'));
        }catch(reason){select.value=form.elements.WorkspaceId.value;const message=document.createElement('div');message.className='alert alert-danger';message.textContent=reason.message;form.prepend(message);}
        finally{controls.forEach(control=>control.item.disabled=control.disabled);}
    });
    document.addEventListener('click', async event => {
        const create = event.target.closest('.wm-create-open');
        if (create) {
            event.preventDefault();
            lastCreateUrl = create.dataset.createUrl || create.href;
            modalBody.textContent = 'Đang tải biểu mẫu…';
            modal.show();
            try {
                const response = await fetch(lastCreateUrl, { headers: { 'X-Work-Modal': '1' }, credentials: 'same-origin' });
                if (!response.ok || response.redirected) throw new Error('Không thể tải biểu mẫu tạo công việc.');
                modalBody.innerHTML = await response.text();
                window.workPeoplePicker?.mount(modalBody);
                const form = modalBody.querySelector('#workCreateForm,.wm-copy-form');
                if(!form)throw new Error('Biểu mẫu không hợp lệ. Vui lòng tải lại.');
                if(form.matches('.wm-copy-form'))document.dispatchEvent(new Event('work-tools-updated'));
                else employeeSearch(form.querySelector('#employeeSearch'), form.querySelector('#AssignedToEmployeeId'), form.querySelector('#ReviewerEmployeeId'));
                form.querySelector('[name="Title"]')?.focus();
            } catch (error) { modalBody.textContent = error.message; }
            return;
        }
        const add = event.target.closest('.wm-quick-add');
        if (add) {
            const host = add.closest('.wm-task-row') || add.closest('.wm-group') || add.closest('.wm-detail-section');
            if (!host) return;
            const existing = add.nextElementSibling?.matches('.wm-quick-form') ? add.nextElementSibling : null;
            if (existing) { existing.querySelector('[name="Title"]')?.focus(); return; }
            const form = template.content.firstElementChild.cloneNode(true);
            form.querySelector('[name="DueAt"]').value = new Date(Date.now() + 7 * 3600000).toISOString().slice(0, 10) + 'T23:59';
            form.querySelector('[name="RequestId"]').value = crypto.randomUUID();
            form.querySelector('[name="PersonalGroupId"]').value = add.dataset.groupId || '';
            form.querySelector('[name="WorkGroupId"]').value = add.dataset.workGroupId || '';
            form.querySelector('[name="ParentTaskId"]').value = add.dataset.parentId || '';
            if (add.dataset.parentId) {
                form.querySelector('[name="WorkspaceId"]').value = add.dataset.workspaceId || '';
                form.querySelector('[name="Space"]').value = add.dataset.workspaceId ? 'shared' : 'personal';
                form.querySelector('[name="PersonalGroupId"]').value = '';
                form.querySelector('[name="WorkGroupId"]').value = '';
            }
            const input = form.querySelector('.wm-quick-search');
            const url = new URL(input.dataset.url, location.origin);
            if(form.querySelector('[name="WorkspaceId"]').value) url.searchParams.set('workspaceId',form.querySelector('[name="WorkspaceId"]').value);
            input.dataset.url = url.pathname + url.search;
            employeeSearch(form.querySelector('.wm-quick-search'), form.querySelector('[name="AssignedToEmployeeId"]'));
            add.after(form);
            form.querySelector('[name="Title"]').focus();
            return;
        }
        const cancel = event.target.closest('.wm-quick-cancel');
        if (cancel) cancel.closest('form')?.remove();
    });
    document.addEventListener('keydown', event => {
        const form = event.target.closest('.wm-quick-form');
        if (!form) return;
        if (event.key === 'Escape') { event.preventDefault(); form.remove(); }
        if (event.key === 'Enter' && event.target.matches('[name="Title"]')) { event.preventDefault(); form.dataset.continueOnSubmit = 'true'; form.requestSubmit(); }
    });
    document.addEventListener('submit', event => {
        const form = event.target.closest('.wm-quick-form');
        if (!form) return;
        event.preventDefault();
        const continueCreating = form.dataset.continueOnSubmit === 'true';
        delete form.dataset.continueOnSubmit;
        submit(form, continueCreating);
    });
    modalElement.addEventListener('submit', event => {
        const form = event.target.closest('#workCreateForm');
        if (!form) return;
        event.preventDefault();
        submit(form, event.submitter?.value === 'continue');
    });
})();
