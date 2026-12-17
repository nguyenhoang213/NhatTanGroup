(() => {
    const form = document.getElementById('document-form');
    if (!form) return;
    const get = id => document.getElementById(id);
    const company = get('CompanyId');
    const partner = get('PartnerId');
    const discountMode = get('ReconcileDiscountSeparately');
    const body = get('line-items');
    const template = get('line-template');
    const groupContainer = get('serial-groups');
    const hidden = get('document-rows');
    const saleDraft = get('sale-draft');
    const kind = form.elements.Kind.value;
    const reversal = form.dataset.reversal === 'true';
    const allowed = form.dataset.confirmCompanies.split(',');
    const number = new Intl.NumberFormat('vi-VN');
    let requestVersion = 0;
    const cents = value => {
        const digits = number.format(value / 100n);
        const fraction = value % 100n;
        return fraction === 0n ? digits : digits + ',' + fraction.toString().padStart(2, '0');
    };
    const rows = () => Array.from(body?.rows ?? []);
    const query = (base, params = {}) => base + '?' + new URLSearchParams({ company: company.value, kind, ...params });
    const grouped = groupContainer && window.cardDocumentGroups({
        container: groupContainer, groupTemplate: get('serial-group-template'),
        groupFields: get('serial-group-fields'), rangeTemplate: get('serial-range-template'),
        number, cents, renderTotals, feedback: get('row-feedback'), allowPending: Boolean(saleDraft),
        requestRate: product => company.value ? cardRequest(query(form.dataset.rate, { product, partner: partner?.value ?? '' })) : null
    });
    const catalogTemplate = grouped ? get('serial-group-fields') : template;
    let saleControls;
    function quantity(start, end) {
        if (!/^[0-9]{1,38}$/.test(start) || !/^[0-9]{1,38}$/.test(end) || start.length !== end.length) return null;
        const result = BigInt(end) - BigInt(start) + 1n;
        return result > 0n && result <= 1000000000000n ? result : null;
    }
    function calculate() {
        if (grouped) return grouped.refresh();
        let qty = 0n, face = 0n, total = 0n, outstanding = false;
        rows().forEach(row => {
            const product = row.querySelector('.product');
            const q = quantity(row.querySelector('.start').value.trim(), row.querySelector('.end').value.trim());
            const rate = row.querySelector('.rate');
            const cell = row.querySelector('.amount');
            row.querySelector('.qty').textContent = q === null ? '—' : number.format(q);
            if (cell) cell.textContent = '—';
            if (q === null || !product.value) return;
            const nominal = q * BigInt(product.selectedOptions[0].dataset.face);
            qty += q;
            face += nominal * 100n;
            if (!rate || rate.value === '' || !rate.validity.valid) {
                outstanding = true;
                return;
            }
            const percent = BigInt(Math.round(cardRate.number(rate.value) * 10000));
            const amount = (nominal * (1000000n - percent) + 5000n) / 10000n;
            cell.textContent = cents(amount);
            total += amount;
        });
        if (!body) return;
        renderTotals({ quantity: qty, face, amount: total, outstanding });
    }
    function renderTotals({ quantity, face, amount, outstanding, pending = false, commission = 0n }) {
        for (const id of ['total-qty', 'total-face', 'total-discount', 'total-amount']) get(id)?.classList.toggle('provisional-total', pending);
        if (get('total-qty')?.previousElementSibling) get('total-qty').previousElementSibling.textContent = pending ? 'Tổng số lượng (dự kiến)' : 'Tổng số lượng';
        get('total-qty').textContent = number.format(quantity);
        get('total-face').textContent = cents(face);
        if (get('total-commission')) get('total-commission').textContent = outstanding ? '—' : cents(commission);
        if (get('total-settlement')) get('total-settlement').textContent = outstanding ? '—' : cents(amount - commission);
        if (discountMode) {
            get('collection-total').hidden = discountMode.value !== 'true';
            get('total-collection').textContent = cents(face);
        }
        if (get('total-amount')) {
            get('total-amount').textContent = outstanding ? '—' : cents(amount);
            get('total-discount').textContent = outstanding ? '—' : cents(face - amount);
        }
    }
    async function fillRate(row) {
        const field = row.querySelector('.rate');
        if (!field || field.dataset.manual === 'true') return;
        const product = row.querySelector('.product').value;
        const version = String(++requestVersion);
        field.dataset.request = version;
        field.value = '';
        calculate();
        if (!company.value || !product) return;
        try {
            const data = await cardRequest(query(form.dataset.rate, { product, partner: partner?.value ?? '' }));
            if (field.dataset.request !== version || field.dataset.manual === 'true') return;
            field.value = cardRate.format(data.rate);
            calculate();
        } catch (error) {
            if (field.dataset.request === version) get('row-feedback').textContent = error.message;
        }
    }
    function add(data = {}) {
        if (!body || body.rows.length >= 500) return;
        const row = template.content.firstElementChild.cloneNode(true);
        row.querySelector('.product').value = data.productId ?? '';
        row.querySelector('.start').value = data.start ?? '';
        row.querySelector('.end').value = data.end ?? '';
        const field = row.querySelector('.rate');
        if (field) {
            field.value = cardRate.format(data.rate);
            field.dataset.manual = String(data.rate !== null && data.rate !== undefined);
            field.addEventListener('input', () => field.dataset.manual = 'true');
        }
        row.addEventListener('input', calculate);
        row.querySelector('.product').addEventListener('change', () => fillRate(row));
        row.querySelector('.remove').addEventListener('click', () => {
            row.remove();
            if (body.rows.length === 0) add();
            calculate();
        });
        body.append(row);
        fillRate(row);
        calculate();
    }
    function collect() {
        if (reversal) return;
        if (grouped) {
            hidden.value = JSON.stringify(grouped.collect());
            if (saleDraft) saleDraft.value = JSON.stringify(grouped.draft());
            return;
        }
        const data = rows().map(row => {
            const start = row.querySelector('.start').value.trim();
            const end = row.querySelector('.end').value.trim();
            const rate = row.querySelector('.rate');
            if (quantity(start, end) === null) throw Error('Kiểm tra hai sêri cùng độ dài và thứ tự đầu – cuối.');
            return {
                productId: Number(row.querySelector('.product').value), start, end,
                rate: !rate || rate.dataset.manual !== 'true' || rate.value === '' ? null : cardRate.number(rate.value)
            };
        });
        hidden.value = JSON.stringify(data);
    }
    function append(newRows) {
        if (grouped) return grouped.append(newRows);
        if (rows().length === 1 && !rows()[0].querySelector('.product').value && !rows()[0].querySelector('.start').value) body.rows[0].remove();
        if (rows().length + newRows.length > 500) throw Error('Tối đa 500 dải sêri trên mỗi phiếu.');
        newRows.forEach(add);
    }
    if (grouped) {
        try {
            if (saleDraft?.value) grouped.initializeDraft(JSON.parse(saleDraft.value));
            else grouped.initialize(JSON.parse(hidden.value));
        }
        catch { get('row-feedback').textContent = 'Không đọc được dữ liệu dòng hàng.'; grouped.initialize([]); }
    } else if (body) {
        try { JSON.parse(hidden.value).forEach(add); } catch { get('row-feedback').textContent = 'Không đọc được dữ liệu dòng hàng.'; }
        if (body.rows.length === 0) add();
    }
    function updateConfirm() {
        get('confirm-document').disabled = !allowed.includes(company.value) || saleControls?.canConfirm() === false;
    }
    if (saleDraft && kind === 'Sale') saleControls = window.cardSaleStock({ form, company, grouped, updateConfirm });
    const updateHeader = () => {
        updateConfirm();
        if (grouped) grouped.refreshRates();
        else rows().forEach(fillRate);
        saleControls?.schedule();
    };
    company.addEventListener('change', updateHeader);
    discountMode?.addEventListener('change', calculate);
    partner?.addEventListener('change', updateHeader);
    updateHeader();
    get('add-row')?.addEventListener('click', () => add());
    get('apply-rate')?.addEventListener('click', () => {
        const bulk = get('bulk-rate');
        const base = get('bulk-base-rate');
        if (bulk.value === '' && !base?.value || !bulk.reportValidity() || base && !base.reportValidity()) return cardToast('Nhập ít nhất một mức chiết khấu từ 0 đến 100%.');
        if (grouped) {
            grouped.applyRate(bulk.value, base?.value);
            const details = bulk.closest('details');
            details.open = false;
            details.querySelector('summary').focus();
            return;
        }
        rows().forEach(row => {
            const rate = row.querySelector('.rate');
            rate.value = bulk.value;
            rate.dataset.manual = 'true';
        });
        calculate();
    });
    let saving = false;
    form.addEventListener('submit', async event => {
        try {
            if (saving) { event.preventDefault(); return; }
            const savingDraft = saleDraft && event.submitter?.value === 'false';
            if (savingDraft) {
                if (![company, partner, get('Date')].every(field => field.reportValidity())) {
                    event.preventDefault();
                    return;
                }
                saleDraft.value = JSON.stringify(grouped.draft());
            } else {
                collect();
                if (saleDraft) saleDraft.value = JSON.stringify(grouped.draft());
            }
            if (event.submitter?.value === 'true' && !confirm('Xác nhận phiếu và cập nhật tồn kho?')) {
                event.preventDefault();
                return;
            }
            if (!grouped) return;
            event.preventDefault();
            saving = true;
            const data = event.submitter ? new FormData(form, event.submitter) : new FormData(form);
            form.inert = true;
            const feedback = get('preview-feedback');
            feedback.className = 'notice';
            feedback.textContent = 'Đang lưu phiếu…';
            const response = await fetch(form.action, { method: 'POST', body: data });
            if (response.redirected) {
                location.assign(response.url);
                return;
            }
            if (!response.ok) throw Error(response.status === 403 ? 'Bạn không có quyền lưu phiếu này.' : 'Không lưu được phiếu. Vui lòng thử lại.');
            const page = new DOMParser().parseFromString(await response.text(), 'text/html');
            const validation = Array.from(page.querySelectorAll('#document-form .validation-summary-errors li'))
                .map(item => item.textContent.trim()).filter(Boolean);
            if (validation.length) throw Error(validation.join(' '));
            throw Error('Máy chủ chưa xác nhận đã lưu phiếu. Kiểm tra lại trạng thái trước khi thử lại.');
        } catch (error) {
            event.preventDefault();
            const message = error instanceof TypeError ? 'Mất kết nối. Kiểm tra trạng thái phiếu trước khi thử lại.' : error.message;
            form.inert = false;
            saving = false;
            get('preview-feedback').className = 'notice error';
            get('preview-feedback').textContent = message;
            if (saleControls) saleControls.schedule();
            else grouped?.markServerError(message);
        }
    });
    get('preview')?.addEventListener('click', async () => {
        if (!form.reportValidity()) return;
        const feedback = get('preview-feedback');
        try {
            if (saleControls && !await saleControls.validate())
                throw Error('Kiểm tra các khoảng sêri không hợp lệ được đánh dấu trên phiếu.');
            collect();
            const result = await cardRequest(form.dataset.preview, { method: 'POST', body: new FormData(form) });
            feedback.className = 'notice success';
            feedback.textContent = 'Dữ liệu hợp lệ · ' + number.format(result.count) + ' thẻ.';
        } catch (error) {
            feedback.className = 'notice error';
            feedback.textContent = error.message;
            if (!saleControls) grouped?.markServerError(error.message);
        }
    });
    get('apply-paste')?.addEventListener('click', () => {
        const errors = get('paste-error');
        errors.textContent = '';
        try {
            const options = [...catalogTemplate.content.querySelector('.product').options].filter(x => x.value && !x.disabled);
            const text = get('paste-data').value.trim();
            if (!text) throw Error('Dán dữ liệu từ Excel.');
            const lines = text.split(/\r?\n/).filter(x => x.trim()).map(x => x.split('\t').map(value => value.trim()));
            if (['nhà mạng', 'mã thẻ', 'loại thẻ'].includes(lines[0]?.[0].toLocaleLowerCase('vi'))) lines.shift();
            if (lines.length === 0) throw Error('Tệp dán chưa có dải sêri.');
            const parsed = lines.map((cells, i) => {
                const [carrier, face] = cells;
                const byCode = grouped && options.find(x => x.dataset.code?.toLowerCase() === carrier.toLowerCase());
                const product = byCode || options.find(x => x.dataset.carrier.toLocaleLowerCase('vi') === carrier.toLocaleLowerCase('vi') &&
                    Number(x.dataset.face) === cardMoney.parse(face));
                const [start, end, rawRate] = cells.slice(byCode ? 1 : 2);
                const rate = rawRate ? Number(rawRate.replace(',', '.')) : null;
                if (!product || quantity(start ?? '', end ?? '') === null ||
                    rate !== null && (!/^\d{1,3}(?:[,.]\d{1,4})?$/.test(rawRate) || rate > 100))
                    throw Error('Kiểm tra dữ liệu tại dòng ' + (i + 1) + '.');
                return { productId: Number(product.value), start, end, rate };
            });
            append(parsed);
            get('paste-dialog').close();
            cardToast('Đã thêm ' + parsed.length + ' dải. Kiểm tra dữ liệu trước khi xác nhận.');
        } catch (error) { errors.textContent = error.message; }
    });
    get('apply-import')?.addEventListener('click', async () => {
        const message = get('import-error');
        message.textContent = '';
        try {
            if (!company.value) throw Error('Chọn công ty trước khi nhập Excel.');
            const file = get('import-file').files[0];
            if (!file) throw Error('Chọn tệp Excel.');
            const data = new FormData();
            data.append('file', file);
            data.append('company', company.value);
            data.append('kind', kind);
            data.append('__RequestVerificationToken', form.elements.__RequestVerificationToken.value);
            const imported = await cardRequest(form.dataset.import, { method: 'POST', body: data });
            append(imported);
            get('import-dialog').close();
            cardToast('Đã thêm ' + imported.length + ' dải. Kiểm tra dữ liệu trước khi xác nhận.');
        } catch (error) { message.textContent = error.message; }
    });
    get('get-template')?.addEventListener('click', event => {
        if (!company.value) {
            event.preventDefault();
            get('import-error').textContent = 'Chọn công ty trước khi tải mẫu Excel.';
        } else {
            event.currentTarget.href = query(form.dataset.template);
        }
    });
    get('apply-fifo')?.addEventListener('click', async () => {
        if (saleControls) return;
        const errors = get('fifo-error');
        errors.textContent = '';
        try {
            if (!company.value || !get('fifo-product').value || !get('fifo-qty').value) throw Error('Chọn công ty, mệnh giá và số lượng.');
            const suggested = await cardRequest(query(form.dataset.fifo, { product: get('fifo-product').value, quantity: get('fifo-qty').value }));
            append(suggested);
            get('fifo-dialog').close();
        } catch (error) { errors.textContent = error.message; }
    });
    get('quick-partner-form')?.addEventListener('submit', async event => {
        event.preventDefault();
        const editor = event.currentTarget;
        const errors = get('partner-error');
        errors.textContent = '';
        try {
            const saved = await cardRequest(editor.action, { method: 'POST', body: new FormData(editor) });
            partner.add(new Option(saved.name, saved.id, true, true));
            updateHeader();
            editor.reset();
            get('quick-partner').close();
        } catch (error) { errors.textContent = error.message; }
    });
})();

