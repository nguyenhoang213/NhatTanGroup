(() => {
    'use strict';
    if (window.workPeoplePicker) return;
    const widgets = new WeakMap();
    const selector = 'select[data-recurring-person],select[data-work-person],select.wm-collaborators,select.wm-followers';
    const normalize = value => value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/gi, 'd').toLocaleLowerCase('vi').trim();
    let sequence = 0;
    function mount(root = document) {
        const selects = [...root.querySelectorAll(selector)];
        if (root.matches?.(selector)) selects.unshift(root);
        for (const select of selects) {
            if (widgets.has(select)) { widgets.get(select)(); continue; }
            const label = select.getAttribute('aria-label') || (select.id && select.form?.querySelector(`label[for="${CSS.escape(select.id)}"]`)?.textContent) ||
                [...(select.closest('label')?.childNodes || [])].filter(node => node.nodeType === 3).map(node => node.textContent).join('') || select.name;
            const title = label.replace('*', '').trim();
            const form = select.form;
            const source = select.dataset.peopleSource ? form?.querySelector(select.dataset.peopleSource) : select.hasAttribute('data-recurring-person') ? form?.querySelector('[data-recurring-people]') :
                select.matches('.wm-collaborators,.wm-followers') ? form?.querySelector('.wm-participant-search') : form?.querySelector('#employeeSearch');
            if(source){
                (source.hasAttribute('data-recurring-people') ? source.closest('label') || source : source).classList.add('wm-people-search-source');
            }
            let lookupTimer, lookupSequence=0;
            const wrapper = document.createElement('div'); wrapper.className = 'wm-people-select';
            select.before(wrapper); wrapper.append(select); select.classList.add('wm-people-native'); select.tabIndex = -1;
            const trigger = document.createElement('button'); trigger.type = 'button'; trigger.className = 'form-select wm-people-trigger';
            trigger.setAttribute('aria-label', title); trigger.setAttribute('aria-expanded', 'false');
            const avatar = document.createElement('span'); avatar.className = 'wm-people-avatar'; avatar.setAttribute('aria-hidden', 'true');
            const value = document.createElement('span'); value.className = 'wm-people-value';
            const chevron = document.createElement('i'); chevron.className = 'bi bi-chevron-down'; chevron.setAttribute('aria-hidden', 'true');
            trigger.append(avatar, value, chevron);
            const menu = document.createElement('div'); menu.className = 'wm-people-menu'; menu.hidden = true; menu.id = `work-people-${++sequence}`;
            trigger.setAttribute('aria-controls', menu.id); menu.setAttribute('role', 'region'); menu.setAttribute('aria-label', title);
            const search = document.createElement('input'); search.type = 'search'; search.className = 'form-control wm-people-search';
            search.placeholder = source ? 'Tìm tên, mã, chi nhánh, phòng ban…' : 'Tìm trong danh sách…'; search.setAttribute('aria-label', `Tìm ${title.toLocaleLowerCase('vi')}`);
            const list = document.createElement('div'); list.className = 'wm-people-options'; list.setAttribute('role', 'group'); list.setAttribute('aria-label', title);
            const footer = document.createElement('div'); footer.className = 'wm-people-footer';
            const status = document.createElement('span'); status.setAttribute('role', 'status');
            const clear = document.createElement('button'); clear.type = 'button'; clear.className = 'wm-people-clear'; clear.textContent = 'Bỏ chọn tất cả'; clear.hidden = !select.multiple;
            footer.append(status, clear); menu.append(search, list, footer); wrapper.append(trigger, menu);
            function close(focus = false) { menu.hidden = true; trigger.setAttribute('aria-expanded', 'false'); if (focus) trigger.focus(); }
            function draw() {
                const chosen = [...select.selectedOptions].filter(option => option.value);
                const names = chosen.map(option => option.text);
                value.textContent = names.join(', ') || [...select.options].find(option => !option.value)?.text || `Chọn ${title.toLocaleLowerCase('vi')}…`;
                trigger.title = value.textContent; trigger.disabled = select.matches(':disabled');
                trigger.classList.toggle('is-empty', !chosen.length);
                const parts = (chosen[0]?.text || '').split(/[·(]/)[0].trim().split(/\s+/).filter(Boolean);
                avatar.textContent = chosen.length > 1 ? String(chosen.length) : parts.length ? (parts[0][0] + (parts.length > 1 ? parts.at(-1)[0] : '')).toLocaleUpperCase('vi') : '+';
                const term = normalize(search.value); list.replaceChildren();
                const options = [...select.options].filter(option => !option.hidden && (!select.multiple || option.value) && (!term || normalize(option.text).includes(term)));
                for (const option of options) {
                    const row = document.createElement('label'); row.className = 'wm-people-option';
                    const input = document.createElement('input'); input.type = select.multiple ? 'checkbox' : 'radio'; input.checked = option.selected;
                    input.disabled = trigger.disabled || option.disabled;
                    const text = document.createElement('span'); text.textContent = option.text;
                    row.append(input, text); row.classList.toggle('is-selected', option.selected);
                    input.addEventListener('change', event => {
                        event.stopPropagation();
                        if (select.multiple) option.selected = input.checked; else select.value = option.value;
                        select.setCustomValidity(''); trigger.removeAttribute('aria-invalid');
                        select.dispatchEvent(new Event('change', { bubbles: true }));
                        if (!select.multiple) close(true);
                    });
                    list.append(row);
                }
                if (!options.length) { const empty = document.createElement('p'); empty.className = 'wm-people-empty'; empty.textContent = 'Không tìm thấy nhân viên phù hợp.'; list.append(empty); }
                status.textContent = select.multiple ? `Đã chọn ${chosen.length} người` : `${options.length} lựa chọn`;
                clear.disabled = trigger.disabled || !chosen.length;
                if (trigger.disabled) close();
            }
            widgets.set(select, draw);
            trigger.addEventListener('click', () => {
                const open = menu.hidden;
                document.querySelectorAll('.wm-people-trigger[aria-expanded="true"]').forEach(button => { if (button !== trigger) button.click(); });
                draw(); menu.hidden = !open; trigger.setAttribute('aria-expanded', String(open));
                if (open) { search.value = ''; draw(); search.focus(); }
            });
            search.addEventListener('input', event => {
                event.stopPropagation(); draw(); clearTimeout(lookupTimer);
                const current=++lookupSequence,term=search.value;
                const destination=form?.elements.DestinationWorkspaceId?.value ?? form?.elements.WorkspaceId?.value ?? '';
                const endpoint=source?.dataset.url || (source?.hasAttribute('data-recurring-people') && form.dataset.peopleUrl);
                if(!endpoint)return;
                status.textContent='Đang tìm nhân viên…';
                lookupTimer=setTimeout(async()=>{
                    try{
                        const url=new URL(endpoint,location.origin);if(url.origin!==location.origin)throw Error('Đường dẫn tìm nhân viên không hợp lệ.');
                        url.searchParams.set('q',term.trim());if(destination)url.searchParams.set('workspaceId',destination);else url.searchParams.delete('workspaceId');
                        const response=await fetch(url,{credentials:'same-origin',cache:'no-store'});
                        if(!response.ok || response.redirected)throw Error('Không thể tải nhân viên. Kiểm tra quyền hoặc phiên đăng nhập.');
                        const people=await response.json();
                        if(current!==lookupSequence || !select.isConnected || search.value!==term || destination!==(form?.elements.DestinationWorkspaceId?.value ?? form?.elements.WorkspaceId?.value ?? ''))return;
                        const keep=[...select.options].filter(option=>option.selected || !option.value);
                        const kept=new Set(keep.map(option=>option.value));
                        select.replaceChildren(...keep,...people.filter(person=>!kept.has(String(person.id))).map(person=>new Option(`${person.name} (${person.code})${person.department?' · '+person.department:''}${person.branch?' · '+person.branch:''}`,person.id)));
                        draw();
                    }catch(reason){if(current===lookupSequence && select.isConnected)status.textContent=reason.message;}
                },250);
            });
            search.addEventListener('keydown', event => { if (event.key === 'Enter') event.preventDefault(); if (event.key === 'ArrowDown') { event.preventDefault(); list.querySelector('input:not(:disabled)')?.focus(); } });
            clear.addEventListener('click', () => { for (const option of select.options) option.selected = false; select.dispatchEvent(new Event('change', { bubbles: true })); search.focus(); });
            wrapper.addEventListener('keydown', event => { if (event.key === 'Escape' && !menu.hidden) { event.preventDefault(); event.stopPropagation(); close(true); } });
            select.addEventListener('change', draw);
            form?.addEventListener('reset', () => {
                ++lookupSequence; clearTimeout(lookupTimer); search.value = ''; close();
                queueMicrotask(draw);
            });
            select.addEventListener('focus', () => trigger.focus());
            select.addEventListener('invalid', event => { event.preventDefault(); trigger.setAttribute('aria-invalid', 'true'); menu.hidden = false; trigger.setAttribute('aria-expanded', 'true'); trigger.focus(); });
            new MutationObserver(draw).observe(select, { childList: true, subtree: true, attributes: true, attributeFilter: ['disabled', 'selected', 'hidden'] });
            draw();
        }
    }
    window.workPeoplePicker = { mount, refresh: mount };
    document.addEventListener('pointerdown', event => {
        document.querySelectorAll('.wm-people-select').forEach(wrapper => {
            if (!wrapper.contains(event.target)) { wrapper.querySelector('.wm-people-menu').hidden = true; wrapper.querySelector('.wm-people-trigger').setAttribute('aria-expanded', 'false'); }
        });
    });
    for (const event of ['work-tools-updated', 'work-task-panel-updated', 'work-people-refresh']) document.addEventListener(event, () => mount());
    window.AppForms?.register('work-people-picker', mount);
    mount();
})();
