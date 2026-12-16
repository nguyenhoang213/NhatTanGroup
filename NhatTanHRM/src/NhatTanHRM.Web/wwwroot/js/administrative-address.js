window.AppForms.register("administrative-address", scope => {
    'use strict';
    const normalized = s => (s || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase();
    // Keep the named select as the source of truth for MVC binding and validation.
    function enhanceSelect(select) {
        const wrapper = document.createElement('div');
        wrapper.className = 'position-relative';
        select.before(wrapper); wrapper.append(select);
        const input = document.createElement('input');
        input.type = 'text'; input.className = 'form-select'; input.autocomplete = 'off';
        input.id = select.id + '_combobox';
        input.setAttribute('role', 'combobox'); input.setAttribute('aria-autocomplete', 'list');
        input.setAttribute('aria-expanded', 'false');
        const label = scope.querySelector(`label[for="${select.id}"]`);
        if (label) label.htmlFor = input.id;
        const list = document.createElement('div');
        list.id = input.id + '_list'; list.className = 'list-group position-absolute bg-white border shadow-sm w-100';
        list.style.cssText = 'z-index:1050;max-height:240px;overflow-y:auto';
        list.setAttribute('role', 'listbox'); list.hidden = true;
        input.setAttribute('aria-controls', list.id);
        select.hidden = true; wrapper.append(input, list);
        let active = -1, matches = [];
        const sync = () => { input.value = select.selectedOptions[0]?.textContent || ''; input.disabled = select.disabled; };
        const close = () => { list.hidden = true; input.setAttribute('aria-expanded', 'false'); input.removeAttribute('aria-activedescendant'); sync(); };
        const choose = option => { select.value = option.value; select.dispatchEvent(new Event('change', { bubbles: true })); close(); input.focus(); };
        function render(term = '') {
            matches = Array.from(select.options).filter(o => !o.disabled && normalized(o.text).includes(normalized(term)));
            active = -1; input.removeAttribute('aria-activedescendant'); list.replaceChildren();
            for (const [index, option] of matches.entries()) {
                const row = document.createElement('div'); row.className = 'list-group-item list-group-item-action';
                row.id = list.id + '_' + index; row.setAttribute('role', 'option');
                row.setAttribute('aria-selected', String(option.selected)); row.textContent = option.text;
                row.addEventListener('pointerdown', e => e.preventDefault());
                row.addEventListener('click', () => choose(option)); list.append(row);
            }
            if (!matches.length) { const empty = document.createElement('div'); empty.className = 'p-2 text-muted'; empty.textContent = 'Kh\u00f4ng t\u00ecm th\u1ea5y k\u1ebft qu\u1ea3'; list.append(empty); }
            list.hidden = false; input.setAttribute('aria-expanded', 'true');
        }
        input.addEventListener('focus', () => { input.select(); render(); });
        input.addEventListener('click', () => { if (list.hidden) { input.select(); render(); } });
        input.addEventListener('input', () => render(input.value));
        input.addEventListener('blur', close);
        input.addEventListener('keydown', e => {
            if (e.key === 'Escape' || e.key === 'Tab') { close(); return; }
            if (e.key === 'Enter') { if (!list.hidden) { e.preventDefault(); if (active >= 0) choose(matches[active]); } return; }
            if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return;
            e.preventDefault(); if (list.hidden) render();
            if (!matches.length) return;
            active = (active + (e.key === 'ArrowDown' ? 1 : -1) + matches.length) % matches.length;
            Array.from(list.children).forEach((row, i) => row.classList.toggle('active', i === active));
            input.setAttribute('aria-activedescendant', list.children[active].id);
            list.children[active].scrollIntoView({ block: 'nearest' });
        });
        select.addEventListener('change', sync);
        select.addEventListener('change-display', sync);
        new MutationObserver(() => { sync(); if (!list.hidden) render(); }).observe(select, { childList: true, subtree: true, attributes: true });
        select.form?.addEventListener('reset', () => setTimeout(close, 0));
        sync();
    }
    const cache = new Map();
    async function get(url) {
        const response = await fetch(url, { credentials: 'same-origin', headers: { Accept: 'application/json' } });
        if (response.redirected || response.status === 401 || response.status === 403) throw new Error('Phiên đăng nhập hoặc quyền truy cập đã thay đổi. Vui lòng tải lại trang.');
        if (!response.ok) throw new Error('Chưa tải được danh mục địa chỉ. Vui lòng thử lại.');
        return response.json();
    }
    for (const editor of scope.querySelectorAll('[data-address-editor]')) {
        const level = name => editor.querySelector(`[data-address-level="${name}"]`);
        const mode = editor.querySelector('[data-address-mode]'), province = level('provinces'), ward = level('wards');
        const op = level('old-provinces'), od = level('old-districts'), ow = level('old-wards');
        const detail = editor.querySelector('[data-address-detail]'), confirmed = editor.querySelector('[data-address-confirmed]');
        const result = editor.querySelector('[data-address-result]'), message = editor.querySelector('[data-address-message]');
        const candidates = editor.querySelector('[data-address-candidates]');
        const villageControl = kind => {
            const host = editor.querySelector(`[data-village-editor="${kind}"]`);
            const input = host.querySelector('[data-village-name]'), code = host.querySelector('[data-village-code]');
            const hint = host.querySelector('[data-village-hint]');
            const list = document.createElement('div');
            list.className = 'list-group position-absolute border bg-white shadow-sm w-100';
            list.style.cssText = 'z-index:1050;max-height:240px;overflow-y:auto'; list.hidden = true;
            list.id = input.id + '_list'; list.setAttribute('role', 'listbox');
            const wrapper = document.createElement('div'); wrapper.className = 'position-relative';
            input.before(wrapper); wrapper.append(input, list);
            input.setAttribute('role', 'combobox'); input.setAttribute('aria-autocomplete', 'list');
            input.setAttribute('aria-controls', list.id); input.setAttribute('aria-expanded', 'false');
            let rows = [], matches = [], active = -1, generation = 0;
            const close = () => { list.hidden = true; input.setAttribute('aria-expanded', 'false'); input.removeAttribute('aria-activedescendant'); };
            const render = () => {
                matches = rows.filter(x => normalized(x.fullName).includes(normalized(input.value)));
                active = -1; list.replaceChildren(); input.removeAttribute('aria-activedescendant');
                matches.forEach((row, index) => {
                    const option = document.createElement('div'); option.className = 'list-group-item list-group-item-action';
                    option.id = list.id + '_' + index; option.setAttribute('role', 'option'); option.setAttribute('aria-selected', String(code.value === row.code));
                    option.textContent = row.fullName + (row.verified ? '' : ' (chưa xác minh)');
                    option.addEventListener('pointerdown', e => e.preventDefault());
                    option.addEventListener('click', () => choose(row)); list.append(option);
                });
                const manual = document.createElement('div'); manual.className = 'p-2 small text-muted';
                manual.textContent = 'Không có trong danh mục? Nhập tên rồi tiếp tục; tên này được lưu thủ công.'; list.append(manual);
                list.hidden = false; input.setAttribute('aria-expanded', 'true');
            };
            const choose = row => { code.value = row.code; input.value = row.fullName; close(); input.dispatchEvent(new Event('change', { bubbles: true })); };
            input.addEventListener('input', () => { code.value = ''; invalidate(); render(); });
            input.addEventListener('focus', render); input.addEventListener('click', () => { if (list.hidden) render(); });
            input.addEventListener('blur', close);
            input.addEventListener('keydown', e => {
                if (e.key === 'Escape' || e.key === 'Tab') { close(); return; }
                if (e.key === 'Enter') { if (!list.hidden) { e.preventDefault(); if (active >= 0) choose(matches[active]); else close(); } return; }
                if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return;
                e.preventDefault(); if (list.hidden) render(); if (!matches.length) return;
                active = (active + (e.key === 'ArrowDown' ? 1 : -1) + matches.length) % matches.length;
                Array.from(list.children).forEach((row, i) => row.classList.toggle('active', i === active));
                input.setAttribute('aria-activedescendant', list.children[active].id); list.children[active].scrollIntoView({ block: 'nearest' });
            });
            const reset = () => { ++generation; rows = []; code.value = ''; input.value = ''; close(); hint.textContent = 'Chọn xã để tra cứu; có thể nhập tên thủ công.'; };
            return { input, code, reset, async load(parent, selectedCode = '', selectedName = '') {
                reset(); code.value = selectedCode; input.value = selectedName;
                if (!parent) return;
                const current = generation;
                const url = new URL(editor.dataset.unitsUrl, location.origin);
                url.searchParams.set('level', kind === 'old' ? 'old-villages' : 'villages'); url.searchParams.set('parent', parent);
                const key = url.toString();
                if (!cache.has(key)) cache.set(key, get(key).catch(e => { cache.delete(key); throw e; }));
                try {
                    const data = await cache.get(key); if (current !== generation) return;
                    rows = data.units;
                    hint.textContent = rows.length ? 'Gõ để tìm trong danh mục hoặc nhập tên thủ công. Tên giống nhau không xác định được ánh xạ.' :
                        'Chưa có danh mục thôn được cấp phép cho xã này. Bạn có thể nhập thủ công; hệ thống không tự suy đoán xã mới theo tên thôn.';
                } catch { if (current === generation) hint.textContent = 'Chưa tải được danh mục thôn. Bạn vẫn có thể nhập tên thủ công.'; }
            } };
        };
        const ov = villageControl('old'), nv = villageControl('new');
        let conversionCandidates = [];
        let revision = 0, conversionRevision = 0;
        const loads = new WeakMap();
        const clear = select => { loads.set(select, (loads.get(select) || 0) + 1); select.replaceChildren(new Option('-- Chọn --', '')); };
        const text = select => select.value ? select.selectedOptions[0]?.textContent || '' : '';
        const preview = () => {
            editor.querySelectorAll("select[data-address-level], select[data-address-candidates]").forEach(s => s.dispatchEvent(new Event("change-display")));
            editor.querySelector('[data-new-preview]').textContent = [detail.value, nv.input.value, text(ward), text(province)].filter(Boolean).join(', ');
            editor.querySelector('[data-original-preview]').textContent = 'Địa chỉ gốc: ' + [detail.value, ov.input.value, text(ow), text(od), text(op)].filter(Boolean).join(', ');
        };
        const invalidate = () => { confirmed.checked = false; preview(); };
        const fail = error => { result.hidden = false; message.textContent = error instanceof TypeError ? 'Không kết nối được máy chủ. Vui lòng thử lại.' : error.message; };
        async function load(select, name, parent, selected = '') {
            clear(select);
            const generation = loads.get(select);
            if (parent === '') return;
            const url = new URL(editor.dataset.unitsUrl, location.origin);
            url.searchParams.set('level', name);
            if (parent) url.searchParams.set('parent', parent);
            const key = url.toString();
            if (!cache.has(key)) cache.set(key, get(key).catch(e => { cache.delete(key); throw e; }));
            const data = await cache.get(key);
            if (loads.get(select) !== generation) return;
            for (const unit of data.units) select.add(new Option(unit.fullName, unit.code, false, unit.code === selected));
        }
        async function chooseNew(p, w, village = null) {
            const current = ++revision;
            nv.reset();
            province.value = p; confirmed.checked = false;
            await load(ward, 'wards', p, w);
            if (current !== revision) return;
            // Carry the original text as manual detail unless an explicit verified village mapping supplies a successor.
            await nv.load(w, village?.code || '', village?.fullName || ov.input.value);
            if (current !== revision) return;
            preview();
        }
        province.addEventListener('change', async () => {
            const p = province.value, current = ++revision; nv.reset(); invalidate();
            try { await load(ward, 'wards', p); if (current === revision) preview(); } catch (e) { fail(e); }
        });
        ward.addEventListener('change', () => { nv.load(ward.value, '', mode.value === 'old' ? ov.input.value : ''); invalidate(); }); detail.addEventListener('input', invalidate);
        nv.input.addEventListener('change', invalidate);
        async function convert(preserveProposal = false) {
            const previous = preserveProposal && province.value && ward.value
                ? { province: province.value, ward: ward.value, villageCode: nv.code.value, villageName: nv.input.value } : null;
            const current = ++conversionRevision;
            ++revision; province.value = ''; clear(ward); nv.reset();
            confirmed.checked = false; candidates.replaceChildren(new Option('-- Xác minh và chọn --', ''));
            result.hidden = !ow.value; preview();
            if (!ow.value) return;
            const url = new URL(editor.dataset.convertUrl, location.origin);
            url.searchParams.set('province', op.value); url.searchParams.set('district', od.value); url.searchParams.set('ward', ow.value);
            // Only validated catalog identifiers travel to our own server; free-text village names remain in the form.
            if (ov.code.value) url.searchParams.set('village', ov.code.value);
            try {
                const data = await get(url);
                if (current !== conversionRevision || mode.value !== 'old') return;
                message.textContent = data.message;
                if (ov.input.value && !ov.code.value) message.textContent += ' Tên thôn nhập thủ công chưa có ánh xạ; không được dùng để tự xác định xã mới.';
                conversionCandidates = data.candidates;
                for (const [index, c] of data.candidates.entries()) candidates.add(new Option(`${c.village ? c.village.fullName + ', ' : ''}${c.ward.fullName}, ${c.province.fullName} — ${c.villageMapping?.legalReference || c.mapping.note || ''}`, String(index)));
                if (previous) {
                    await chooseNew(previous.province, previous.ward);
                    if (current !== conversionRevision || province.value !== previous.province || ward.value !== previous.ward) return;
                    await nv.load(previous.ward, previous.villageCode, previous.villageName); preview();
                } else if (data.canAutoFill && data.candidates.length === 1) {
                    const c = data.candidates[0]; candidates.value = '0';
                    await chooseNew(c.province.code, c.ward.code, c.village);
                } else { province.value = ''; clear(ward); preview(); }
            } catch (e) { if (current === conversionRevision) fail(e); }
        }
        op.addEventListener('change', async () => {
            ++conversionRevision; ++revision; province.value = ''; clear(ward); clear(od); clear(ow); ov.reset(); nv.reset(); result.hidden = true; invalidate();
            try { await load(od, 'old-districts', op.value); } catch (e) { fail(e); }
        });
        od.addEventListener('change', async () => {
            ++conversionRevision; ++revision; province.value = ''; clear(ward); clear(ow); ov.reset(); nv.reset(); result.hidden = true; invalidate();
            try { await load(ow, 'old-wards', od.value); } catch (e) { fail(e); }
        });
        ow.addEventListener('change', () => { ov.load(ow.value); convert(); });
        ov.input.addEventListener('input', () => {
            ++conversionRevision; ++revision; province.value = ''; clear(ward); nv.reset();
            candidates.replaceChildren(new Option('-- Xác minh và chọn --', '')); conversionCandidates = [];
            result.hidden = false; message.textContent = 'Tên thôn đang nhập thủ công, chưa có ánh xạ được xác minh. Vui lòng chọn và xác minh địa chỉ mới.';
            invalidate();
        });
        ov.input.addEventListener('change', () => convert());
        candidates.addEventListener('change', async () => {
            const chosen = candidates.value === '' ? null : conversionCandidates[Number(candidates.value)];
            if (chosen) try { await chooseNew(chosen.province.code, chosen.ward.code, chosen.village); } catch (e) { fail(e); }
        });
        async function setMode(initial = false) {
            ++conversionRevision; confirmed.checked = false;
            const old = mode.value === 'old';
            editor.querySelector('[data-old-address]').hidden = !old;
            editor.querySelector('[data-address-confirm]').hidden = !old;
            result.hidden = true;
            if (old && op.options.length === 1) try {
                const initialCode = name => initial ? editor.querySelector(`[data-old-initial="${name}"]`)?.value || '' : '';
                await load(op, 'old-provinces', null, initialCode('old-provinces'));
                await load(od, 'old-districts', op.value, initialCode('old-districts'));
                await load(ow, 'old-wards', od.value, initialCode('old-wards'));
                await ov.load(ow.value, initial ? ov.code.value : '', initial ? ov.input.value : '');
                if (ow.value) await convert(initial);
            } catch (e) { fail(e); }
            preview();
        }
        mode.addEventListener('change', () => setMode());
        editor.closest('form')?.addEventListener('submit', event => {
            if (mode.value === 'old' && (!ow.value || !province.value || !ward.value || !confirmed.checked)) {
                event.preventDefault(); result.hidden = false; message.textContent = 'Vui lòng chọn địa chỉ cũ, xác minh và xác nhận địa chỉ mới trước khi gửi.';
                confirmed.focus();
            }
        });
        setMode(true);
        nv.load(ward.value, nv.code.value, nv.input.value);
        editor.querySelectorAll("select[data-address-level], select[data-address-candidates]").forEach(enhanceSelect);
    }
});
