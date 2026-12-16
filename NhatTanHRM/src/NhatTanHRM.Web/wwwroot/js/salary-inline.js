window.AppForms.register('salary-inline', scope => {
    'use strict';
    const grid = scope.querySelector('#salary-grid'), node = scope.querySelector('#salary-inline-modal');
    if (!grid || !node) return;
    const modal = bootstrap.Modal.getOrCreateInstance(node), form = node.querySelector('form');
    let activeRow, copied, busy = false, requestId, closePending = false;
    node.addEventListener('shown.bs.modal', () => { if (closePending) modal.hide(); });
    node.addEventListener('hidden.bs.modal', () => { closePending = false; });
    const status = scope.querySelector('#salary-inline-status');
    function toggle(row, editing) {
        row.querySelectorAll('[data-salary-display],[data-salary-inline]').forEach(el => el.hidden = editing);
        row.querySelectorAll('[data-salary-amount],[data-salary-days],[data-salary-inline-save],[data-salary-inline-cancel]').forEach(el => el.hidden = !editing);
    }
    scope.addEventListener('click', event => {
        const row = event.target.closest('tr[data-salary-config]');
        if (!row || busy) return;
        if (event.target.closest('[data-salary-inline]')) { toggle(row, true); row.querySelector('[data-salary-amount]').focus(); }
        if (event.target.closest('[data-salary-inline-cancel]')) {
            const data = JSON.parse(row.dataset.salaryConfig);
            row.querySelector('[data-salary-amount]').value = data.monthlySalary; row.querySelector('[data-salary-days]').value = data.requiredDays; toggle(row, false);
        }
        if (event.target.closest('[data-salary-copy]')) {
            copied = JSON.parse(row.dataset.salaryConfig);
            status.textContent = 'Đã sao chép cấu hình. Mở Thiết lập / lịch sử của nhân viên nhận và chọn Dán cấu hình; kiểm tra đầy đủ trước khi lưu.';
        }
        if (event.target.closest('[data-salary-inline-save]')) {
            if (![...row.querySelectorAll('[data-salary-amount],[data-salary-days]')].every(i => i.value !== '' && i.reportValidity())) return;
            activeRow = row; requestId = crypto.randomUUID();
            node.querySelector('[data-salary-inline-summary]').textContent = 'Tạo phiên bản lương mới cho ' + row.querySelector('.salary-detail').textContent;
            node.querySelector('[data-salary-inline-error]').classList.add('d-none');
            node.querySelector('[data-salary-inline-result]').textContent = ''; modal.show();
        }
    });
    // The existing salary editor continues to validate template parameters and persist the copy.
    const detail = scope.querySelector('#salary-detail-body');
    new MutationObserver(() => {
        const target = detail.querySelector('#salary-form');
        if (!copied || !target || target.querySelector('[data-salary-paste]')) return;
        const paste = document.createElement('button'); paste.type = 'button'; paste.className = 'btn btn-outline-secondary mb-3'; paste.dataset.salaryPaste = '';
        paste.textContent = 'Dán cấu hình đã sao chép'; target.prepend(paste);
        paste.addEventListener('click', () => {
            const template = target.querySelector('#salary-template-version');
            if (![...template.options].some(o => o.value === String(copied.templateVersionId))) { status.textContent = 'Mẫu nguồn không khả dụng cho nhân viên nhận. Chọn mẫu hợp lệ trong biểu mẫu.'; return; }
            template.value = String(copied.templateVersionId); template.dispatchEvent(new Event('change', { bubbles: true }));
            const amount = target.querySelector('#salary-amount'); amount.value = copied.monthlySalary; amount.dispatchEvent(new Event('input', { bubbles: true }));
            const days = target.querySelector('#salary-required'); days.value = copied.requiredDays; days.dispatchEvent(new Event('input', { bubbles: true }));
            target.querySelectorAll('#salary-personal-fields input').forEach(i => { i.value = copied.parameters[i.dataset.code] ?? ''; });
            paste.textContent = 'Đã dán. Kiểm tra ngày hiệu lực và lý do trước khi lưu.';
        });
    }).observe(detail, { childList: true, subtree: true });
    form.addEventListener('submit', async event => {
        event.preventDefault(); if (busy || !activeRow || !form.reportValidity()) return;
        const error = node.querySelector('[data-salary-inline-error]'), result = node.querySelector('[data-salary-inline-result]');
        const button = form.querySelector('[type=submit]'); busy = true; button.disabled = true; error.classList.add('d-none'); result.textContent = 'Đang lưu…';
        const data = { ...JSON.parse(activeRow.dataset.salaryConfig), requestId, monthlySalary: activeRow.querySelector('[data-salary-amount]').value,
            requiredDays: activeRow.querySelector('[data-salary-days]').value, effectiveFrom: node.querySelector('#salary-inline-from').value, reason: node.querySelector('#salary-inline-reason').value };
        let persisted = false;
        try {
            const response = await fetch('/SalarySettings/Save', { method: 'POST', cache: 'no-store', headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': scope.querySelector('[name=__RequestVerificationToken]').value }, body: JSON.stringify(data) });
            if (response.redirected) throw new Error('Phiên đăng nhập đã hết hạn. Đăng nhập lại để tiếp tục.');
            const payload = await response.json(); if (!response.ok) throw new Error(payload.message || 'Chưa lưu được. Kiểm tra quyền và phiên bản.');
            persisted = true;
            // Refresh through the existing list lifecycle; retained selection and drafts are not silently reused.
            result.textContent = 'Đã lưu phiên bản mới.'; status.textContent = 'Đã lưu. Đang tải lại bảng để lấy phiên bản mới…';
            const page = await fetch(scope.dataset.workspaceUrl || location.href, { cache: 'no-store' });
            if (!page.ok || page.redirected) throw new Error('Đã lưu; chưa tải lại được bảng.');
            const doc = new DOMParser().parseFromString(await page.text(), 'text/html');
            const next = doc.querySelector('tr[data-employee="' + data.employeeId + '"]');
            if (!next) throw new Error('Đã lưu; nhân viên không còn trong bộ lọc. Làm mới bảng để đối chiếu.');
            activeRow.replaceWith(next); status.textContent = 'Đã lưu phiên bản mới; giữ nguyên bộ lọc và vị trí bảng.'; closePending = true; modal.hide();
        } catch (e) {
            error.textContent = e.message; error.classList.remove('d-none'); result.textContent = persisted ? 'Đã lưu, không gửi lại.' : 'Chưa có xác nhận lưu.';
            if (persisted) activeRow.querySelectorAll('button,input').forEach(control => control.disabled = true);
        } finally { busy = false; button.disabled = persisted; }
    });
});
