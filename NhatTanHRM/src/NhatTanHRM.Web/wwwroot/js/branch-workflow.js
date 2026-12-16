window.AppForms.register("branch-workflow", scope => {
    const byId = id => scope.querySelector("#" + CSS.escape(id));
    const type = byId('approval-request-type');
    const panel = byId('approval-workflow-panel');
    const branch = byId('approval-branch');
    const staffSearch = byId('branch-employee-search');
    let pending;
    let dirty = false;
    let referenceType = type?.value;
    const isAllTypes = () => type?.value === 'ALL';
    const requestType = () => isAllTypes() ? referenceType : type.value;

    function updateAllTypesNote() {
        const note = byId('approval-all-types-note');
        if (!note) return;
        note.hidden = !isAllTypes();
        const name = [...type.options].find(option => option.value === requestType())?.textContent;
        note.textContent = `Đang dùng cấu hình ${name} làm mẫu. Tất cả loại đơn được tick sẵn bên dưới; khi lưu, người duyệt sẽ áp dụng cho các loại được tick.`;
    }

    async function loadPanel() {
        if (!type || !panel) return;
        pending?.abort();
        const request = new AbortController(); pending = request;
        panel.innerHTML = '<div class="card card-body text-muted">Đang tải cấu hình…</div>';
        const url = new URL(type.dataset.url, location.origin);
        url.searchParams.set('id', type.dataset.branchId);
        url.searchParams.set('requestType', requestType());
        url.searchParams.set('allRequestTypes', isAllTypes() ? 'true' : 'false');
        updateAllTypesNote();
        try {
            const response = await fetch(url, { signal: request.signal, credentials: 'same-origin' });
            if (!response.ok) throw new Error(window.PageMessages ? await window.PageMessages.responseError(response, 'Không tải được cấu hình quy trình duyệt.') : 'Không tải được cấu hình quy trình duyệt.');
            const html = await response.text();
            if (pending !== request) return;
            panel.innerHTML = html;
            dirty = false;
            if (branch) {
                const locationUrl = new URL(location.href);
                locationUrl.searchParams.set('id', type.dataset.branchId);
                locationUrl.searchParams.set('requestType', requestType());
                if (isAllTypes()) locationUrl.searchParams.set('applyToAll', 'true');
                else locationUrl.searchParams.delete('applyToAll');
                history.replaceState(history.state, '', locationUrl);
            }
            wirePanel();
            document.dispatchEvent(new Event('mobile-lists:refresh'));
        } catch (error) {
            if (error.name !== 'AbortError' && pending === request) {
                const notice = document.createElement('div'); notice.className = 'alert alert-danger';
                notice.setAttribute('role', 'alert'); notice.textContent = error.message; panel.replaceChildren(notice);
            }
        }
    }

    function wirePanel() {
        if (isAllTypes()) panel.querySelectorAll('[name="requestTypes"]').forEach(input => { input.checked = true; });
        panel.querySelectorAll('.approval-request-types-group').forEach(group => {
            const all = group.querySelector('.approval-request-types-all');
            const choices = [...group.querySelectorAll('[name="requestTypes"]')];
            const sync = () => {
                const count = choices.filter(input => input.checked).length;
                all.checked = count === choices.length && count > 0;
                all.indeterminate = count > 0 && count < choices.length;
            };
            all.addEventListener('change', () => {
                choices.forEach(input => { if (!input.matches(':disabled')) input.checked = all.checked; });
                sync();
            });
            choices.forEach(input => input.addEventListener('change', sync));
            group.addEventListener('approval-types:refresh', sync);
            sync();
        });
        const approverNames = JSON.parse(panel.querySelector('#approval-approver-names')?.textContent || '{}');
        const filters = Object.fromEntries([...panel.querySelectorAll('.approval-filter')]
            .map(input => [input.dataset.filter, input]));
        const filterRows = () => {
            const normalize = value => (value || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
            panel.querySelectorAll('[data-employee-search]').forEach(row => {
                row.hidden = !normalize(row.dataset.employeeSearch).includes(normalize(filters.text?.value)) ||
                    !!filters.department?.value && row.dataset.department !== filters.department.value ||
                    !!filters.position?.value && row.dataset.position !== filters.position.value ||
                    !!filters.source?.value && !(row.dataset.source || '').split(',').includes(filters.source.value);
            });
        };
        Object.values(filters).forEach(input => input.addEventListener('input', filterRows));
        panel.querySelector('#approval-select-all')?.addEventListener('change', event => {
            panel.querySelectorAll('[data-employee-search]:not([hidden]) .approval-employee-check')
                .forEach(input => { input.checked = event.target.checked; });
            dirty = true;
        });
        panel.querySelectorAll('.approval-config-form').forEach(form => {
            if (branch) {
                const redirect = document.createElement('input'); redirect.type = 'hidden';
                redirect.name = 'returnToWorkflows'; redirect.value = 'true'; form.append(redirect);
            }
            form.addEventListener('change', () => { dirty = true; });
            form.addEventListener('submit', event => {
                if (event.submitter?.name !== 'reset' && !form.querySelector('[name="level2"]')?.selectedOptions.length) {
                    event.preventDefault();
                    alert('Cấp 2 bắt buộc phải có người duyệt. Có thể để trống cấp 1.');
                    return;
                }
                if (form.querySelector('[name="requestTypes"]') && !form.querySelector('[name="requestTypes"]:checked')) {
                    event.preventDefault();
                    alert('Chọn ít nhất một loại yêu cầu áp dụng.');
                    return;
                }
                if (form.querySelector('.approval-employee-check') && !form.querySelector('.approval-employee-check:checked')) {
                    event.preventDefault();
                    alert('Chọn ít nhất một nhân viên để thiết lập hàng loạt.');
                    return;
                }
                dirty = false;
            });
        });
        panel.querySelectorAll('.approval-search').forEach(input => {
            const select = input.nextElementSibling;
            if (!select?.classList.contains('approval-people')) return;
            let timer, searchRequest, rows = [];
            input.placeholder = 'Tìm theo mã hoặc tên nhân viên';
            input.maxLength = 80;
            // Retain the select as the single source for MVC binding and selected IDs.
            select.hidden = true;
            const results = document.createElement('div');
            results.className = 'approval-search-results';
            results.id = select.id + '-results';
            results.setAttribute('role', 'group');
            results.setAttribute('aria-label', input.getAttribute('aria-label'));
            input.setAttribute('aria-controls', results.id);
            const status = document.createElement('div');
            status.className = 'approval-search-status form-text';
            status.setAttribute('role', 'status');
            status.textContent = 'Bấm vào ô tìm kiếm để xem người có quyền duyệt.';
            const selected = document.createElement('div');
            selected.className = 'approval-selected-people';
            selected.setAttribute('aria-live', 'polite');
            select.after(results, status, selected);

            const renderResults = () => {
                const focusedId = results.contains(document.activeElement) ? document.activeElement.value : null;
                results.replaceChildren();
                rows.forEach(row => {
                    const id = String(row.employeeID);
                    const label = document.createElement('label');
                    label.className = 'approval-search-person';
                    const checkbox = document.createElement('input');
                    checkbox.type = 'checkbox'; checkbox.className = 'form-check-input'; checkbox.value = id;
                    checkbox.checked = [...select.selectedOptions].some(option => option.value === id);
                    checkbox.disabled = select.matches(':disabled');
                    const details = document.createElement('span');
                    const name = document.createElement('strong');
                    name.textContent = `${row.name} · ${row.employeeCode}`;
                    const info = document.createElement('small');
                    info.textContent = [row.department || 'Chưa có phòng ban', row.position, row.branch].filter(Boolean).join(' · ');
                    if (row.willGrantPermissions) info.textContent += ' · Tự cấp quyền duyệt khi lưu';
                    details.append(name, info); label.append(checkbox, details); results.append(label);
                    checkbox.addEventListener('change', () => {
                        let option = [...select.options].find(option => option.value === id);
                        if (!option) { option = new Option(name.textContent, id); select.add(option); }
                        option.textContent = name.textContent;
                        option.selected = checkbox.checked;
                        select.dispatchEvent(new Event('change', {bubbles: true}));
                    });
                });
                if (focusedId) [...results.querySelectorAll('input')].find(input => input.value === focusedId)?.focus();
            };
            const update = () => {
                selected.replaceChildren();
                for (const option of select.selectedOptions) {
                    const chip = document.createElement('button');
                    chip.type = 'button'; chip.className = 'approval-person-chip';
                    chip.textContent = option.textContent + ' ×';
                    chip.disabled = select.matches(':disabled');
                    chip.setAttribute('aria-label', 'Bỏ chọn ' + option.textContent);
                    chip.addEventListener('click', () => { option.selected = false; select.dispatchEvent(new Event('change', {bubbles: true})); });
                    selected.append(chip);
                }
                if (!selected.childElementCount) selected.textContent = select.name === 'level1' ? 'Để trống: chuyển thẳng cấp 2' : 'Chưa chọn người xác nhận cấp 2';
                renderResults();
            };
            const search = async () => {
                if (!input.isConnected || select.matches(':disabled')) return;
                searchRequest?.abort();
                const request = new AbortController(); searchRequest = request;
                status.textContent = 'Đang tìm người duyệt…';
                results.setAttribute('aria-busy', 'true');
                rows = []; renderResults();
                const url = new URL(type.dataset.searchUrl, location.origin);
                url.searchParams.set('id', type.dataset.branchId);
                url.searchParams.set('requestType', input.closest('form')?.querySelector('[name="requestType"]')?.value || requestType());
                url.searchParams.set('term', input.value.trim());
                try {
                    const response = await fetch(url, { credentials: 'same-origin', signal: request.signal });
                    if (!response.ok) throw new Error(window.PageMessages ? await window.PageMessages.responseError(response, 'Không tải được người duyệt. Vui lòng thử lại.') : 'Không tải được người duyệt. Vui lòng thử lại.');
                    const found = await response.json();
                    if (searchRequest !== request || !input.isConnected) return;
                    rows = found; renderResults();
                    status.textContent = rows.length ? `${rows.length} kết quả. Tick để chọn nhiều người; người đã chọn được giữ khi tìm tiếp.` : 'Không tìm thấy người có quyền duyệt phù hợp. Thử mã hoặc tên khác.';
                } catch (error) {
                    if (error.name !== 'AbortError' && searchRequest === request) status.textContent = error.message;
                } finally {
                    if (searchRequest === request) results.removeAttribute('aria-busy');
                }
            };
            input.addEventListener('keydown', event => { if (event.key === 'Enter') event.preventDefault(); });
            input.addEventListener('input', () => {
                clearTimeout(timer); searchRequest?.abort(); searchRequest = null;
                rows = []; renderResults();
                timer = setTimeout(search, 250);
            });
            input.addEventListener('focus', () => { if (!rows.length && !select.matches(':disabled')) { clearTimeout(timer); search(); } });
            select.addEventListener('change', update); update();
        });
        panel.querySelectorAll('.approval-edit').forEach(button => button.addEventListener('click', () => {
            byId('approval-employee-id').value = button.dataset.id;
            byId('approval-modal-title').textContent = `Cấu hình riêng: ${button.dataset.name}`;
            const modal = byId('approval-employee-modal');
            modal.querySelector('[name="requestType"]').value = button.dataset.requestType || requestType();
            modal.querySelector('#approval-configured-types').textContent = button.dataset.configuredTypes
                ? `Đã có cấu hình riêng: ${button.dataset.configuredTypes}.`
                : 'Chưa có cấu hình riêng; đang hiển thị người duyệt kế thừa.';
            const selectedTypes = new Set((button.dataset.requestTypes || requestType()).split(','));
            modal.querySelectorAll('[name="requestTypes"]').forEach(input => {
                input.checked = (!button.dataset.requestType && isAllTypes()) || selectedTypes.has(input.value);
            });
            modal.querySelectorAll('.approval-request-types-group').forEach(group => group.dispatchEvent(new Event('approval-types:refresh')));
            modal.querySelectorAll('.approval-search').forEach(input => { input.value = ''; input.dispatchEvent(new Event('input')); });
            modal.querySelectorAll('.approval-search-status').forEach(status => { status.textContent = ''; });
            [1, 2].forEach(level => {
                const select = byId(`employee-level${level}`);
                select.replaceChildren();
                (button.dataset[`level${level}`] || '').split(',').filter(Boolean).forEach(id => {
                    const name = approverNames[id] || `Nhân viên #${id}`;
                    select.add(new Option(name, id, true, true));
                });
                select.dispatchEvent(new Event('change', {bubbles: true}));
            });
            bootstrap.Modal.getOrCreateInstance(byId('approval-employee-modal')).show();
        }));
    }

    type?.addEventListener('change', async event => {
        if (dirty && !confirm('Thay đổi chưa lưu sẽ bị mất. Tiếp tục?')) {
            event.target.value = event.target.dataset.previous;
            return;
        }
        type.dataset.previous = type.value;
        if (!isAllTypes()) referenceType = type.value;
        await loadPanel();
    });
    window.addEventListener('beforeunload', event => {
        if (!dirty || !scope.isConnected) return;
        event.preventDefault();
        event.returnValue = '';
    });
    if (branch) {
        branch.dataset.previous = branch.value;
        branch.addEventListener('change', async () => {
            if (dirty && !confirm('Thay đổi chưa lưu sẽ bị mất. Tiếp tục?')) {
                branch.value = branch.dataset.previous; return;
            }
            branch.dataset.previous = branch.value;
            type.dataset.branchId = branch.value;
            await loadPanel();
        });
    }
    staffSearch?.addEventListener('input', () => {
        const normalized = value => value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
        const term = normalized(staffSearch.value);
        scope.querySelectorAll('[data-employee-search]').forEach(row => {
            row.hidden = !normalized(row.dataset.employeeSearch).includes(term);
        });
        scope.querySelectorAll('[data-staff-search]').forEach(row => {
            row.hidden = !normalized(row.dataset.staffSearch).includes(term);
        });
    });
    const staffList = byId('branch-employee-list');
    if (staffList) {
        fetch(staffList.dataset.url, { credentials: 'same-origin' }).then(async response => {
            staffList.innerHTML = response.ok ? await response.text() : 'Không thể tải danh sách nhân viên.';
            const count = staffList.querySelectorAll('[data-staff-search]').length;
            byId('branch-employee-count').textContent = `${count} nhân viên`;
            document.dispatchEvent(new Event('mobile-lists:refresh'));
        }).catch(() => { staffList.textContent = 'Không thể tải danh sách nhân viên.'; });
    }
    if (type) {
        const selected = new URLSearchParams(location.search).get('requestType');
        if (selected && selected !== 'ALL' && [...type.options].some(option => option.value === selected)) type.value = selected;
        referenceType = type.value;
        if (branch && new URLSearchParams(location.search).get('applyToAll') === 'true') type.value = 'ALL';
        type.dataset.previous = type.value;
        loadPanel();
    }
    const tab = new URLSearchParams(location.search).get('tab');
    const workflowTab = scope.querySelector('[data-bs-target="#branch-workflow"]');
    if (tab === 'workflow' && workflowTab) bootstrap.Tab.getOrCreateInstance(workflowTab).show();
});
