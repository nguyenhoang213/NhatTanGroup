window.cardSaleStock = ({ form, company, grouped, updateConfirm }) => {
    const get = id => document.getElementById(id);
    const date = form.elements.Date;
    const groups = get('serial-groups');
    const modal = get('sale-stock-dialog');
    const filter = get('sale-stock-filters');
    const selected = new Map();
    const format = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 4 });
    let checkTimer, checkVersion = 0, checking = false, invalid = false;
    let checkRequest, browseRequest, browseTimer;
    let currentGroup, fifoGroup, page = 1, pageRows = [];
    const type = group => group.querySelector('.product');
    const query = (url, data) => url + '?' + new URLSearchParams({ company: company.value, date: date.value, ...data });
    const post = (url, data, signal) => {
        const body = new FormData();
        for (const [key, value] of Object.entries({ company: company.value, date: date.value,
            __RequestVerificationToken: form.elements.__RequestVerificationToken.value, ...data })) body.append(key, value);
        return cardRequest(url, { method: 'POST', body, signal });
    };

    function status(row, text, tone, description = '') {
        const badge = row.querySelector('.stock-status');
        badge.className = 'stock-status' + (tone ? ' badge ' + tone : '');
        badge.textContent = text;
        row.querySelector('.stock-feedback').textContent = description;
    }

    function schedule() {
        checkVersion++;
        checkRequest?.abort();
        clearTimeout(checkTimer);
        const entries = grouped.stockEntries();
        checking = entries.length > 0;
        invalid = false;
        updateConfirm();
        for (const row of groups.querySelectorAll('.serial-range')) status(row, '', '');
        for (const entry of entries) status(entry.row, 'Chờ kiểm tra', '');
        get('stock-valid').textContent = '—';
        get('stock-invalid').textContent = '—';
        checkTimer = setTimeout(validate, 330);
        refreshAvailability();
    }

    async function validate() {
        clearTimeout(checkTimer);
        checkRequest?.abort();
        const version = ++checkVersion;
        const entries = grouped.stockEntries();
        const complete = entries.filter(entry => entry.quantity && entry.productId > 0);
        const incomplete = entries.filter(entry => !entry.quantity || entry.productId <= 0);
        checking = company.value !== '' && date.value !== '' && complete.length > 0;
        invalid = incomplete.length > 0 || entries.length > 0 && (!company.value || !date.value);
        updateConfirm();
        for (const entry of incomplete) status(entry.row, entry.pending ? 'Chờ sêri' : 'Chưa đủ dữ liệu', 'low');
        if (!checking) {
            for (const entry of complete) status(entry.row, 'Chọn công ty và ngày xuất', 'low');
            get('stock-valid').textContent = '0';
            get('stock-invalid').textContent = format.format(entries.reduce((total, x) => total + (x.quantity ?? 0n), 0n));
            return !invalid;
        }
        const controller = new AbortController();
        checkRequest = controller;
        try {
            const rows = complete.map(({ productId, start, end }) => ({ productId, start, end, rate: null }));
            const results = await post(form.dataset.checkSaleStock, { rows: JSON.stringify(rows), editingDocument: form.elements.PostedEdit?.value.toLowerCase() === 'true' ? form.elements.Id.value : '0', version: form.elements.Version.value }, controller.signal);
            if (version !== checkVersion) return false;
            let valid = 0;
            let bad = incomplete.reduce((total, x) => total + Number(x.quantity ?? 0n), 0);
            results.forEach((result, i) => {
                const { row, start, end } = complete[i];
                valid += result.valid;
                bad += result.invalid;
                if (!result.issues.length) {
                    status(row, 'Hợp lệ', 'good');
                    return;
                }
                invalid = true;
                const whole = result.issues.length === 1 && result.issues[0].start === start && result.issues[0].end === end;
                const description = whole ? '' : result.issues.map(x => x.start + '–' + x.end + ': ' + x.reason).join(' · ');
                status(row, whole ? result.issues[0].reason : 'Không đủ tồn kho', 'low', description);
            });
            get('stock-valid').textContent = format.format(valid);
            get('stock-invalid').textContent = format.format(bad);
            return !invalid;
        } catch (error) {
            if (version !== checkVersion || error.name === 'AbortError') return false;
            invalid = true;
            for (const entry of complete) status(entry.row, 'Chưa kiểm tra được', 'low', error.message);
            return false;
        } finally {
            if (version === checkVersion) {
                checking = false;
                updateConfirm();
            }
        }
    }

    const availability = new Map();
    function refreshAvailability(force = false) {
        if (force) availability.clear();
        for (const group of groups.querySelectorAll('.serial-group')) {
            const product = type(group).value;
            const label = group.querySelector('[data-stock-count]');
            if (!company.value || !date.value || !product) {
                label.dataset.key = '';
                label.textContent = '—';
                continue;
            }
            const key = [company.value, date.value, product].join('/');
            if (!availability.has(key)) {
                const request = cardRequest(query(form.dataset.stockAvailable, { product }), { cache: 'no-store' });
                availability.set(key, request);
                request.catch(() => { if (availability.get(key) === request) availability.delete(key); });
            }
            const request = availability.get(key);
            if (label.dataset.key === key && !force && label.dataset.failed !== 'true') continue;
            label.dataset.key = key;
            label.dataset.failed = 'false';
            label.textContent = '…';
            request.then(data => {
                if (label.dataset.key === key && availability.get(key) === request)
                    label.textContent = format.format(data.available);
            }).catch(() => {
                if (label.dataset.key === key) {
                    label.textContent = '—';
                    label.dataset.failed = 'true';
                }
            });
        }
    }

    function slice(stock, start, count) {
        if (!/^[0-9]{1,38}$/.test(start) || start.length !== stock.start.length ||
            !/^[0-9]{1,13}$/.test(count) || BigInt(count) < 1n || start < stock.start || start > stock.end) return null;
        const end = (BigInt(start) + BigInt(count) - 1n).toString().padStart(stock.start.length, '0');
        return end.length === stock.end.length && end <= stock.end ? { start, end } : null;
    }

    function drawSelection() {
        const valid = [...selected.values()].reduce((sum, entry) => sum + (entry.part ? BigInt(entry.count) : 0n), 0n);
        get('sale-stock-selected').textContent = selected.size + ' dải đã chọn · ' + format.format(valid) + ' thẻ';
        const checkbox = get('sale-stock-check-page');
        const checked = pageRows.filter(row => selected.has(row.id)).length;
        checkbox.disabled = pageRows.length === 0;
        checkbox.checked = checked > 0 && checked === pageRows.length;
        checkbox.indeterminate = checked > 0 && checked < pageRows.length;
    }

    function drawRows(rows) {
        pageRows = rows;
        const body = get('sale-stock-results');
        body.replaceChildren();
        for (const row of rows) {
            const entry = selected.get(row.id);
            const tr = body.insertRow();
            const checkbox = document.createElement('input');
            checkbox.type = 'checkbox';
            checkbox.checked = Boolean(entry);
            checkbox.setAttribute('aria-label', 'Chọn dải ' + row.start);
            tr.insertCell().append(checkbox);
            const origin = tr.insertCell();
            const code = document.createElement('strong');
            code.textContent = row.lot;
            const source = document.createElement('small');
            source.textContent = [row.source, row.received.split('-').reverse().join('/')].filter(Boolean).join(' · ');
            origin.append(code, document.createElement('br'), source);
            for (const serial of [row.start, row.end]) {
                const cell = tr.insertCell();
                cell.className = 'serial';
                cell.textContent = serial;
            }
            const stock = tr.insertCell();
            stock.className = 'num';
            stock.textContent = format.format(row.quantity);
            const rate = tr.insertCell();
            rate.className = 'num';
            rate.textContent = row.rate === null ? '—' : format.format(row.rate) + '%';
            const start = document.createElement('input');
            start.inputMode = 'numeric';
            start.className = 'serial';
            start.maxLength = 38;
            start.value = entry?.start ?? row.start;
            start.setAttribute('aria-label', 'Sêri bắt đầu chọn');
            tr.insertCell().append(start);
            const count = document.createElement('input');
            count.inputMode = 'numeric';
            count.maxLength = 13;
            count.value = entry?.count ?? row.quantity;
            count.setAttribute('aria-label', 'Số lượng lấy từ dải');
            const endLabel = document.createElement('small');
            tr.insertCell().append(count, endLabel);
            function update() {
                const part = slice(row, start.value.trim(), count.value.trim());
                endLabel.textContent = part ? 'Đến ' + part.end : 'Ngoài dải tồn';
                count.setAttribute('aria-invalid', String(!part));
                if (checkbox.checked) selected.set(row.id, { part, count: count.value.trim(), start: start.value.trim() });
                else selected.delete(row.id);
                drawSelection();
            }
            checkbox.addEventListener('change', update);
            [start, count].forEach(field => field.addEventListener('input', () => { checkbox.checked = true; update(); }));
            update();
        }
        if (!rows.length) {
            const cell = body.insertRow().insertCell();
            cell.colSpan = 8;
            cell.className = 'empty';
            cell.textContent = 'Không có dải tồn phù hợp.';
        }
        drawSelection();
    }

    async function browse() {
        if (!currentGroup?.isConnected) return;
        browseRequest?.abort();
        const controller = new AbortController();
        browseRequest = controller;
        const product = type(currentGroup).value;
        const message = get('sale-stock-error');
        message.textContent = 'Đang tải dải tồn…';
        get('apply-sale-stock').disabled = true;
        try {
            const result = await cardRequest(query(form.dataset.browseStock, { product, page, ...Object.fromEntries(new FormData(filter)) }),
                { cache: 'no-store', signal: controller.signal });
            if (browseRequest !== controller || !modal.open) return;
            const suppliers = filter.elements.supplier;
            const supplier = suppliers.value;
            suppliers.replaceChildren(new Option('Tất cả nguồn nhập', ''), ...result.suppliers.map(x => new Option(x.name, x.id)));
            suppliers.value = supplier;
            if (suppliers.selectedIndex < 0) suppliers.value = '';
            suppliers.dispatchEvent(new Event('card:refresh'));
            get('sale-stock-context').textContent = type(currentGroup).selectedOptions[0].label +
                ' · Tồn khả dụng ' + format.format(result.available) + ' thẻ';
            drawRows(result.rows);
            get('sale-stock-page').textContent = 'Trang ' + page;
            get('sale-stock-previous').disabled = page <= 1;
            get('sale-stock-next').disabled = !result.more;
            message.textContent = '';
        } catch (error) {
            if (error.name !== 'AbortError') message.textContent = error.message;
        } finally {
            if (browseRequest === controller) get('apply-sale-stock').disabled = false;
        }
    }

    groups.addEventListener('click', event => {
        const button = event.target.closest('[data-browse-group],[data-fifo-group]');
        if (!button) return;
        const group = button.closest('.serial-group');
        if (!company.value || !date.value || !type(group).value) {
            cardToast('Chọn công ty, ngày xuất và loại thẻ trong nhóm.');
            return;
        }
        if (button.hasAttribute('data-browse-group')) {
            currentGroup = group;
            selected.clear();
            filter.reset();
            page = 1;
            drawRows([]);
            get('sale-stock-context').textContent = '';
            modal.showModal();
            browse();
        } else {
            fifoGroup = group;
            const field = get('fifo-product');
            field.value = type(group).value;
            field.dispatchEvent(new Event('card:refresh'));
            get('fifo-qty').value = '';
            get('fifo-error').textContent = '';
            get('fifo-dialog').showModal();
            get('fifo-qty').focus();
        }
    });
    filter.addEventListener('submit', event => { event.preventDefault(); page = 1; browse(); });
    filter.addEventListener('change', event => {
        if (event.target !== filter.elements.lot) filter.requestSubmit();
    });
    filter.elements.lot.addEventListener('input', () => {
        clearTimeout(browseTimer);
        browseTimer = setTimeout(() => filter.requestSubmit(), 280);
    });
    modal.addEventListener('close', () => { browseRequest?.abort(); clearTimeout(browseTimer); });
    get('sale-stock-previous').addEventListener('click', () => { page--; browse(); });
    get('sale-stock-next').addEventListener('click', () => { page++; browse(); });
    get('sale-stock-check-page').addEventListener('change', event => {
        get('sale-stock-results').querySelectorAll('input[type=checkbox]').forEach(field => {
            field.checked = event.target.checked;
            field.dispatchEvent(new Event('change'));
        });
    });
    get('apply-sale-stock').addEventListener('click', () => {
        const message = get('sale-stock-error');
        try {
            if (!selected.size || [...selected.values()].some(x => !x.part)) throw Error('Chọn ít nhất một dải và nhập số lượng nằm trong dải tồn.');
            const productId = Number(type(currentGroup).value);
            grouped.appendToGroup(currentGroup, [...selected.values()].map(x => ({ productId, ...x.part })));
            modal.close();
        } catch (error) { message.textContent = error.message; }
    });
    get('apply-fifo').addEventListener('click', async event => {
        const message = get('fifo-error');
        const button = event.currentTarget;
        message.textContent = '';
        button.disabled = true;
        try {
            const productId = Number(get('fifo-product').value);
            const quantity = get('fifo-qty');
            if (!productId || !quantity.value || !quantity.reportValidity()) throw Error('Chọn loại thẻ và số lượng hợp lệ.');
            const reserved = grouped.stockEntries().filter(x => x.productId === productId && x.quantity)
                .map(({ start, end }) => ({ productId, start, end, rate: null }));
            const lines = await post(form.dataset.suggestStock, { product: productId, quantity: quantity.value, reserved: JSON.stringify(reserved) });
            if (fifoGroup?.isConnected && Number(type(fifoGroup).value) === productId) grouped.appendToGroup(fifoGroup, lines);
            else grouped.append(lines);
            get('fifo-dialog').close();
        } catch (error) { message.textContent = error.message; refreshAvailability(true); }
        finally { button.disabled = false; }
    });
    groups.addEventListener('card:serial-change', schedule);
    date.addEventListener('change', schedule);
    return { schedule, validate, canConfirm: () => !checking && !invalid };
};
