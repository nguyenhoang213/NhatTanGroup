(() => {
    'use strict';
    const selector = '[data-ajax-region="Attendance-Mappings"]';
    let pending = false;

    function status(row, message, success = false) {
        const box = row.querySelector('[data-mapping-status]');
        box.textContent = message;
        box.classList.toggle('text-success', success);
        box.classList.toggle('text-danger', !success);
    }

    // Block navigation/filter refresh while a write is in flight. Other unsaved IDs stay in place.
    document.addEventListener('click', event => {
        if (pending && event.target.closest(`${selector} a[href]`)) {
            event.preventDefault();
            event.stopPropagation();
        }
    }, true);

    document.addEventListener('submit', async event => {
        const form = event.target, region = form.closest(selector);
        if (!region || event.defaultPrevented) return;
        if (pending) { event.preventDefault(); return; }
        if (!form.matches('[data-mapping-save],[data-mapping-reprocess]')) return;
        event.preventDefault();
        if (region.getAttribute('aria-busy') === 'true') return;
        const row = form.closest('[data-mapping-row]');
        const payload = new FormData(form);
        const controls = [...region.querySelectorAll('button[type=submit],form[method=get] input,form[method=get] select'),
            ...row.querySelectorAll('.mapping-code-input')].map(control => ({ control, disabled: control.disabled }));
        pending = true;
        region.setAttribute('aria-busy', 'true');
        controls.forEach(item => item.control.disabled = true);
        status(row, form.hasAttribute('data-mapping-save') ? 'Đang lưu…' : 'Đang xử lý lại…', true);
        try {
            const response = await fetch(form.action, {
                method: 'POST', body: payload, credentials: 'same-origin', cache: 'no-store',
                headers: { 'X-Mapping-Inline': '1', 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (response.redirected || !(response.headers.get('Content-Type') || '').includes('application/json')) {
                throw new Error(response.status === 403 ? 'Bạn không có quyền thực hiện thao tác này.' :
                    'Không nhận được kết quả. Kiểm tra phiên đăng nhập và tải lại để đối chiếu trước khi thử lại.');
            }
            const result = await response.json();
            if (!response.ok || !result.success) throw new Error(result.message || 'Không thể thực hiện thao tác này.');
            if (form.hasAttribute('data-mapping-save')) {
                form.elements.namedItem('Id').value = result.id;
                form.elements.namedItem('Version').value = result.version;
                form.elements.namedItem('DeviceEmployeeCode').value = result.code;
                const link = row.querySelector('[data-mapping-detail]');
                // Use the server-rendered route so this also works under a virtual directory.
                const detail = new URL(form.action, location.href);
                detail.searchParams.set('id', result.id);
                link.href = detail.href;
                link.hidden = false;
                const reprocess = row.querySelector('[data-mapping-reprocess]');
                if (reprocess) {
                    reprocess.elements.namedItem('id').value = result.id;
                    reprocess.querySelector('button').hidden = false;
                }
            }
            status(row, result.message, true);
            document.dispatchEvent(new Event('notifications-changed'));
        } catch (error) {
            status(row, error instanceof TypeError ?
                'Mất kết nối. Giữ nguyên dữ liệu đang nhập; tải lại để đối chiếu kết quả trước khi thử lại.' : error.message);
        } finally {
            pending = false;
            region.removeAttribute('aria-busy');
            controls.forEach(item => item.control.disabled = item.disabled);
        }
    }, true);
})();
