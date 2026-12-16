window.AppForms.register('payroll-batch', scope => {
    'use strict';
    const root = scope.querySelector('#payroll-app'); if (!root) return;
    const $ = (s, context = scope) => context.querySelector(s), $$ = (s, context = scope) => [...context.querySelectorAll(s)];
    let busy = false, detailController, currentResult, lastRunPersisted = false;
    const detailModal = bootstrap.Modal.getOrCreateInstance($('#payroll-detail-modal'));
    const commandModal = bootstrap.Modal.getOrCreateInstance($('#payroll-command-modal'));
    const status = $('#payroll-status'), error = $('#payroll-error');
    function command(branch) { return { branchId: Number(branch.dataset.branch), year: Number(root.dataset.year), month: Number(root.dataset.month), rowVersion: branch.dataset.token, employeeIds: [] }; }
    async function post(action, body) {
        let response;
        try { response = await fetch('/Payroll/' + action, { method: 'POST', cache: 'no-store', headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': $('input[name="__RequestVerificationToken"]', root).value }, body: JSON.stringify(body) }); }
        catch { throw new Error('Không kết nối được máy chủ. Kiểm tra mạng và thử lại; chưa có xác nhận lưu.'); }
        if (response.redirected || response.status === 401) throw new Error('Phiên đăng nhập đã hết hạn. Đăng nhập lại trước khi tiếp tục.');
        let data; try { data = await response.json(); } catch { throw new Error(response.status === 403 ? 'Không có quyền xử lý bảng lương trong phạm vi này.' : 'Máy chủ chưa trả phản hồi hợp lệ.'); }
        if (!response.ok) throw new Error(data.message || 'Không thực hiện được thao tác.');
        return data;
    }
    function filter() {
        const normalize = value => value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd').toLowerCase();
        const term = normalize($('#payroll-search').value.trim()), errorsOnly = $('#payroll-errors').checked;
        $$('[data-search]', root).forEach(row => row.hidden = !normalize(row.dataset.search).includes(term) || errorsOnly && row.dataset.error !== 'true');
    }
    $('#payroll-search').addEventListener('input', filter); $('#payroll-errors').addEventListener('change', filter);
    filter();
    document.addEventListener('ajax-list-refreshed', event => { if (event.detail.region === 'Payroll-Index') filter(); });
    root.addEventListener('submit', event => {
        if (event.target.method.toLowerCase() === 'get' && drafts().size && !confirm('Bạn đang có số tiền chưa lưu. Chuyển bộ lọc và bỏ các thay đổi này?')) event.preventDefault();
    });
    function drafts() {
        const values = new Map(); $$('.payroll-amount', root).filter(i => i.value !== i.defaultValue).forEach(i => { const button = $('.payroll-cell-save', i.closest('td')); values.set(i.closest('[data-branch]').dataset.branch + ':' + button.dataset.employee + ':' + button.dataset.code, i.value); }); return values;
    }
    async function refresh(savedKey) {
        const pending = drafts(); if (savedKey) pending.delete(savedKey);
        const states = new Map($$('.payroll-branch', root).map(b => [b.dataset.branch, { open: b.open, scroll: $('.payroll-scroll', b)?.scrollLeft || 0, top: $('.payroll-scroll', b)?.scrollTop || 0 }]));
        const response = await fetch(scope.dataset.workspaceUrl || location.href, { cache: 'no-store' });
        if (!response.ok || response.redirected) throw new Error('Máy chủ đã xác nhận lưu; chưa tải lại được bảng. Làm mới để đối chiếu.');
        const page = new DOMParser().parseFromString(await response.text(), 'text/html'), next = $('#payroll-branches', page);
        if (!next) throw new Error('Đã lưu; cần đăng nhập lại để tải bảng lương.');
        $('#payroll-branches').replaceWith(next);
        $$('.payroll-branch', root).forEach(b => { const old = states.get(b.dataset.branch); if (old) { b.open = old.open; $('.payroll-scroll', b).scrollLeft = old.scroll; $('.payroll-scroll', b).scrollTop = old.top; } });
        $$('.payroll-cell-save', root).forEach(b => { const value = pending.get(b.closest('[data-branch]').dataset.branch + ':' + b.dataset.employee + ':' + b.dataset.code); if (value !== undefined) { const input = $('.payroll-amount', b.closest('td')); input.value = value; input.classList.add('border-warning'); input.title = 'Giá trị đang nhập, chưa lưu'; } });
        filter();
    }
    async function run(action, data, savedKey) {
        if (busy) return false;
        busy = true; error.classList.add('d-none'); status.textContent = 'Đang xử lý…';
        lastRunPersisted = false;
        const controls = $$('button,input,select,textarea', root).map(i => [i,i.disabled]); controls.forEach(([i]) => i.disabled = true);
        let persisted = false;
        try { await post(action, data); persisted = true; lastRunPersisted = true; status.textContent = 'Máy chủ đã xác nhận thành công.'; await refresh(savedKey); return true; }
        catch (e) { error.textContent = e.message; error.classList.remove('d-none'); status.textContent = persisted ? 'Đã lưu; chưa tải lại được bảng.' : 'Thao tác chưa được xác nhận thành công.'; return false; }
        finally { busy = false; controls.forEach(([i,disabled]) => { if(i.isConnected) i.disabled = disabled; }); }
    }
    root.addEventListener('change', event => {
        if (event.target.matches('[data-payroll-select-all]')) {
            event.target.closest('[data-branch]').querySelectorAll('tr:not([hidden]) [data-payroll-select]').forEach(i => i.checked = event.target.checked);
        }
    });
    let pendingCommand;
    let importBranch, importToken, importRevision = 0;
    const importModal = bootstrap.Modal.getOrCreateInstance($('#payroll-import-modal'));
    document.addEventListener('click', async event => {
        const importOpen = event.target.closest('.payroll-import-open');
        if (importOpen) {
            if (busy) return; importBranch = Number(importOpen.closest('[data-branch]').dataset.branch); importToken = null; importRevision++;
            $('#payroll-import-form').reset(); $('#payroll-import-confirm').disabled = true; $('#payroll-import-preview').replaceChildren(); $('#payroll-import-error').classList.add('d-none'); $('#payroll-import-status').textContent = ''; importModal.show(); return;
        }
        const commandButton = event.target.closest('.payroll-command');
        if (commandButton) {
            if (busy) return;
            const branch = commandButton.closest('[data-branch]'); pendingCommand = { action: commandButton.dataset.action, data: command(branch) };
            if (commandButton.dataset.selected) {
                pendingCommand.data.employeeIds = $$('[data-payroll-select]:checked', branch).filter(i => !i.closest('tr').hidden).map(i => Number(i.value));
                if (!pendingCommand.data.employeeIds.length) { error.textContent = 'Chọn ít nhất một nhân viên đang hiển thị.'; error.classList.remove('d-none'); return; }
            }
            $('#payroll-command-title').textContent = commandButton.textContent;
            $('#payroll-command-message').textContent = 'Thao tác áp dụng cho toàn bộ bảng lương chi nhánh trong tháng, bao gồm các dòng bị ẩn bởi tìm kiếm. Các ô đang nhập chỉ được dùng sau khi nhấn Lưu.';
            if (commandButton.dataset.selected) $('#payroll-command-message').textContent = 'Tính lại ' + pendingCommand.data.employeeIds.length + ' nhân viên đã chọn đang hiển thị. Các ô đang nhập cần lưu trước.';
            $('#payroll-command-errors').classList.add('d-none'); $('#payroll-command-reason').value = '';
            $('#payroll-command-reason').required = ['Return', 'Withdraw', 'Reopen'].includes(pendingCommand.action);
            $('#payroll-confirm-label').hidden = pendingCommand.action !== 'Submit'; $('#payroll-confirm-amounts').checked = false;
            commandModal.show(); return;
        }
        const cellSave = event.target.closest('.payroll-cell-save');
        if (cellSave) {
            if (busy) return;
            const branch = cellSave.closest('[data-branch]'), input = $('.payroll-amount', cellSave.closest('td'));
            if (input.value === '' || !input.reportValidity()) return;
            let note = null;
            if (cellSave.dataset.deduction === 'true' && Number(input.value) > 0) { note = prompt('Nhập căn cứ / lý do khấu trừ hợp lệ:'); if (!note?.trim()) return; }
            const data = { ...command(branch), employeeId: Number(cellSave.dataset.employee), code: cellSave.dataset.code, value: input.value, note };
            await run('Manual', data, branch.dataset.branch + ':' + cellSave.dataset.employee + ':' + cellSave.dataset.code); return;
        }
        const detail = event.target.closest('.payroll-detail-open'); if (detail) { currentResult = detail.dataset.id; await loadDetail(currentResult); return; }
        const manual = event.target.closest('.payroll-modal-save');
        if (manual) {
            if (busy) return;
            const container = $('#payroll-detail-data'), tr = manual.closest('tr'), input = $('.payroll-modal-amount', tr);
            if (input.value === '' || !input.reportValidity()) return;
            const activeTab = $('#payroll-detail .nav-link.active')?.dataset.bsTarget;
            const data = { branchId: Number(container.dataset.branch), year: Number(root.dataset.year), month: Number(root.dataset.month), rowVersion: container.dataset.token, employeeId: Number(container.dataset.employee), code: manual.dataset.code, value: input.value, note: $('.payroll-modal-note', tr).value || null };
            manual.disabled = true;
            try { if (await run('Manual', data, container.dataset.branch + ':' + container.dataset.employee + ':' + manual.dataset.code)) await loadDetail(currentResult, activeTab); else { $('.payroll-detail-error').textContent = error.textContent; $('.payroll-detail-error').classList.remove('d-none'); } }
            finally { manual.disabled = false; }
        }
    });
    $('#payroll-command-form').addEventListener('submit', async event => {
        event.preventDefault(); if (busy || !pendingCommand) return;
        const localError = $('#payroll-command-errors'); localError.classList.add('d-none');
        if (pendingCommand.action === 'Submit' && !$('#payroll-confirm-amounts').checked) { localError.textContent = 'HCNS cần xác nhận kiểm tra các khoản nhập thủ công trước khi gửi duyệt.'; localError.classList.remove('d-none'); return; }
        pendingCommand.data.reason = $('#payroll-command-reason').value || null; pendingCommand.data.manualAmountsConfirmed = $('#payroll-confirm-amounts').checked;
        const button = $('button[type=submit]', event.target); button.disabled = true;
        try { if (await run(pendingCommand.action, pendingCommand.data)) commandModal.hide(); else { localError.textContent = error.textContent; localError.classList.remove('d-none'); } }
        finally { button.disabled = false; }
    });
    $('#payroll-import-file').addEventListener('change', () => { importToken = null; importRevision++; $('#payroll-import-confirm').disabled = true; $('#payroll-import-preview').replaceChildren(); });
    $('#payroll-import-form').addEventListener('submit', async event => {
        event.preventDefault(); const form = event.target; if (busy || !form.reportValidity()) return;
        busy = true; const revision = importRevision, localError = $('#payroll-import-error'), localStatus = $('#payroll-import-status'), button = $('button[type=submit]', form);
        localError.classList.add('d-none'); localStatus.textContent = 'Đang kiểm tra; chưa lưu dữ liệu…'; button.disabled = true; $('#payroll-import-confirm').disabled = true; importToken = null;
        try {
            const data = new FormData(form); data.append('branchId', importBranch);
            let response; try { response = await fetch('/Payroll/ImportPreview', { method: 'POST', cache: 'no-store', headers: { 'RequestVerificationToken': $('input[name="__RequestVerificationToken"]', root).value }, body: data }); } catch { throw new Error('Không kết nối được máy chủ. Kiểm tra mạng và thử lại.'); }
            if (response.redirected || response.status === 401) throw new Error('Phiên đăng nhập hết hạn. Đăng nhập lại trước khi nhập file.');
            let result; try { result = await response.json(); } catch { throw new Error('Không đọc được kết quả kiểm tra. Kiểm tra quyền và định dạng file.'); }
            if (!response.ok) throw new Error(result.message || 'File không hợp lệ.'); if (revision !== importRevision) throw new Error('File đã thay đổi; cần xem trước lại file mới.');
            const table = document.createElement('table'); table.className = 'table table-sm'; const header = document.createElement('tr');
            ['Dòng', 'Mã nhân viên', 'Thành phần / giá trị / ghi chú', 'Kết quả'].forEach(text => { const th = document.createElement('th'); th.textContent = text; header.append(th); }); const thead = document.createElement('thead'); thead.append(header); table.append(thead); const tbody = document.createElement('tbody');
            result.rows.forEach(row => { const tr = document.createElement('tr'); if (row.errors.length) tr.className = 'table-danger'; [row.row, row.employeeCode, row.changes.map(c => c.code + ' = ' + c.value + (c.note ? ' (' + c.note + ')' : '')).join('; '), row.errors.length ? row.errors.join('; ') : 'Hợp lệ'].forEach(text => { const td = document.createElement('td'); td.textContent = text; tr.append(td); }); tbody.append(tr); });
            table.append(tbody); $('#payroll-import-preview').replaceChildren(table); importToken = result.token; $('#payroll-import-confirm').disabled = !result.valid;
            localStatus.textContent = result.message || (result.valid ? 'Đã kiểm tra ' + result.count + ' ô. Chưa lưu; cần xác nhận riêng.' : 'Có lỗi, sửa file và kiểm tra lại.');
        } catch (e) { localError.textContent = e.message; localError.classList.remove('d-none'); localStatus.textContent = 'Chưa lưu dữ liệu.'; }
        finally { busy = false; button.disabled = false; }
    });
    $('#payroll-import-confirm').addEventListener('click', async () => {
        if (busy || !importToken) return; const button = $('#payroll-import-confirm'); button.disabled = true;
        try { const ok = await run('ImportConfirm', { token: importToken }); if (ok || lastRunPersisted) { importToken = null; $('#payroll-import-status').textContent = 'Máy chủ đã xác nhận lưu.'; if (ok) importModal.hide(); } if (!ok) { $('#payroll-import-error').textContent = error.textContent; $('#payroll-import-error').classList.remove('d-none'); } }
        finally { button.disabled = !importToken; }
    });
    async function loadDetail(id, activeTab) {
        detailController?.abort(); const controller = new AbortController(); detailController = controller;
        const target = $('#payroll-detail'), scrollTop = activeTab ? target.scrollTop : 0; target.replaceChildren(); const loading = document.createElement('div'); loading.className = 'text-center py-5'; loading.setAttribute('role', 'status'); loading.textContent = 'Đang tải chi tiết lương…'; target.append(loading); detailModal.show();
        try { const response = await fetch('/Payroll/Detail?id=' + encodeURIComponent(id), { cache: 'no-store', signal: controller.signal }); if (!response.ok || response.redirected) throw new Error('Không tải được chi tiết; kiểm tra quyền hoặc phiên đăng nhập.'); const html = await response.text(); if (detailController !== controller) return; target.innerHTML = html; target.scrollTop = scrollTop; if (activeTab) { const tab = $$('.nav-link', target).find(t => t.dataset.bsTarget === activeTab); if (tab) bootstrap.Tab.getOrCreateInstance(tab).show(); } }
        catch (e) { if (e.name !== 'AbortError') target.textContent = e.message; }
    }
    $('#payroll-detail-modal').addEventListener('hidden.bs.modal', () => { detailController?.abort(); detailController = null; $('#payroll-detail').replaceChildren(); });
});
