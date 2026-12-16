(() => {
    const modalElement = document.getElementById('workspaceModal');
    const body = document.getElementById('workspaceModalBody');
    if (!modalElement || !body || !window.bootstrap) return;
    const modal = bootstrap.Modal.getOrCreateInstance(modalElement);
    let settingsUrl = '', searchSequence = 0, settingsBusy = false;
    modalElement.addEventListener('hide.bs.modal',event=>{
        if(settingsBusy || body.querySelector('form[data-submitting]'))event.preventDefault();
    });
    function selectSettingsTab(name, focus=false) {
        const shell=body.querySelector('.ws-settings-shell');if(!shell)return;
        const selected=shell.querySelector('#ws-panel-'+name);if(!selected)return;
        shell.querySelectorAll('[data-ws-tab]').forEach(tab=>{const active=tab.dataset.wsTab===name;tab.classList.toggle('active',active);tab.setAttribute('aria-selected',String(active));tab.tabIndex=active?0:-1;if(active && focus)tab.focus();});
        shell.querySelectorAll('.ws-settings-panel').forEach(panel=>panel.hidden=panel!==selected);
        const save=shell.querySelector('.ws-settings-save');save.hidden=!selected.dataset.saveForm;save.setAttribute('form',selected.dataset.saveForm||'');
        save.disabled=settingsBusy || name==='members' && !shell.querySelector('#ws-settings-add-members .ws-selected input');
        shell.querySelector('.ws-settings-body').scrollTop=0;
    }
    async function refreshSettings(savedForm, activeTab) {
        const response=await fetch(settingsUrl,{credentials:'same-origin',cache:'no-store'});
        if(!response.ok || response.redirected)throw new Error('Đã lưu nhưng chưa tải lại được cài đặt. Hãy đóng và mở lại modal.');
        const template=document.createElement('template');template.innerHTML=await response.text();
        if(!template.content.querySelector('.ws-settings-shell'))throw new Error('Không thể tải lại cài đặt.');
        const selectedTab=body.querySelector('[data-ws-tab][aria-selected="true"]')?.dataset.wsTab||activeTab;
        // Retain edits in other tabs, but never retain a form whose backend permission was revoked.
        for(const old of body.querySelectorAll('.ws-settings-panel form.ws-form[id]')){
            const fresh=template.content.querySelector('#'+CSS.escape(old.getAttribute('id')));
            if(old!==savedForm && old.dataset.dirty==='true' && fresh && !fresh.querySelector('fieldset[disabled]'))fresh.replaceWith(old);
        }
        body.replaceChildren(template.content);
        const version=body.querySelector('.ws-settings-shell').dataset.version;
        body.querySelectorAll('input[name="RowVersion"],input[name="rowVersion"]').forEach(input=>input.value=version);
        selectSettingsTab(selectedTab);
        body.querySelector('.ws-settings-status').textContent='Đã lưu thay đổi';
    }
    async function load(url) {
        body.textContent = 'Đang tải…';
        const response = await fetch(url, { credentials: 'same-origin', cache: 'no-store' });
        if (!response.ok || response.redirected) throw new Error('Không thể mở không gian. Kiểm tra quyền hoặc tải lại trang.');
        body.innerHTML = await response.text();
        selectSettingsTab('general');
    }
    document.addEventListener('click', async event => {
        const open = event.target.closest('.ws-modal-open');
        if (open) {
            settingsUrl = open.dataset.url;
            modal.show();
            try { await load(settingsUrl); } catch (error) { body.textContent = error.message; }
        }
        const group = event.target.closest('.wm-group-open');
        if (group) {
            event.preventDefault();
            const tools = document.getElementById('wmGroupTools');
            if (tools) { tools.open = true; tools.scrollIntoView({ block: 'nearest' }); tools.querySelector('input[name="Name"]')?.focus(); }
        }
    });
    body.addEventListener('click', event => {
        const tab=event.target.closest('[data-ws-tab]');if(tab){selectSettingsTab(tab.dataset.wsTab);return;}
        const add=event.target.closest('.ws-add-member-toggle');if(add){const panel=body.querySelector('#ws-settings-add-panel');panel.hidden=!panel.hidden;add.setAttribute('aria-expanded',String(!panel.hidden));if(!panel.hidden)panel.querySelector('.ws-search').focus();return;}
        const choice = event.target.closest('.ws-color-choice');
        if (choice) { const form = choice.closest('form'); form.querySelector('input[name="Color"]').value = choice.dataset.color; form.querySelectorAll('.ws-color-choice').forEach(b => b.setAttribute('aria-pressed', String(b === choice)));form.dataset.dirty='true'; }
    });
    body.addEventListener('keydown',event=>{const tab=event.target.closest('[data-ws-tab]');if(!tab || !['ArrowLeft','ArrowRight','Home','End'].includes(event.key))return;event.preventDefault();const tabs=[...body.querySelectorAll('[data-ws-tab]')],index=tabs.indexOf(tab),next=event.key==='Home'?0:event.key==='End'?tabs.length-1:(index+(event.key==='ArrowRight'?1:tabs.length-1))%tabs.length;selectSettingsTab(tabs[next].dataset.wsTab,true);});
    for(const type of ['input','change'])body.addEventListener(type,event=>{const form=event.target.closest('.ws-settings-panel .ws-form');if(form)form.dataset.dirty='true';if(event.target.matches('.ws-custom-color'))event.target.form.querySelectorAll('.ws-color-choice').forEach(b=>b.setAttribute('aria-pressed',String(b.dataset.color.toLowerCase()===event.target.value.toLowerCase())));});
    let timer;
    body.addEventListener('input', event => {
        const memberSearch=event.target.closest('.ws-member-search');
        if(memberSearch){const term=memberSearch.value.toLocaleLowerCase('vi');body.querySelectorAll('[data-ws-member]').forEach(row=>{row.hidden=!row.textContent.toLocaleLowerCase('vi').includes(term);});return;}
        const input = event.target.closest('.ws-search');
        if (!input) return;
        clearTimeout(timer);
        const sequence = ++searchSequence;
        timer = setTimeout(async () => {
            const form = input.closest('form'), picker = input.closest('.ws-picker') || form, results = picker.querySelector('.ws-search-results');
            try {
                const response = await fetch(`${input.dataset.url}?q=${encodeURIComponent(input.value)}`, { credentials: 'same-origin' });
                if (!response.ok) throw new Error('Không có quyền tìm hoặc thêm nhân viên trong phạm vi này.');
                const people = await response.json();
                if (sequence !== searchSequence || !input.isConnected) return;
                results.replaceChildren();
                for (const person of people) {
                    const button = document.createElement('button'); button.type = 'button'; button.className = 'btn btn-light btn-sm m-1';
                    button.textContent = `${person.name} (${person.code}) · ${person.branch ?? ''} · ${person.department ?? ''}`;
                    button.addEventListener('click', () => {
                        const selected = picker.querySelector('.ws-selected');
                        if (form.querySelector(`[data-person-id="${person.id}"]`)) return;
                        const item = document.createElement('div'); item.className = 'd-flex gap-2 align-items-center my-1'; item.dataset.personId = person.id;
                        const label = document.createElement('span'); label.textContent = `${person.name} (${person.code})`;
                        const hidden = document.createElement('input'); hidden.type = 'hidden'; hidden.name = form.action.includes('AddMembers') ? 'employeeIds' : (picker.dataset.role || 'Members'); hidden.value = person.id;
                        item.append(label, hidden);
                        if (!form.action.includes('AddMembers') && !picker.dataset.role) {
                            const role = document.createElement('select'); role.className = 'form-select form-select-sm w-auto'; role.setAttribute('aria-label', `Vai trò ${person.name}`);
                            role.add(new Option('Thành viên', 'Members')); role.add(new Option('Người quản lý', 'Managers'));
                            role.addEventListener('change', () => { hidden.name = role.value; }); item.append(role);
                        }
                        const remove = document.createElement('button'); remove.type = 'button'; remove.className = 'btn btn-sm btn-light'; remove.textContent = 'Bỏ chọn';
                        const count = () => { const counter = picker.querySelector('.ws-count'); if (counter) counter.textContent = `(${selected.children.length})`; };
                        remove.addEventListener('click', () => { item.remove(); count();form.dataset.dirty='true';if(body.querySelector('.ws-settings-shell'))selectSettingsTab('members'); }); item.append(remove); selected.append(item); count();form.dataset.dirty='true';if(body.querySelector('.ws-settings-shell'))selectSettingsTab('members');
                    });
                    results.append(button);
                }
            } catch (error) { if (sequence === searchSequence) results.textContent = error.message; }
        }, 250);
    });
    body.addEventListener('submit', async event => {
        const form = event.target.closest('.ws-form');
        if (!form) return;
        event.preventDefault();
        const settings=!!form.closest('.ws-settings-shell');
        if (form.dataset.submitting || settings && settingsBusy || form.dataset.confirm && !confirm(form.dataset.confirm)) return;
        if(settings && form.getAttribute('id')==='ws-settings-add-members' && !form.querySelector('.ws-selected input')){body.querySelector('.ws-error').textContent='Chọn ít nhất một thành viên mới.';return;}
        const activeTab=body.querySelector('[data-ws-tab][aria-selected="true"]')?.dataset.wsTab||'general';
        if(settings){settingsBusy=true;body.querySelector('.ws-settings-status').textContent='Đang lưu…';}
        form.dataset.submitting = 'true';
        const buttons = settings?body.querySelectorAll('button[type="submit"]'):form.querySelectorAll('button[type="submit"]');const disabled=[...buttons].map(b=>b.disabled);buttons.forEach(b => { b.disabled = true; });
        const errorBox = body.querySelector('.ws-error'); errorBox?.replaceChildren();
        try {
            const response = await fetch(form.action, { method: 'POST', body: new FormData(form), credentials: 'same-origin',headers:settings?{'X-Workspace-Settings':'1','X-Requested-With':'XMLHttpRequest'}:{'X-Requested-With':'XMLHttpRequest'} });
            if(response.redirected)throw new Error('Không thể lưu. Kiểm tra quyền và phiên đăng nhập.');
            if (!response.ok) {
                if ((response.headers.get('content-type') || '').includes('application/json')) {
                    const data = await response.json();
                    if (errorBox) {
                        errorBox.textContent = (typeof data==='string'?data:data?.message) || 'Không thể lưu thay đổi.';
                        for (const task of data?.tasks || []) {
                            const link = document.createElement('a'); link.href = `/MyWork/Details/${encodeURIComponent(task.id)}`;
                            link.className = 'd-block'; link.textContent = task.title; errorBox.append(link);
                        }
                    }
                    return;
                }
                const text = await response.text();
                throw new Error(text.trimStart().startsWith('<') ? 'Không thể lưu. Kiểm tra quyền và phiên đăng nhập.' : text);
            }
            if(settings){
                if(response.redirected)throw new Error('Không thể lưu. Kiểm tra quyền và phiên đăng nhập.');
                const version=response.headers.get('X-Workspace-Version');
                if(!version)throw new Error('Máy chủ chưa xác nhận phiên bản đã lưu. Hãy mở lại cài đặt.');
                body.querySelectorAll('input[name="RowVersion"],input[name="rowVersion"]').forEach(input=>input.value=version);
                delete form.dataset.dirty;
                await refreshSettings(form,activeTab);
                if (window.refreshWorkList) await window.refreshWorkList();
                return;
            }
            if ((response.headers.get('content-type') || '').includes('application/json')) {
                const result = await response.json();
                if (result.id) {
                    if (modalElement.dataset.createdUrl) {
                        const destination = new URL(modalElement.dataset.createdUrl, window.location.origin);
                        destination.searchParams.set('workspaceId', result.id);
                        window.location.assign(destination.href);
                        return;
                    }
                    settingsUrl = '/Workspaces/Settings/' + encodeURIComponent(result.id);
                    if (window.refreshWorkList) await window.refreshWorkList();
                    await load(settingsUrl);
                    return;
                }
            }
            // Membership, aggregate version and all tabs must be re-read after a write.
            if (settingsUrl) await load(settingsUrl);
            if (window.refreshWorkList) await window.refreshWorkList();
        } catch (error) {
            let target=body.querySelector('.ws-error');
            if(!target){target=document.createElement('div');target.className='ws-error text-danger p-3';target.setAttribute('role','alert');body.append(target);}
            target.textContent=error.message;
        }
        finally { delete form.dataset.submitting; buttons.forEach((b,i) => { b.disabled = disabled[i]; });if(settings){settingsBusy=false;const shell=body.querySelector('.ws-settings-shell');if(shell){const save=shell.querySelector('.ws-settings-save');save.disabled=save.getAttribute('form')==='ws-settings-add-members' && !shell.querySelector('#ws-settings-add-members .ws-selected input');const status=shell.querySelector('.ws-settings-status');if(status.textContent==='Đang lưu…')status.textContent='Chưa lưu thay đổi';}} }
    });
    let tabs = document.querySelector('.wm-space-tabs');
    if (!tabs) return;
    let dragged, saving = false;
    const snapshot = () => [...tabs.querySelectorAll('.ws-tab')].map(element => ({ element, pinned: element.dataset.pinned, version: element.dataset.version }));
    let savedTabs = snapshot();
    document.addEventListener('work-list-refreshed',()=>{
        tabs=document.querySelector('.wm-space-tabs');
        savedTabs=tabs?snapshot():[];
        dragged=null;
    });
    function restoreTabs() {
        for (const saved of savedTabs) {
            tabs.append(saved.element); saved.element.dataset.pinned = saved.pinned; saved.element.dataset.version = saved.version;
        }
    }
    async function saveTabs() {
        if (saving || !tabs || tabs.dataset.canSave !== 'true') return;
        const savingTabs=tabs;
        saving = true;
        const data = new FormData();
        data.set('__RequestVerificationToken', document.querySelector('#wmKanbanToken input')?.value || '');
        [...tabs.querySelectorAll('.ws-tab')].forEach((tab, index) => {
            data.set(`items[${index}].WorkspaceId`, tab.dataset.workspaceId);
            data.set(`items[${index}].SortOrder`, index);
            data.set(`items[${index}].IsPinned`, tab.dataset.pinned);
            data.set(`items[${index}].RowVersion`, tab.dataset.version);
        });
        try {
            const response = await fetch(tabs.dataset.saveUrl, { method: 'POST', body: data, credentials: 'same-origin' });
            if (!response.ok) throw new Error('Không lưu được thứ tự tab; trang sẽ tải lại cấu hình đã lưu.');
            if (response.redirected || !(response.headers.get('content-type') || '').includes('application/json')) throw new Error('Phiên đăng nhập đã hết hạn.');
            const result = await response.json();
            if(tabs!==savingTabs){if(window.refreshWorkList)await window.refreshWorkList();return;}
            for (const updated of result.tabs) {
                const tab = [...tabs.querySelectorAll('.ws-tab')].find(element => element.dataset.workspaceId === String(updated.workspaceId));
                if (tab) {
                    tab.dataset.version = updated.rowVersion; tab.dataset.pinned = String(updated.isPinned);
                    const pin = tab.querySelector('.ws-pin');
                    if (pin) { pin.title = updated.isPinned ? 'Bỏ ghim' : 'Ghim không gian'; pin.setAttribute('aria-label', pin.title); pin.querySelector('i').className = `bi ${updated.isPinned ? 'bi-pin-angle-fill' : 'bi-pin-angle'}`; }
                }
            }
            savedTabs = snapshot();
        } catch (error) { if(tabs===savingTabs)restoreTabs(); alert(error.message); }
        finally { saving = false; }
    }
    document.addEventListener('click', event => {
        const pin = event.target.closest('.ws-pin');
        if (!pin || !tabs?.contains(pin) || tabs.dataset.canSave !== 'true' || saving) return;
        const tab = pin.closest('.ws-tab'); tab.dataset.pinned = tab.dataset.pinned === 'true' ? 'false' : 'true'; saveTabs();
    });
    document.addEventListener('dragstart', event => {
        if(!tabs?.contains(event.target) || tabs.dataset.canSave !== 'true')return;
        dragged = event.target.closest('.ws-tab');
        if (!dragged || saving) { event.preventDefault(); return; }
        event.dataTransfer.setData('text/plain', dragged.dataset.workspaceId);
    });
    document.addEventListener('dragover', event => { if (dragged && tabs?.contains(event.target) && event.target.closest('.ws-tab')) event.preventDefault(); });
    document.addEventListener('drop', event => {
        const target = event.target.closest('.ws-tab');
        if (!dragged || !target || !tabs?.contains(target) || tabs.dataset.canSave !== 'true' || target === dragged || saving) return;
        event.preventDefault();
        if (dragged.compareDocumentPosition(target) & Node.DOCUMENT_POSITION_FOLLOWING) target.after(dragged);
        else target.before(dragged);
        dragged = null; saveTabs();
    });
    document.addEventListener('dragend', () => { dragged = null; });
})();
