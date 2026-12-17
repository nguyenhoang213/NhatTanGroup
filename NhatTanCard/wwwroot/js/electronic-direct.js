(() => {
    const form = document.getElementById('electronic-direct-form');
    if (!form) return;
    const body = document.getElementById('direct-lines');
    const template = document.getElementById('direct-line-template');
    const company = form.querySelector('select[name=CompanyId]');
    const status = form.querySelector('[data-direct-status]');
    let previewTimer, previewVersion = 0, saving = false;
    const display = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 2 });
    const rows = () => [...body.rows];
    const integer = value => /^(?:\d+|\d{1,3}([., ])\d{3}(?:\1\d{3})*)$/.test(String(value).trim()) ? Number(String(value).replace(/[., ]/g, '')) : 0;
    const canOverride = () => form.dataset.override.split(',').includes(company.value);
    const showProfit = () => form.dataset.profit.split(',').includes(company.value);
    function scope(select) {
        for (const option of select.options) if (option.value) option.hidden = option.disabled = option.dataset.company !== company.value;
        if (select.selectedOptions[0]?.disabled) select.value = '';
        select.dispatchEvent(new Event('card:refresh'));
    }
    function state(row) {
        const product = row.querySelector('.product').selectedOptions[0];
        const pin = product?.dataset.pincode === 'true';
        const qty = row.querySelector('.qty'), nominal = row.querySelector('.nominal');
        qty.disabled = !pin; qty.required = pin; nominal.readOnly = pin; nominal.required = !pin;
        if (!pin) qty.value = '';
        else nominal.value = qty.value ? display.format(integer(qty.value) * Number(product.dataset.face)) : '';
        row.querySelector('.buy-rate').readOnly = !canOverride();
        row.querySelector('.sell-rate').readOnly = !canOverride();
    }
    function totals() {
        ++previewVersion; clearTimeout(previewTimer);
        let nominal = 0, purchase = 0, sale = 0, complete = true;
        for (const row of rows()) {
            state(row);
            const n = integer(row.querySelector('.nominal').value);
            const buy = row.querySelector('.buy-rate'), sell = row.querySelector('.sell-rate');
            const valid = n > 0 && buy.value !== '' && sell.value !== '' && buy.validity.valid && sell.validity.valid;
            const bought = valid ? Math.round(n * (1 - cardRate.number(buy.value) / 100) * 100) / 100 : 0;
            const sold = valid ? Math.round(n * (1 - cardRate.number(sell.value) / 100) * 100) / 100 : 0;
            row.querySelector('[data-direct-line-profit]').textContent = valid && showProfit() ? display.format(sold - bought) : '—';
            nominal += n; purchase += bought; sale += sold;
            complete &&= valid;
        }
        for (const [name, value] of Object.entries({ nominal, purchase, sale, profit: sale - purchase }))
            form.querySelector(`[data-direct-total=${name}]`).textContent = name === 'profit' && !showProfit() ? '—' : name === 'nominal' || complete ? display.format(value) : '—';
        for (const name of ['commission', 'net']) form.querySelector(`[data-direct-total=${name}]`).textContent = '—';
        form.querySelector('[data-direct-count]').textContent = rows().length + ' dòng sản phẩm';
        form.elements.Rows.value = JSON.stringify(rows().map(row => ({ productId: Number(row.querySelector('.product').value),
            quantity: row.querySelector('.qty').disabled ? 0 : integer(row.querySelector('.qty').value), nominal: integer(row.querySelector('.nominal').value),
            buyRate: row.dataset.manual === 'true' && row.querySelector('.buy-rate').value !== '' ? cardRate.number(row.querySelector('.buy-rate').value) : null,
            sellRate: row.dataset.manualSell === 'true' && row.querySelector('.sell-rate').value !== '' ? cardRate.number(row.querySelector('.sell-rate').value) : null })));
        if (complete && form.elements.SupplierId.value && form.elements.CustomerId.value && form.elements.Date.value && !saving) previewTimer = setTimeout(preview, 350);
    }
    async function preview() {
        clearTimeout(previewTimer);
        if (!form.elements.SupplierId.value || !form.elements.CustomerId.value) return;
        const version = ++previewVersion;
        try {
            const data = await cardRequest(form.dataset.preview, { method: 'POST', body: new FormData(form), headers: { Accept: 'application/json' } });
            if (version !== previewVersion) return;
            for (const name of ['nominal', 'purchase', 'sale', 'profit', 'commission', 'net'])
                form.querySelector(`[data-direct-total=${name}]`).textContent = data[name] == null ? '—' : display.format(data[name]);
            status.textContent = data.supplierAfter < 0 || data.customerAfter < 0 ? 'Số dư dự kiến âm. Chỉ hoàn tất nếu đối tác được phép giao dịch công nợ.' : 'Đã kiểm tra tiền nhập, tiền xuất và hoa hồng dự kiến.';
        } catch (failure) { if (version === previewVersion) status.textContent = failure.message; }
    }
    async function quote(row) {
        const productId = row.querySelector('.product').value;
        const key = [company.value, form.elements.SupplierId.value, form.elements.CustomerId.value, productId, form.elements.Date.value].join('|');
        row.dataset.quote = key;
        const messages = [];
        await Promise.all([false, true].map(async outgoing => {
            const field = row.querySelector(outgoing ? '.sell-rate' : '.buy-rate');
            if (!outgoing && row.dataset.manual === 'true') return;
            if (outgoing && row.dataset.manualSell === 'true') return;
            field.value = '';
            const partnerId = outgoing ? form.elements.CustomerId.value : form.elements.SupplierId.value;
            if (!productId || !partnerId || !company.value) return;
            try {
                const query = new URLSearchParams({ company: company.value, partnerId, productId, outgoing: String(outgoing), date: form.elements.Date.value, nominal: '0', quantity: '0' });
                const response = await fetch(form.dataset.quote + '?' + query, { headers: { Accept: 'application/json' } });
                const data = await response.json();
                if (row.dataset.quote !== key) return;
                if (row.dataset[outgoing ? 'manualSell' : 'manual'] === 'true') return;
                if (!response.ok) throw Error(!data.message || /Chưa có chiết khấu/i.test(data.message) ? 'Thiếu chiết khấu' : data.message);
                field.value = cardRate.format(data.rate);
            } catch (failure) { if (row.dataset.quote === key) messages.push(failure.message); }
        }));
        if (row.dataset.quote !== key) return;
        row.querySelector('.line-error').textContent = [...new Set(messages)].join(' ');
        totals();
    }
    function add(saved = {}) {
        if (rows().length >= 200) return;
        const row = template.content.firstElementChild.cloneNode(true); body.append(row);
        scope(row.querySelector('.product'));
        row.querySelector('.product').value = saved.productId || '';
        row.querySelector('.qty').value = saved.quantity ? display.format(saved.quantity) : '';
        row.querySelector('.nominal').value = saved.nominal ? display.format(saved.nominal) : '';
        row.dataset.manual = String(saved.buyRate != null);
        row.dataset.manualSell = String(saved.sellRate != null);
        row.querySelector('.buy-rate').value = cardRate.format(saved.buyRate);
        row.querySelector('.sell-rate').value = cardRate.format(saved.sellRate);
        row.querySelector('.product').addEventListener('change', () => { row.dataset.manual = 'false'; row.dataset.manualSell = 'false'; row.querySelector('.nominal').value = ''; quote(row); totals(); });
        for (const [selector, flag] of [['.buy-rate', 'manual'], ['.sell-rate', 'manualSell']])
            row.querySelector(selector).addEventListener('input', () => { row.dataset[flag] = String(row.querySelector(selector).value !== ''); totals(); if (row.dataset[flag] === 'true') row.querySelector('.line-error').textContent = ''; else quote(row); });
        for (const name of ['qty', 'nominal']) row.querySelector('.' + name).addEventListener('input', () => {
            const input = row.querySelector('.' + name);
            const digitsLeft = input.value.slice(0, input.selectionStart).replace(/[^0-9]/g, '').length;
            const digits = input.value.replace(/[^0-9]/g, '').replace(/^0+(?=\d)/, '');
            input.value = digits.replace(/\B(?=(\d{3})+(?!\d))/g, '.');
            let caret = 0, remaining = Math.min(digitsLeft, digits.length);
            while (remaining > 0 && caret < input.value.length) if (input.value[caret++] !== '.') remaining--;
            input.setSelectionRange(caret, caret);
            totals();
        });
        row.querySelector('[data-remove-direct]').addEventListener('click', () => { row.remove(); if (!rows().length) add(); totals(); });
        state(row); quote(row); totals();
        return row;
    }
    function updateCompany() {
        scope(form.elements.SupplierId); scope(form.elements.CustomerId);
        for (const row of rows()) { scope(row.querySelector('.product')); quote(row); }
        form.querySelector('[data-direct-post]').hidden = !form.dataset.confirmCompanies.split(',').includes(company.value);
        totals();
    }
    company.addEventListener('change', updateCompany);
    for (const name of ['SupplierId', 'CustomerId', 'Date']) form.elements[name].addEventListener('change', () => rows().forEach(quote));
    form.querySelector('[data-add-direct]').addEventListener('click', () => add()?.querySelector('.product').focus());
    form.querySelector('[data-direct-preview]').addEventListener('click', preview);
    form.addEventListener('keydown', event => {
        if (event.key !== 'Enter' || !event.target.matches('input:not([type=hidden])')) return;
        event.preventDefault();
        const inputs = [...form.querySelectorAll('input:not([type=hidden]),select,button')].filter(input => !input.disabled && input.getClientRects().length);
        inputs[inputs.indexOf(event.target) + 1]?.focus();
    });
    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (saving) return;
        totals();
        if (event.submitter?.value === 'true' && !confirm(form.elements.PostedEdit.value.toLowerCase() === 'true' ? 'Lưu thay đổi và cập nhật số dư, giá vốn của cả hai phiếu?' : 'Hoàn tất và ghi sổ cả hai phiếu nhập – xuất?')) return;
        const data = new FormData(form); data.set('confirm', event.submitter?.value || 'false');
        clearTimeout(previewTimer); ++previewVersion; saving = true; form.inert = true;
        status.textContent = 'Đang lưu cặp phiếu…';
        try {
            const result = await cardRequest(form.action, { method: 'POST', body: data, headers: { 'X-Requested-With': 'XMLHttpRequest', Accept: 'application/json' } });
            if (!result.saved || !result.redirectUrl) throw Error('Chưa nhận được xác nhận lưu. Kiểm tra danh sách trước khi thao tác lại.');
            location.assign(result.redirectUrl);
        } catch (failure) { saving = false; form.inert = false; status.textContent = failure instanceof TypeError ? 'Mất kết nối. Kiểm tra trạng thái cặp phiếu trước khi thử lại.' : failure.message; }
    });
    let saved = [];
    try { saved = JSON.parse(form.elements.Rows.value); } catch {}
    if (saved.length) saved.forEach(add); else add();
    updateCompany();
})();
