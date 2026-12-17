window.cardDocumentGroups = ({ container, groupTemplate, groupFields, rangeTemplate, number, cents, requestRate, renderTotals, feedback, allowPending = false }) => {
    const groups = () => [...container.querySelectorAll('.serial-group')];
    const ranges = group => [...group.querySelectorAll('.serial-range')];
    const allRanges = () => groups().flatMap(ranges);
    const input = (row, name) => row.querySelector('.' + name);
    const digits = /^[0-9]{1,38}$/;
    const maxQuantity = 1000000000000n;
    const quantityFormat = new Intl.NumberFormat('en-US');
    const rawQuantity = value => String(value ?? '').replace(/,/g, '').trim();
    const formatQuantity = value => /^[0-9]{1,13}$/.test(rawQuantity(value)) ? quantityFormat.format(BigInt(rawQuantity(value))) : value;
    const hasEntry = row => Boolean(input(row, 'start').value.trim() || input(row, 'end').value.trim() || input(row, 'qty').value.trim());
    const activeGroup = group => ranges(group).some(hasEntry);
    const rateField = group => input(group, 'rate');
    const actualRate = group => group.dataset.baseOverride ?? group.dataset.baseRate ?? rateField(group).value;
    const savedBaseRate = group => group.dataset.baseOverride === undefined || group.dataset.baseOverride === '' ? null : cardRate.number(group.dataset.baseOverride);
    const changed = () => container.dispatchEvent(new Event('card:serial-change'));
    let rateVersion = 0;

    function readRange(row, required) {
        const startField = input(row, 'start');
        const endField = input(row, 'end');
        const qtyField = input(row, 'qty');
        const start = startField.value.trim();
        const end = endField.value.trim();
        const qty = rawQuantity(qtyField.value);
        const countMode = row.dataset.mode === 'count';
        if (!start && !end && !qty) return {};
        if (allowPending && !required && !start && !end && countMode && /^[0-9]{1,13}$/.test(qty) && BigInt(qty) >= 1n && BigInt(qty) <= maxQuantity)
            return { quantity: BigInt(qty), pending: true };

        const error = (message, field) => {
            if (countMode) endField.value = '';
            else qtyField.value = '';
            return { error: message, field };
        };
        if (!digits.test(start)) return error('Nhập sêri đầu gồm 1–38 chữ số.', startField);
        if (countMode) {
            if (!qty && !required) return error('', qtyField);
            if (!/^[0-9]{1,13}$/.test(qty) || BigInt(qty) < 1n || BigInt(qty) > maxQuantity)
                return error('Số lượng từ 1 đến 1.000.000.000.000.', qtyField);
            const quantity = BigInt(qty);
            const last = (BigInt(start) + quantity - 1n).toString();
            if (last.length > start.length) return error('Sêri cuối vượt quá độ dài sêri đầu.', qtyField);
            endField.value = last.padStart(start.length, '0');
            return { start, end: endField.value, quantity };
        }

        if (!end && !required) return error('', endField);
        if (!digits.test(end) || end.length !== start.length)
            return error('Sêri cuối phải cùng số chữ số với sêri đầu.', endField);
        const quantity = BigInt(end) - BigInt(start) + 1n;
        if (quantity < 1n) return error('Sêri cuối phải từ sêri đầu trở lên.', endField);
        if (quantity > maxQuantity) return error('Dải tối đa 1.000.000.000.000 thẻ.', endField);
        qtyField.value = quantityFormat.format(quantity);
        return { start, end, quantity };
    }

    function showRangeError(row, message, field) {
        for (const box of row.querySelectorAll('input')) box.removeAttribute('aria-invalid');
        if (message && field) field.setAttribute('aria-invalid', 'true');
        row.querySelector('.range-feedback').textContent = message || '';
        row.classList.toggle('range-invalid', Boolean(message));
    }

    function showGroupError(group, message, field) {
        input(group, 'product').removeAttribute('aria-invalid');
        rateField(group).removeAttribute('aria-invalid');
        input(group, 'base-rate').removeAttribute('aria-invalid');
        if (message && field) field.setAttribute('aria-invalid', 'true');
        group.querySelector('.group-feedback').textContent = message || '';
    }

    function refresh(required = false) {
        const entries = [];
        const errors = [];
        const totals = { quantity: 0n, face: 0n, amount: 0n, commission: 0n, outstanding: false, pending: false };
        const intervals = new Map();
        for (const group of groups()) {
            const type = input(group, 'product');
            const option = type.selectedOptions[0];
            const rate = rateField(group);
            const effectiveRate = actualRate(group);
            input(group, 'base-rate').value = cardRate.format(effectiveRate);
            const active = activeGroup(group);
            const validType = Boolean(type.value && option && !option.disabled);
            const validRate = effectiveRate !== '' && Number.isFinite(cardRate.number(effectiveRate)) && cardRate.number(effectiveRate) >= 0 && cardRate.number(effectiveRate) <= 100 && input(group, 'base-rate').validity.valid && rate.validity.valid;
            const groupError = active && !validType ? 'Chọn loại thẻ đang sử dụng cho nhóm này.'
                : active && (required || rate.value !== '') && !validRate ? 'Nhập chiết khấu từ 0 đến 100%, tối đa 4 chữ số thập phân.' : '';
            const groupField = !validType ? type : !input(group, 'base-rate').validity.valid ? input(group, 'base-rate') : rate;
            showGroupError(group, groupError, groupField);
            if (groupError) errors.push(groupField);
            let qty = 0n;
            let face = 0n;
            let amount = 0n;
            let outstanding = false;
            let pending = false;
            for (const row of ranges(group)) {
                const range = readRange(row, required);
                row.classList.toggle('range-pending', Boolean(range.pending));
                showRangeError(row, range.error, range.field);
                const lineAmount = row.querySelector('[data-range-amount]');
                lineAmount.textContent = '—';
                row.querySelector('.range-format')?.toggleAttribute('hidden', !range.quantity || !validType);
                if (range.error) errors.push(range.field);
                if (!range.quantity || !validType) {
                    if (hasEntry(row)) outstanding = true;
                    continue;
                }
                if (!range.pending) {
                    const key = option.dataset.carrierId + '/' + range.start.length;
                    if (!intervals.has(key)) intervals.set(key, []);
                    intervals.get(key).push({ row, start: range.start, end: range.end });
                }
                pending ||= Boolean(range.pending);
                qty += range.quantity;
                const nominal = range.quantity * BigInt(option.dataset.face);
                face += nominal * 100n;
                if (!validRate) {
                    outstanding = true;
                    continue;
                }
                const percent = BigInt(Math.round(cardRate.number(effectiveRate) * 10000));
                const net = (nominal * (1000000n - percent) + 5000n) / 10000n;
                lineAmount.textContent = cents(net);
                amount += net;
                if (rate.value !== '' && rate.validity.valid) {
                    const compensation = BigInt(Math.round(cardRate.number(rate.value) * 10000));
                    const settled = (nominal * (1000000n - compensation) + 5000n) / 10000n;
                    if (net > settled) totals.commission += net - settled;
                }
                if (!range.pending) entries.push({
                    productId: Number(type.value), start: range.start, end: range.end,
                    rate: rate.dataset.manual === 'true' && rate.value !== '' ? cardRate.number(rate.value) : null,
                    baseRate: savedBaseRate(group)
                });
            }
            group.querySelector('[data-group-total=qty]').textContent = number.format(qty);
            group.querySelector('[data-group-total=amount]').textContent = outstanding ? '—' : cents(amount);
            group.querySelectorAll('[data-group-total]').forEach(field => field.classList.toggle('provisional-total', pending));
            totals.quantity += qty;
            totals.face += face;
            totals.amount += amount;
            totals.outstanding ||= outstanding;
            totals.pending ||= pending;
        }
        for (const list of intervals.values()) {
            list.sort((a, b) => a.start < b.start ? -1 : a.start > b.start ? 1 : 0);
            let furthest;
            for (const range of list) {
                if (furthest && range.start <= furthest.end) {
                    const message = 'Dải sêri chồng lấn với dải khác cùng nhà mạng.';
                    showRangeError(furthest.row, message, input(furthest.row, 'start'));
                    const field = input(range.row, 'start');
                    showRangeError(range.row, message, field);
                    errors.push(field);
                }
                if (!furthest || range.end > furthest.end) furthest = range;
            }
        }
        renderTotals(totals);
        return { entries, errors };
    }

    async function fillRate(group) {
        const rate = rateField(group);
        const version = String(++rateVersion);
        rate.dataset.request = version;
        if (rate.dataset.manual !== 'true') rate.value = '';
        delete group.dataset.baseRate;
        refresh();
        const productId = input(group, 'product').value;
        if (!productId || input(group, 'product').selectedOptions[0]?.disabled) return;
        try {
            const result = await requestRate(productId);
            if (group.isConnected && rate.dataset.request === version) {
                if (result?.baseRate !== null && result?.baseRate !== undefined) group.dataset.baseRate = String(result.baseRate);
                if (rate.dataset.manual !== 'true') rate.value = cardRate.format(result?.compensationRate ?? (result?.baseRate == null ? result?.rate : null));
                refresh();
            }
        } catch (error) {
            if (rate.dataset.request === version && rate.dataset.manual !== 'true') feedback.textContent = error.message;
        }
    }

    function addRange(group, values = {}, after) {
        const row = rangeTemplate.content.firstElementChild.cloneNode(true);
        input(row, 'start').value = values.start ?? '';
        input(row, 'end').value = values.end ?? '';
        input(row, 'qty').value = formatQuantity(values.qty ?? '');
        row.dataset.mode = values.byCount || values.qty && !values.end ? 'count' : 'end';
        if (after) after.after(row);
        else group.querySelector('.serial-group-footer').before(row);
        return row;
    }

    function removeRange(group, row) {
        if (row === group.firstElementChild) {
            const next = row.nextElementSibling.matches('.serial-range')
                ? row.nextElementSibling : addRange(group);
            next.cells[0].append(row.cells[0].firstElementChild);
            next.cells[1].append(row.cells[1].firstElementChild);
        }
        row.remove();
    }

    function addGroup(productId, percent, baseRate) {
        const group = groupTemplate.content.firstElementChild.cloneNode(true);
        const row = addRange(group);
        const [product, discount] = groupFields.content.cloneNode(true).children;
        row.cells[0].append(product);
        row.cells[1].append(discount);
        input(group, 'product').value = productId ?? '';
        const rate = rateField(group);
        rate.value = cardRate.format(percent);
        rate.dataset.manual = String(percent !== null && percent !== undefined);
        if (baseRate !== null && baseRate !== undefined) group.dataset.baseOverride = String(baseRate);
        container.tFoot.before(group);
        return group;
    }

    function append(lines) {
        if (!lines.length) return;
        if (allRanges().filter(hasEntry).length + lines.length > 500)
            throw Error('Tối đa 500 dải sêri trên mỗi phiếu.');
        if (groups().length === 1 && !activeGroup(groups()[0]) && !input(groups()[0], 'product').value) groups()[0].remove();
        const key = (productId, rate, baseRate) => productId + '/' + (rate == null ? '' : cardRate.number(rate)) + '/' + (baseRate ?? '');
        const byKey = new Map();
        const added = [];
        for (const group of groups()) {
            const rate = rateField(group);
            const id = key(input(group, 'product').value, rate.dataset.manual === 'true' ? rate.value : null, group.dataset.baseOverride);
            if (!byKey.has(id)) byKey.set(id, group);
        }
        for (const line of lines) {
            const id = key(line.productId, line.rate, line.baseRate);
            let group = byKey.get(id);
            if (!group) {
                group = addGroup(line.productId, line.rate, line.baseRate);
                byKey.set(id, group);
                added.push(group);
            }
            const blank = ranges(group).find(row => !hasEntry(row));
            addRange(group, line, blank);
            if (blank) removeRange(group, blank);
        }
        refresh();
        added.forEach(fillRate);
        changed();
    }

    function appendToGroup(group, lines) {
        if (!group.isConnected || lines.some(line => String(line.productId) !== input(group, 'product').value))
            throw Error('Loại thẻ trên nhóm đã thay đổi.');
        if (allRanges().filter(hasEntry).length + lines.length > 500) throw Error('Tối đa 500 dải sêri trên mỗi phiếu.');
        for (const line of lines) {
            const blank = ranges(group).find(row => !hasEntry(row));
            addRange(group, line, blank);
            if (blank) removeRange(group, blank);
        }
        refresh();
        changed();
    }

    function collect() {
        const { entries, errors } = refresh(true);
        if (errors.length) {
            const field = errors[0];
            (field.matches('select') ? field.parentElement.querySelector('.select-trigger') || field : field).focus();
            throw Error('Kiểm tra các dải sêri và chiết khấu đang báo lỗi.');
        }
        if (!entries.length) throw Error('Thêm ít nhất một dải sêri vào phiếu.');
        if (entries.length > 500) throw Error('Tối đa 500 dải sêri trên mỗi phiếu.');
        return entries;
    }

    function addNext(group, row) {
        const blank = row?.nextElementSibling?.matches('.serial-range') ? row.nextElementSibling : null;
        if (blank && !hasEntry(blank)) return input(blank, 'start').focus();
        if (allRanges().length >= 500) {
            feedback.textContent = 'Tối đa 500 dải sêri trên mỗi phiếu.';
            return;
        }
        input(addRange(group, {}, row), 'start').focus();
    }

    container.addEventListener('input', event => {
        const field = event.target;
        const row = field.closest('.serial-range');
        if (row && field.matches('.qty')) {
            const digitsBefore = field.value.slice(0, field.selectionStart).replace(/[^0-9]/g, '').length;
            field.value = formatQuantity(field.value);
            let caret = 0, remaining = digitsBefore;
            while (remaining > 0 && caret < field.value.length) if (field.value[caret++] !== ',') remaining--;
            field.setSelectionRange(caret, caret);
        }
        if (row && field.matches('.end,.qty')) row.dataset.mode = field.matches('.qty') ? 'count' : 'end';
        if (field.matches('.rate')) field.dataset.manual = 'true';
        if (field.matches('.base-rate')) field.closest('.serial-group').dataset.baseOverride = field.value;
        feedback.textContent = '';
        refresh();
        if (row) changed();
    });
    container.addEventListener('change', event => {
        const field = event.target;
        if (field.matches('.product')) {
            delete field.closest('.serial-group').dataset.baseOverride;
            fillRate(field.closest('.serial-group'));
            changed();
        }
        if (field.matches('.rate') && field.value === '') {
            field.dataset.manual = 'false';
            fillRate(field.closest('.serial-group'));
        }
        if (field.matches('.base-rate') && field.value === '') {
            delete field.closest('.serial-group').dataset.baseOverride;
            refresh();
        }
    });
    container.addEventListener('click', event => {
        const button = event.target.closest('button');
        if (!button) return;
        const group = button.closest('.serial-group');
        if (!group) return;
        if (button.matches('[data-add-range]')) {
            const last = ranges(group).at(-1);
            if (last && !hasEntry(last)) input(last, 'start').focus();
            else addNext(group, last);
        }
        if (button.matches('[data-remove-group]')) {
            group.remove();
            if (!groups().length) addGroup();
            refresh();
            changed();
        }
        if (button.matches('.remove')) {
            removeRange(group, button.closest('.serial-range'));
            refresh();
            changed();
        }
    });
    container.addEventListener('keydown', event => {
        const row = event.target.closest('.serial-range');
        if (row && event.key === 'Tab' && event.target.matches('.qty') && !event.ctrlKey && !event.altKey && !event.metaKey) {
            const fields = allRanges().map(row => input(row, 'qty')).filter(field => !field.disabled && field.getClientRects().length);
            const next = fields[fields.indexOf(event.target) + (event.shiftKey ? -1 : 1)];
            if (next) { event.preventDefault(); next.focus(); next.select(); }
            return;
        }
        if (!row || event.key !== 'Enter' || event.isComposing || !event.target.matches('input')) return;
        event.preventDefault();
        if (event.target.matches('.start')) return input(row, 'end').focus();
        const result = readRange(row, true);
        showRangeError(row, result.error, result.field);
        if (result.quantity) addNext(row.closest('.serial-group'), row);
    });
    container.addEventListener('paste', event => {
        const row = event.target.closest('.serial-range');
        if (!row || !event.target.matches('.start')) return;
        const text = event.clipboardData?.getData('text');
        if (!text || !/[\t\n]/.test(text)) return;
        event.preventDefault();
        const values = text.split(/\r?\n/).filter(line => line.trim())
            .map(line => line.split('\t').map(cell => cell.trim()));
        if (values.length && /^sêri đầu$/iu.test(values[0][0])) values.shift();
        if (!values.length || values.some(columns => columns.length < 2 || columns.length > 3)) {
            feedback.textContent = 'Dán hai cột sêri đầu và sêri cuối, hoặc dùng Dán từ Excel cho bảng có loại thẻ.';
            return;
        }
        if (allRanges().length + values.length - (hasEntry(row) ? 0 : 1) > 500) {
            feedback.textContent = 'Tối đa 500 dải sêri trên mỗi phiếu.';
            return;
        }
        const group = row.closest('.serial-group');
        let previous = row;
        for (const [start, end, qty] of values)
            previous = addRange(group, { start, end, qty }, previous);
        if (!hasEntry(row)) removeRange(group, row);
        input(previous, 'start').focus();
        feedback.textContent = '';
        refresh();
        changed();
    });
    document.getElementById('add-group').addEventListener('click', () => {
        if (allRanges().length >= 500) {
            feedback.textContent = 'Tối đa 500 dải sêri trên mỗi phiếu.';
            return;
        }
        const group = addGroup();
        requestAnimationFrame(() => (group.querySelector('.select-trigger') || input(group, 'product')).focus());
    });

    return {
        append, appendToGroup, collect, refresh,
        initialize(lines) {
            append(lines);
            if (!groups().length) addGroup();
        },
        initializeDraft(draft) {
            for (const values of draft) {
                const group = addGroup(values.productId, values.manual ? values.rate : null, values.baseRate);
                for (const row of values.ranges) addRange(group, { ...row, qty: row.quantity });
                if (values.ranges.length) removeRange(group, group.firstElementChild);
            }
            if (!groups().length) addGroup();
            refresh();
        },
        draft() {
            return groups().filter(group => activeGroup(group) || input(group, 'product').value).map(group => ({
                productId: Number(input(group, 'product').value),
                rate: rateField(group).value.replace(',', '.'),
                manual: rateField(group).dataset.manual === 'true',
                baseRate: savedBaseRate(group),
                ranges: ranges(group).filter(hasEntry).map(row => ({
                    start: input(row, 'start').value, end: input(row, 'end').value,
                    quantity: rawQuantity(input(row, 'qty').value), byCount: row.dataset.mode === 'count'
                }))
            }));
        },
        stockEntries() {
            return groups().flatMap(group => ranges(group).filter(hasEntry).map(row => {
                const type = input(group, 'product');
                const { start, end, quantity, pending } = readRange(row, false);
                return { row, productId: Number(type.value), start, end, pending,
                    quantity: quantity && !pending && !type.selectedOptions[0]?.disabled ? quantity : null };
            }));
        },
        refreshRates: () => groups().forEach(fillRate),
        applyRate(value, baseRate) {
            groups().forEach(group => {
                if (value !== '') {
                    rateField(group).value = cardRate.format(value);
                    rateField(group).dataset.manual = 'true';
                }
                if (baseRate !== undefined && baseRate !== '') group.dataset.baseOverride = String(cardRate.number(baseRate));
            });
            refresh();
        },
        markServerError(message) {
            const row = allRanges().find(item => input(item, 'start').value && input(item, 'end').value &&
                message.includes(input(item, 'start').value) && message.includes(input(item, 'end').value));
            if (!row) return;
            const field = input(row, 'start');
            showRangeError(row, message, field);
            field.focus();
        }
    };
};
