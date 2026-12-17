(() => {
    if (!document.querySelector('[data-price-grid]')) return;
    let pending;
    async function load(url) {
        pending?.abort(); pending = new AbortController();
        try {
            const response = await fetch(url, { signal: pending.signal, headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            if (!response.ok) throw Error('Không tải được bảng giá. Kiểm tra công ty và đối tác.');
            const content = new DOMParser().parseFromString(await response.text(), 'text/html').querySelector('main.content');
            if (!content?.querySelector('[data-price-grid]')) throw Error('Phiên đăng nhập đã hết hạn. Tải lại trang.');
            document.querySelector('main.content').replaceChildren(...content.childNodes); history.replaceState(null, '', url);
            document.dispatchEvent(new Event('card:content-updated'));
        } catch (failure) { if (failure.name !== 'AbortError') document.querySelector('[data-price-error]').textContent = failure.message; }
    }
    document.addEventListener('click', event => {
        const tab = event.target.closest('[data-price-tabs] a');
        if (tab && !event.ctrlKey && !event.metaKey && !event.shiftKey && event.button === 0) { event.preventDefault(); load(tab.href); return; }
        const fill = event.target.closest('[data-price-fill]');
        if (!fill) return;
        const form = fill.form, bulk = form.querySelector('[data-price-bulk]');
        if (!bulk.value || !bulk.reportValidity()) return;
        form.querySelectorAll('tr[data-price-product]').forEach(row => { if (row.querySelector('.mark').checked) { const input = row.querySelector('.rate'); input.value = cardRate.format(bulk.value); input.dispatchEvent(new Event('input', { bubbles: true })); } });
    });
    document.addEventListener('change', event => {
        if (event.target.matches('[data-price-all]')) { event.target.form.querySelectorAll('.mark').forEach(input => input.checked = event.target.checked); return; }
        const form = event.target.closest('[data-price-scope]');
        if (!form || !form.checkValidity()) return;
        const data = new FormData(form); if (event.target.name === 'company') data.delete('partner');
        load('/ElectronicCards/Prices?' + new URLSearchParams(data));
    });
    document.addEventListener('submit', async event => {
        if (event.target.matches('[data-price-scope]')) { event.preventDefault(); load('/ElectronicCards/Prices?' + new URLSearchParams(new FormData(event.target))); return; }
        const form = event.target;
        if (!form.matches('[data-price-grid]')) return;
        event.preventDefault(); if (form.dataset.busy) return;
        const error = form.querySelector('[data-price-error]'); error.textContent = '';
        const rows = [...form.querySelectorAll('tr[data-price-product]')].filter(row => {
            const input = row.querySelector('.rate'); return input.value !== cardRate.format(input.dataset.original);
        }).map(row => { const input = row.querySelector('.rate'); return { productId: Number(row.dataset.priceProduct), rate: input.value === '' ? null : cardRate.number(input.value), originalId: input.dataset.rateId ? Number(input.dataset.rateId) : null, originalRate: input.dataset.original ? cardRate.number(input.dataset.original) : null }; });
        if (!rows.length) { error.textContent = 'Chưa có thay đổi để lưu.'; return; }
        form.elements.rows.value = JSON.stringify(rows);
        form.dataset.busy = 'true'; form.inert = true;
        try {
            const response = await cardRequest(form.action, { method: 'POST', body: new FormData(form), headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } });
            await load(response.redirectUrl);
        } catch (failure) { error.textContent = failure.message; }
        finally { delete form.dataset.busy; form.inert = false; }
    });
})();