(() => {
    const form = document.getElementById('electronic-document-form');
    if (!form) return;
    const body = document.getElementById('electronic-lines');
    const template = document.getElementById('electronic-line-template');
    const company = form.querySelector('select[name=CompanyId]');
    const partner = form.elements.PartnerId;
    const status = form.querySelector('[data-editor-status]');
    const display = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 2 });
    const integer = value => {
        const text = String(value).trim();
        if (!/^(?:\d+|\d{1,3}([., ])\d{3}(?:\1\d{3})*)$/.test(text)) return NaN;
        return Number(text.replace(/[., ]/g, ''));
    };
    let timer, previewRequest = 0;
    const canOverride = () => form.dataset.override.split(',').includes(company.value);
    const fields = () => Array.from(body.rows);
    function options(select) {
        for (const option of select.options) {
            if (!option.value) continue;
            option.disabled = option.dataset.company !== company.value;
            option.hidden = option.disabled;
        }
        if (select.selectedOptions[0]?.disabled) select.value = '';
        select.dispatchEvent(new Event('card:refresh'));
    }
    function rowState(row) {
        const option = row.querySelector('.product').selectedOptions[0];
        const pin = option?.dataset.pincode === 'true';
        const qty = row.querySelector('.qty');
        const nominal = row.querySelector('.nominal');
        const rate = row.querySelector('.rate');
        qty.disabled = !pin; qty.required = pin; nominal.readOnly = pin; nominal.required = !pin;
        if (!pin) qty.value = '';
        if (pin) nominal.value = Number.isFinite(integer(qty.value)) ? display.format(integer(qty.value) * Number(option.dataset.face)) : '';
        rate.readOnly = !canOverride();
        const cost = row.querySelector('.manual-cost');
        const untracked = pin && option.dataset.trackStock === 'false' && form.elements.Outgoing.value.toLowerCase() === 'true';
        if (cost) { cost.closest('label').hidden = !untracked; cost.disabled = !untracked; cost.readOnly = !canOverride(); }
        const total = integer(nominal.value);
        row.querySelector('.line-amount').textContent = total > 0 && rate.value !== '' && rate.validity.valid ? display.format(total * (1 - cardRate.number(rate.value) / 100)) : '—';
    }
    function serialize() {
        form.elements.Rows.value = JSON.stringify(fields().map(row => ({ productId: Number(row.querySelector('.product').value),
            quantity: row.querySelector('.qty').disabled || row.querySelector('.qty').value === '' ? 0 : integer(row.querySelector('.qty').value), nominal: row.querySelector('.nominal').value === '' ? 0 : integer(row.querySelector('.nominal').value),
            rate: row.dataset.manual === 'true' ? cardRate.number(row.querySelector('.rate').value) : null,
            cost: row.querySelector('.manual-cost') && !row.querySelector('.manual-cost').disabled && row.querySelector('.manual-cost').value !== '' ? Number(row.querySelector('.manual-cost').value) : null })));
    }
    function totals() {
        ++previewRequest;
        for (const name of ['balance', 'expected']) form.querySelector(`[data-total=${name}]`).textContent = '—';
        status.textContent = '';
        let nominal = 0, amount = 0;
        for (const row of fields()) {
            rowState(row);
            const n = integer(row.querySelector('.nominal').value), r = row.querySelector('.rate').value;
            if (Number.isFinite(n)) nominal += n;
            if (Number.isFinite(n) && r !== '' && row.querySelector('.rate').validity.valid) amount += Math.round((n * (1 - cardRate.number(r) / 100) + Number.EPSILON) * 100) / 100;
        }
        for (const [name, value] of Object.entries({ nominal, amount, discount: nominal - amount })) form.querySelector(`[data-total=${name}]`).textContent = display.format(value);
        serialize();
        clearTimeout(timer);
        timer = setTimeout(preview, 400);
    }
    async function quote(row) {
        const product = row.querySelector('.product');
        const rate = row.querySelector('.rate');
        const error = row.querySelector('.line-error');
        const key = [company.value, partner.value, product.value, form.elements.Date.value].join('|');
        row.dataset.quote = key;
        if (!product.value || !partner.value) {
            if (row.dataset.manual !== 'true') rate.value = '';
            totals(); return;
        }
        if (row.dataset.manual !== 'true') rate.value = '';
        try {
            const query = new URLSearchParams({ company: company.value, partnerId: partner.value, productId: product.value,
                outgoing: form.elements.Outgoing.value, date: form.elements.Date.value, nominal: '0', quantity: '0' });
            const response = await fetch(form.dataset.rate + '?' + query, { headers: { Accept: 'application/json' } });
            const data = await response.json();
            if (row.dataset.quote !== key) return;
            if (!response.ok) throw Error(data.message || 'Không lấy được chiết khấu.');
            if (row.dataset.manual !== 'true') rate.value = cardRate.format(data.rate);
            error.textContent = '';
        } catch (errorValue) {
            if (row.dataset.quote !== key) return;
            error.textContent = row.dataset.manual === 'true' ? '' : errorValue.message;
        }
        totals();
    }
    async function preview() {
        if (!company.value || !partner.value || fields().some(row => !row.querySelector('.product').value || !integer(row.querySelector('.nominal').value))) return;
        const current = ++previewRequest;
        serialize();
        try {
            const response = await fetch(form.dataset.preview, { method: 'POST', body: new FormData(form), headers: { Accept: 'application/json' } });
            const data = await response.json();
            if (current !== previewRequest) return;
            if (!response.ok) throw Error(data.message || 'Không kiểm tra được phiếu.');
            for (const name of ['nominal', 'discount', 'amount', 'balance', 'expected']) form.querySelector(`[data-total=${name}]`).textContent = display.format(data[name]);
            status.textContent = data.expected < 0 ? 'Số dư dự kiến âm. Chỉ ghi sổ nếu đối tác được phép công nợ.' : 'Dữ liệu và số tiền đã được kiểm tra.';
        } catch (error) { if (current === previewRequest) status.textContent = error.message; }
    }
    function add(input = {}) {
        const row = template.content.firstElementChild.cloneNode(true);
        body.append(row);
        const select = row.querySelector('.product'); options(select);
        select.value = input.productId || '';
        row.querySelector('.qty').value = input.quantity ? display.format(input.quantity) : '';
        row.querySelector('.nominal').value = input.nominal ? display.format(input.nominal) : '';
        if (input.rate != null) { row.dataset.manual = 'true'; row.querySelector('.rate').value = cardRate.format(input.rate); }
        if (input.cost != null && row.querySelector('.manual-cost')) row.querySelector('.manual-cost').value = input.cost;
        row.querySelector('.manual-cost')?.addEventListener('input', totals);
        select.addEventListener('change', () => { row.dataset.manual = 'false'; row.querySelector('.nominal').value = ''; rowState(row); quote(row); totals(); });
        row.querySelector('.rate').addEventListener('input', () => {
            row.dataset.manual = row.querySelector('.rate').value === '' ? 'false' : 'true';
            row.querySelector('.line-error').textContent = '';
            if (row.dataset.manual === 'false') quote(row);
            totals();
        });
        for (const name of ['qty', 'nominal']) row.querySelector('.' + name).addEventListener('input', () => {
            const inputField = row.querySelector('.' + name); const value = integer(inputField.value);
            if (Number.isSafeInteger(value)) inputField.value = display.format(value);
            totals();
        });
        row.querySelector('[data-remove-electronic]').addEventListener('click', () => { row.remove(); if (!body.rows.length) add(); totals(); });
        rowState(row); quote(row); return row;
    }
    company.addEventListener('change', () => {
        options(partner);
        for (const row of fields()) { options(row.querySelector('.product')); row.dataset.manual = 'false'; quote(row); }
        form.querySelector('[data-electronic-post]').hidden = !form.dataset.confirmCompanies.split(',').includes(company.value);
        totals();
    });
    partner.addEventListener('change', () => { fields().forEach(row => { row.dataset.manual = 'false'; quote(row); }); totals(); });
    form.elements.Date.addEventListener('change', () => { fields().forEach(quote); totals(); });
    form.querySelector('[data-add-electronic]').addEventListener('click', () => add().querySelector('.product').focus());
    form.querySelector('[data-electronic-preview]').addEventListener('click', preview);
    form.addEventListener('keydown', event => {
        if (event.key !== 'Enter' || event.defaultPrevented || !event.target.matches('input:not([type=hidden])')) return;
        event.preventDefault();
        const inputs = Array.from(form.querySelectorAll('input:not([type=hidden]),select,button')).filter(x => !x.disabled && x.getClientRects().length);
        inputs[inputs.indexOf(event.target) + 1]?.focus();
    });
    form.addEventListener('submit', event => {
        serialize();
        if (event.submitter?.value === 'true' && !confirm('Ghi sổ phiếu và cập nhật số dư/tồn điện tử?')) event.preventDefault();
    });
    options(partner);
    try { const saved = JSON.parse(form.elements.Rows.value); if (saved.length) saved.forEach(add); else add(); } catch { add(); }
    form.querySelector('[data-electronic-post]').hidden = !form.dataset.confirmCompanies.split(',').includes(company.value);
    totals();
})();
