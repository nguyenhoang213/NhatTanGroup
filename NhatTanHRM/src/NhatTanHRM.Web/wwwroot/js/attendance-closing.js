document.addEventListener('DOMContentLoaded', () => {
    const root = () => document.getElementById('attendanceClosing');
    const modalElement = document.getElementById('paDetailModal');
    if (!root() || !modalElement) return;
    const body = document.getElementById('paDetailBody');
    const title = document.getElementById('paDetailModalTitle');
    const modal = bootstrap.Modal.getOrCreateInstance(modalElement);
    let busy = false;
    let filterRequest = null, filterTimer, queuedFilters = null;
    let activeBranch = null;
    let modalRequest = null;
    function cancelModalLoad() { modalRequest?.abort(); modalRequest = null; }
    modalElement.addEventListener('hide.bs.modal', cancelModalLoad);
    const modalStack = [];
    const back = document.createElement('button');
    back.type = 'button'; back.className = 'btn btn-outline-secondary'; back.textContent = 'Quay lại'; back.hidden = true;
    modalElement.querySelector('.modal-footer').prepend(back);
    back.addEventListener('click', () => {
        const previous = modalStack.pop(); if (!previous) return;
        cancelModalLoad();
        body.innerHTML = previous.html; title.textContent = previous.title; activeBranch = previous.branch;
        body.scrollTop = 0; back.hidden = modalStack.length === 0;
    });
    function remember() { modalStack.push({ html: body.innerHTML, title: title.textContent, branch: activeBranch }); }
    const base = () => root().dataset.base.replace(/\/$/, '');
    function url(action, branch, extra = {}) {
        const value = new URL(base() + '/' + action, location.origin);
        Object.entries({ branchId: branch, year: root().dataset.year, month: root().dataset.month, ...extra })
            .forEach(([key, item]) => value.searchParams.set(key, item));
        return value;
    }
    function fail(message, target = root()) {
        let error = target.querySelector('[data-ac-error]');
        if (!error) { error = document.createElement('div'); error.className = 'alert alert-danger'; error.setAttribute('role', 'alert'); error.dataset.acError = ''; target.prepend(error); }
        error.textContent = message; error.classList.remove('d-none'); error.scrollIntoView({ block: 'nearest' });
    }
    async function responseText(response) {
        if (response.redirected && new URL(response.url, location.origin).pathname.toLowerCase() === '/account/login')
            throw new Error('Phiên đăng nhập đã hết hạn. Vui lòng tải lại trang và đăng nhập để tiếp tục.');
        const text = await response.text();
        if (!response.ok) {
            let message = response.status === 403 ? 'Bạn không có quyền thực hiện thao tác trong phạm vi dữ liệu này.' : text;
            try { message = JSON.parse(text).message || message; } catch { /* Plain-text response. */ }
            throw new Error(message.length < 1000 ? message : 'Không thể xử lý yêu cầu. Hãy làm mới và thử lại.');
        }
        return text;
    }
    function errorMessage(error) {
        return error instanceof TypeError
            ? 'Không thể kết nối máy chủ. Kiểm tra kết nối hoặc chờ máy chủ khởi động lại, rồi thử lại.'
            : error.message || 'Không thể xử lý yêu cầu. Vui lòng thử lại.';
    }
    function stats() {
        const branches = [...root().querySelectorAll('[data-closing-branch]')];
        const values = { branches: branches.length, employees: branches.reduce((sum, b) => sum + Number(b.dataset.employees), 0),
            closed: branches.filter(b => b.dataset.state === '5').length, level1: branches.filter(b => b.dataset.state === '1').length,
            level2: branches.filter(b => b.dataset.state === '2').length };
        Object.entries(values).forEach(([key, value]) => { const node = root().querySelector(`[data-stat="${key}"]`); if (node) node.textContent = value; });
    }
    const normalize = value => (value || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLocaleLowerCase('vi').trim();
    function filterPeople(rebuildDepartments = false, selectedDepartment = null) {
        const rows = [...root().querySelectorAll('[data-ac-person]')];
        const departments = root().querySelector('[data-ac-department]');
        if (!departments) return;
        if (rebuildDepartments) {
            const selected = selectedDepartment ?? departments.value;
            const options = new Map(rows.map(row => [row.dataset.department || 'unknown', row.dataset.departmentName || 'Chưa có thông tin phòng ban']));
            departments.replaceChildren(new Option('Tất cả phòng ban', ''));
            [...options].sort((a, b) => a[1].localeCompare(b[1], 'vi')).forEach(([id, name]) => departments.add(new Option(name, id)));
            departments.value = options.has(selected) ? selected : '';
        }
        const keyword = normalize(root().querySelector('[data-ac-keyword]').value);
        const anomaly = root().querySelector('[data-ac-anomaly]').value;
        for (const row of rows) {
            row.hidden = !normalize(row.dataset.search).includes(keyword) ||
                departments.value !== '' && (row.dataset.department || 'unknown') !== departments.value ||
                anomaly === 'blocking' && row.dataset.blocking !== 'true' ||
                anomaly === 'warning' && row.dataset.warning !== 'true' ||
                anomaly === 'clear' && (row.dataset.blocking === 'true' || row.dataset.warning === 'true');
            if (row.hidden) row.querySelectorAll('[data-ac-employee]').forEach(input => input.checked = false);
        }
        root().querySelectorAll('[data-ac-select-all]').forEach(input => input.checked = false);
        root().querySelector('[data-ac-visible]').textContent = `Hiển thị ${rows.filter(row => !row.hidden).length}/${rows.length} nhân viên`;
    }
    function restorePeopleFilters(query) {
        root().querySelector('[data-ac-keyword]').value = query.get('keyword') || '';
        root().querySelector('[data-ac-anomaly]').value = query.get('anomaly') || '';
        filterPeople(true, query.get('departmentId') || '');
    }
    async function loadFilters(query, historyMode = 'push') {
        clearTimeout(filterTimer);
        if (busy) { queuedFilters = { query, historyMode }; return; }
        filterRequest?.abort();
        const request = new AbortController(); filterRequest = request;
        const next = new URL(base(), location.origin); next.search = query.toString();
        const focused = document.activeElement;
        const field = focused?.closest('[data-closing-filter]') ? focused.name : null;
        const selection = focused instanceof HTMLInputElement && ['text', 'search'].includes(focused.type)
            ? [focused.selectionStart, focused.selectionEnd] : null;
        const collapsed = new Set([...root().querySelectorAll('[data-closing-branch]')]
            .filter(branch => branch.querySelector('[data-ac-content]').hidden).map(branch => branch.dataset.closingBranch));
        root().setAttribute('aria-busy', 'true');
        cancelModalLoad(); modal.hide(); modalStack.length = 0; back.hidden = true;
        try {
            const html = await responseText(await fetch(next, { signal: request.signal, credentials: 'same-origin', cache: 'no-store', headers: { 'X-Requested-With': 'XMLHttpRequest' } }));
            if (filterRequest !== request || request.signal.aborted) return;
            const node = new DOMParser().parseFromString(html, 'text/html').getElementById('attendanceClosing');
            if (!node) throw new Error('Không thể nạp bảng công.');
            node.querySelectorAll('[data-closing-branch]').forEach(branch => {
                if (!collapsed.has(branch.dataset.closingBranch)) return;
                branch.querySelector('[data-ac-content]').hidden = true;
                branch.querySelector('[data-ac-collapse]').setAttribute('aria-expanded', 'false');
            });
            root().replaceWith(node); stats(); restorePeopleFilters(query);
            if (historyMode !== 'none' && next.href !== location.href) history.pushState(history.state, '', next);
            const input = field && [...root().querySelector('[data-closing-filter]').elements].find(element => element.name === field);
            if (input) { input.focus({ preventScroll: true }); if (selection) input.setSelectionRange(...selection); }
        } catch (error) {
            if (!request.signal.aborted && filterRequest === request) fail(errorMessage(error));
        } finally {
            if (filterRequest === request) { filterRequest = null; root().removeAttribute('aria-busy'); }
        }
    }
    async function refreshBranch(branch) {
        const html = await responseText(await fetch(url('Branch', branch), { credentials: 'same-origin', cache: 'no-store', headers: { 'X-Requested-With': 'XMLHttpRequest' } }));
        const node = new DOMParser().parseFromString(html, 'text/html').querySelector('[data-closing-branch]');
        const old = root().querySelector(`[data-closing-branch="${branch}"]`);
        if (!node || !old) throw new Error('Không thể cập nhật bảng công. Hãy áp dụng lại bộ lọc.');
        const collapsed = old.querySelector('[data-ac-content]').hidden;
        node.querySelector('[data-ac-content]').hidden = collapsed;
        node.querySelector('[data-ac-collapse]').setAttribute('aria-expanded', String(!collapsed));
        old.replaceWith(node); stats(); filterPeople(true);
    }
    function command(branch) {
        const group = root().querySelector(`[data-closing-branch="${branch}"]`);
        const data = new FormData();
        data.set('BranchId', branch); data.set('Year', root().dataset.year); data.set('Month', root().dataset.month);
        data.set('RowVersion', group.dataset.rowVersion); data.set('Version', group.dataset.version);
        data.set('__RequestVerificationToken', root().querySelector('[name=__RequestVerificationToken]').value);
        return data;
    }
    async function post(action, data, target) {
        if (busy || filterRequest) return;
        busy = true;
        root().querySelectorAll('[data-ac-error]').forEach(e => e.classList.add('d-none'));
        target.querySelectorAll('[data-ac-error]').forEach(e => e.classList.add('d-none'));
        const buttons = [...target.querySelectorAll('button')].map(button => ({ button, disabled: button.disabled })); buttons.forEach(b => b.button.disabled = true);
        try {
            await responseText(await fetch(base() + '/' + action, { method: 'POST', credentials: 'same-origin', body: data, headers: { 'X-Requested-With': 'XMLHttpRequest' } }));
            await refreshBranch(data.get('BranchId'));
            modal.hide(); modalStack.length = 0; back.hidden = true;
            const success = root().querySelector('[data-ac-success]');
            success.textContent = 'Đã cập nhật bảng công của chi nhánh.'; success.classList.remove('d-none');
            document.dispatchEvent(new Event('notifications-changed'));
        } catch (error) { fail(errorMessage(error), target); }
        finally {
            busy = false; buttons.forEach(b => b.button.disabled = b.disabled);
            if (queuedFilters) { const pending = queuedFilters; queuedFilters = null; await loadFilters(pending.query, pending.historyMode); }
        }
    }
    async function loadModal(action, branch, extra = {}, heading = 'Chi tiết chấm công') {
        cancelModalLoad();
        const request = new AbortController(); modalRequest = request;
        activeBranch = String(branch);
        back.hidden = modalStack.length === 0;
        body.textContent = 'Đang tải…'; title.textContent = heading;
        modalElement.querySelector('.modal-footer').hidden = false;
        modal.show();
        try {
            const html = await responseText(await fetch(url(action, branch, extra), { signal: request.signal, credentials: 'same-origin', cache: 'no-store', headers: { 'X-Requested-With': 'XMLHttpRequest' } }));
            if (modalRequest !== request) return;
            body.innerHTML = html;
            body.scrollTop = 0;
        } catch (error) { if (modalRequest === request && !request.signal.aborted) { body.replaceChildren(); fail(errorMessage(error), body); } }
        finally { if (modalRequest === request) modalRequest = null; }
    }
    function operation(button, group) {
        if (busy) return;
        cancelModalLoad();
        const action = button.dataset.acAction;
        if (action === 'Refresh') { post(action, command(group.dataset.closingBranch), group); return; }
        activeBranch = group.dataset.closingBranch;
        modalStack.length = 0; back.hidden = true;
        title.textContent = button.textContent.trim(); body.replaceChildren();
        const note = document.createElement('p');
        note.textContent = action === 'LockEditing' ? 'Khóa sửa công ngăn người duyệt cấp 1 sửa, tính lại hoặc thu hồi bảng công của chi nhánh trong tháng này. Chỉ cấp 2 được mở khóa.' : action === 'UnlockEditing' ? 'Mở lại quyền sửa công cho cấp 1 khi trạng thái bảng công cho phép. Lịch sử khóa vẫn được giữ.' : action === 'Submit' ? 'Hệ thống kiểm tra toàn bộ chi nhánh, kể cả nhân viên không được chọn. Gửi duyệt tạo snapshot mới và khóa chỉnh sửa phiên bản đang duyệt.' :
            action === 'Reopen' ? 'Phiên bản đã chốt được giữ nguyên. Sau khi mở lại phải gửi và duyệt đủ hai cấp để có phiên bản chính thức mới.' :
            action === 'Withdraw' ? 'Giữ lịch sử phiên bản này. Khi gửi lại phải duyệt lại từ cấp 1.' : 'Quyết định áp dụng cho đúng phiên bản đang xem. Backend kiểm tra lại dữ liệu và quyền trước khi lưu.';
        body.append(note);
        if (action === 'Submit') {
            const issues = group.querySelector('.ac-issues'); if (issues) body.append(issues.cloneNode(true));
        }
        const form = document.createElement('form');
        const label = document.createElement('label'); label.className = 'form-label w-100'; label.textContent = 'Lý do / ghi chú';
        const reason = document.createElement('textarea'); reason.name = 'Reason'; reason.maxLength = 500; reason.className = 'form-control';
        reason.required = ['Withdraw', 'Reopen', 'LockEditing', 'UnlockEditing'].includes(action) || action === 'Decide' && button.dataset.approve === 'false';
        label.append(reason); form.append(label);
        const submit = document.createElement('button'); submit.type = 'submit'; submit.className = 'btn btn-danger btn-sm'; submit.textContent = 'Xác nhận'; form.append(submit);
        form.addEventListener('submit', event => {
            event.preventDefault(); if (!form.reportValidity()) return;
            const data = command(activeBranch); data.set('Reason', reason.value); data.set('Approve', button.dataset.approve || 'false');
            post(action, data, body);
        });
        body.append(form); modal.show(); reason.focus();
    }
    document.addEventListener('click', async event => {
        const button = event.target.closest('button'); if (!button) return;
        if ((busy || filterRequest) && (button.dataset.acAction || button.dataset.acGet || button.dataset.acVersion || button.dataset.acDay)) return;
        const group = button.closest('[data-closing-branch]');
        if (button.hasAttribute('data-ac-collapse')) {
            const content = group.querySelector('[data-ac-content]'); content.hidden = !content.hidden;
            button.setAttribute('aria-expanded', String(!content.hidden)); return;
        }
        if (button.dataset.acAction && group) { operation(button, group); return; }
        if (button.dataset.acGet && group) { modalStack.length = 0; await loadModal(button.dataset.acGet, group.dataset.closingBranch, {}, button.dataset.acGet === 'Changes' ? 'Dữ liệu phát sinh sau snapshot' : 'Lịch sử chốt công'); return; }
        if (button.dataset.acVersion) {
            const branch = button.closest('[data-closing-history]')?.dataset.branch || activeBranch;
            remember();
            await loadModal('Version', branch, { version: button.dataset.acVersion }, 'Bảng công phiên bản ' + button.dataset.acVersion); return;
        }
        if (button.dataset.acDay) {
            if (body.contains(button) && (body.querySelector('[data-closing-history]') || body.querySelector('[data-view-version]'))) remember();
            const branch = group?.dataset.closingBranch || activeBranch;
            const version = group?.dataset.viewVersion || '0';
            await loadModal('Day', branch, { employeeId: button.dataset.employee, day: button.dataset.acDay, version }, 'Chi tiết chấm công'); return;
        }
    });
    document.addEventListener('change', event => {
        if (event.target.hasAttribute('data-ac-select-all')) event.target.closest('[data-closing-branch]').querySelectorAll('[data-ac-employee]').forEach(c => c.checked = !c.closest('[data-ac-person]').hidden && event.target.checked);
        const form = event.target.closest('[data-closing-filter]');
        if (form) { clearTimeout(filterTimer); form.requestSubmit(); }
    });
    document.addEventListener('input', event => {
        if (!event.target.hasAttribute('data-ac-keyword')) return;
        clearTimeout(filterTimer); filterRequest?.abort();
        filterTimer = setTimeout(() => root().querySelector('[data-closing-filter]').requestSubmit(), 350);
    });
    window.addEventListener('popstate', () => loadFilters(new URLSearchParams(location.search), 'none'));
    document.addEventListener('submit', async event => {
        const form = event.target;
        if (form.hasAttribute('data-ac-confirm')) {
            event.preventDefault(); if (!form.reportValidity()) return;
            const detail = form.closest('[data-closing-detail]'); const group = form.closest('[data-closing-branch]');
            const branch = detail?.dataset.branch || group.dataset.closingBranch;
            const data = new FormData(form); const baseData = command(branch);
            for (const [key, value] of baseData) if (!data.has(key)) data.set(key, value);
            if (detail) data.set('RowVersion', detail.dataset.rowVersion);
            if (!data.has('EmployeeIds')) group.querySelectorAll('[data-ac-employee]:checked').forEach(c => data.append('EmployeeIds', c.value));
            if (!data.getAll('EmployeeIds').length) { fail('Chọn ít nhất một nhân viên trong bảng.', group); return; }
            await post('Confirm', data, detail || group);
        }
        if (form.hasAttribute('data-closing-filter')) {
            event.preventDefault();
            if (form.reportValidity()) await loadFilters(new URLSearchParams(new FormData(form)));
        }
    });
    stats(); restorePeopleFilters(new URLSearchParams(location.search));
});
