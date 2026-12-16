document.addEventListener('DOMContentLoaded', () => {
    if (!document.querySelector('form[data-server-filter]')) return;
    let request, sequence = 0;
    async function load(url) {
        request?.abort(); request = new AbortController(); const serial = ++sequence;
        document.querySelector('.table-responsive')?.setAttribute('aria-busy', 'true');
        try {
            const response = await fetch(url, { credentials: 'same-origin', cache: 'no-store', signal: request.signal, headers: { 'X-List-Refresh': '1' } });
            if (!response.ok || response.redirected) throw new Error('Không thể tải danh sách. Kiểm tra kết nối và phiên đăng nhập.');
            const doc = new DOMParser().parseFromString(await response.text(), 'text/html');
            if (serial !== sequence) return;
            if (!doc.querySelector('.table-responsive') || !doc.querySelector('[data-server-paging]')) throw new Error('Phản hồi danh sách không hợp lệ.');
            const size = doc.querySelector('#pageSize')?.value;
            for (const selector of ['.table-responsive', '[data-server-paging]', '[data-server-total]', '[data-server-empty]']) {
                const current = document.querySelector(selector), next = doc.querySelector(selector);
                if (current && next) current.replaceWith(next);
            }
            if (size) document.querySelectorAll('[data-server-filter] input[name=pageSize]').forEach(input => input.value = size);
            history.replaceState(history.state, '', url);
            document.dispatchEvent(new Event('server-list-refreshed'));
            document.dispatchEvent(new Event('mobile-lists:refresh'));
        } catch (error) {
            if (error.name !== 'AbortError' && serial === sequence) window.alert(error.message);
        } finally {
            if (serial === sequence) document.querySelector('.table-responsive')?.removeAttribute('aria-busy');
        }
    }
    document.addEventListener('click', event => {
        const link = event.target.closest('[data-server-paging] a');
        if (!link || event.ctrlKey || event.metaKey || event.shiftKey || event.button !== 0) return;
        event.preventDefault(); void load(link.href);
    });
    document.addEventListener('submit', event => {
        const form = event.target;
        if (!form.matches('[data-server-filter],[data-server-paging] form')) return;
        // Export remains the full filtered server action and its normal file response.
        if (event.submitter?.hasAttribute('formaction')) return;
        event.preventDefault();
        const url = new URL(form.action || location.href, location.origin);
        url.search = new URLSearchParams(new FormData(form)).toString();
        void load(url.href);
    });
    for (const form of document.querySelectorAll('form[data-server-filter]')) {
        let timer;
        form.addEventListener('input', event => {
            if (!event.target.matches('input[type=search],input[type=text]')) return;
            clearTimeout(timer);
            timer = setTimeout(() => form.requestSubmit(), 400);
        });
        form.addEventListener('change', event => {
            if (event.target.matches('select,input[type=checkbox]')) { clearTimeout(timer); form.requestSubmit(); }
        });
        form.addEventListener('submit', () => clearTimeout(timer));
    }
});
