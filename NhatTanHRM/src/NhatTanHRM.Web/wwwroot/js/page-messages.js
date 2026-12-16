(() => {
    'use strict';
    function host() {
        let node = document.querySelector('main.content > [data-page-messages],#pageMessages');
        if (!node) {
            const content = document.querySelector('main.content');
            if (!content) return null;
            node = document.createElement('div'); node.id = 'pageMessages'; node.dataset.pageMessages = '';
            node.setAttribute('aria-live', 'polite'); content.prepend(node);
        }
        return node;
    }
    function show(text, type = 'success') {
        if (typeof text !== 'string' || !text.trim()) return;
        const target = host(); if (!target) return;
        if (!['success', 'danger', 'warning', 'info'].includes(type)) type = 'danger';
        const alert = document.createElement('div');
        alert.className = 'alert alert-' + type + ' alert-dismissible'; alert.dataset.pageMessage = type;
        alert.setAttribute('role', type === 'danger' ? 'alert' : 'status');
        const message = document.createElement('span'); message.className = 'page-message-text'; message.textContent = text;
        const close = document.createElement('button'); close.type = 'button'; close.className = 'btn-close';
        close.dataset.bsDismiss = 'alert'; close.setAttribute('aria-label', 'Đóng thông báo');
        alert.append(message, close); target.replaceChildren(alert);
    }
    function take(doc) {
        const sources = [...doc.querySelectorAll('[data-page-messages]')];
        const messages = sources.flatMap(source => [...source.querySelectorAll('[data-page-message]')]);
        const target = host();
        if (messages.length && target) {
            target.replaceChildren();
            const seen = new Set();
            for (const message of messages) {
                const key = message.dataset.pageMessage + ':' + message.textContent.trim();
                if (!seen.has(key)) { seen.add(key); target.append(document.importNode(message, true)); }
            }
        }
        sources.forEach(source => source.remove());
    }
    function errorText(data, fallback) {
        const details = data?.errors && typeof data.errors === 'object'
            ? Object.entries(data.errors).flatMap(([field, values]) => (Array.isArray(values) ? values : [values])
                .filter(value => typeof value === 'string').map(value => field ? field + ': ' + value : value)) : [];
        return [...new Set([data?.message, data?.detail, ...details].filter(value => typeof value === 'string' && value.trim()))].join('\n') || fallback;
    }
    async function responseError(response, fallback) {
        const type = response.headers.get('content-type') || '';
        if (response.status < 500) {
            try {
                if (type.includes('json')) {
                    const data = await response.clone().json();
                    return errorText(data, fallback);
                }
                if (type.includes('text/plain')) return (await response.clone().text()).trim().slice(0, 4000) || fallback;
            } catch { /* Keep the status-specific explanation if the body is not readable. */ }
        }
        return ({ 400: 'Thông tin gửi lên không hợp lệ. Kiểm tra các trường và thử lại.',
            401: 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.',
            403: 'Bạn không có quyền thực hiện thao tác này.', 404: 'Không tìm thấy bản ghi; dữ liệu có thể đã bị xóa.',
            409: 'Dữ liệu đã được người khác cập nhật. Tải lại và đối chiếu trước khi lưu.',
            413: 'Tệp hoặc dữ liệu gửi lên vượt kích thước cho phép.',
            429: 'Bạn thao tác quá nhanh. Vui lòng chờ một lúc rồi thử lại.' })[response.status]
            || (response.status >= 500 ? 'Máy chủ không xử lý được yêu cầu (HTTP ' + response.status + '). Vui lòng thử lại; nếu lỗi tiếp diễn, cung cấp thao tác và thời điểm lỗi cho quản trị viên.' : fallback);
    }
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-page-messages] [data-bs-dismiss="alert"]');
        if (!button) return;
        event.preventDefault(); event.stopImmediatePropagation(); button.closest('[data-page-message]')?.remove();
    });
    window.PageMessages = { show, take, responseError, errorText };
})();
