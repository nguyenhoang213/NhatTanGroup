(() => {
    if (!document.querySelector('[data-statistics-filter]')) return;
    let active;
    async function load(url) {
        active?.abort(); active = new AbortController();
        const signal = active.signal;
        try {
            const response = await fetch(url, { signal, headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            if (!response.ok) throw Error(response.status === 403 ? 'Bạn không có quyền xem thống kê này.' : 'Không tải được thống kê. Kiểm tra bộ lọc.');
            const html = new DOMParser().parseFromString(await response.text(), 'text/html');
            const content = html.querySelector('main.content');
            if (!content || !content.querySelector('[data-statistics-filter]')) throw Error('Phiên đăng nhập đã hết hạn. Tải lại trang để đăng nhập.');
            document.querySelector('main.content').replaceChildren(...content.childNodes);
            history.replaceState(null, '', url);
            document.dispatchEvent(new Event('card:content-updated'));
        } catch (failure) { if (failure.name !== 'AbortError') document.querySelector('[data-statistics-error]').textContent = failure.message; }
    }
    document.addEventListener('change', event => {
        const form = event.target.closest('[data-statistics-filter]');
        if (!form || !form.checkValidity()) return;
        load('/Reports/Statistics?' + new URLSearchParams(new FormData(form)));
    });
    document.addEventListener('submit', event => {
        if (!event.target.matches('[data-statistics-filter]')) return;
        event.preventDefault(); load('/Reports/Statistics?' + new URLSearchParams(new FormData(event.target)));
    });
    document.addEventListener('click', event => {
        const tab = event.target.closest('[data-statistics-tabs] a');
        if (!tab || event.ctrlKey || event.metaKey || event.shiftKey || event.button !== 0) return;
        event.preventDefault(); load(tab.href);
    });
})();
