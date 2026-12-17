(() => {
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-record]');
        if (button) {
            const form = document.getElementById(button.dataset.open).querySelector('form');
            const record = JSON.parse(button.dataset.record);
            form.reset();
            for (const name of ['Id', 'Key', 'UserId']) {
                if (form.elements[name] && !Object.hasOwn(record, name)) form.elements[name].value = name === 'Id' ? '0' : '';
            }
            form.querySelectorAll('[data-money-integer]').forEach(input => input.setCustomValidity(''));
            const error = form.querySelector('.form-error');
            if (error) error.textContent = '';
            for (const control of form.elements) {
                if (!control.name || !Object.hasOwn(record, control.name)) continue;
                if (control.type === 'radio') control.checked = control.value === String(record[control.name]);
                else if (control.type === 'checkbox') control.checked = Array.isArray(record[control.name]) ? record[control.name].includes(control.value) : Boolean(record[control.name]);
                else if (control.matches('[data-money-integer]')) control.value = cardMoney.format(record[control.name] ?? '');
                else control.value = record[control.name] ?? '';
            }
            if (form.elements.UserId) {
                const exists = Boolean(record.UserId);
                form.elements.Username.readOnly = exists;
                form.elements.Password.required = !exists;
                const visible = form.dataset.accountSection !== 'permissions' && (!exists || form.querySelector('[data-password-admin]'));
                form.querySelector('[data-password-field]').hidden = !visible;
                form.elements.Password.disabled = !visible;
                form.elements.Password.placeholder = exists ? 'Để trống để giữ mật khẩu hiện tại' : '';
            }
            window.cardProductForm?.(form);
            syncPartnerCompanies(form);
        }
        if (event.target.closest('[data-select-all]')) {
            const checkbox = event.target.closest('[data-select-all]');
            checkbox.form.querySelectorAll('.mark').forEach(mark => mark.checked = checkbox.checked);
        }
        if (event.target.closest('[data-discount-bulk]')) {
            const form = event.target.closest('form');
            const bulk = form.querySelector('#discount-bulk');
            const base = form.querySelector('#discount-bulk-base');
            if (bulk.value === '' && base.value === '' || !bulk.reportValidity() || !base.reportValidity()) return cardToast('Nhập ít nhất một mức chiết khấu từ 0 đến 100%.');
            const selected = [...form.querySelectorAll('.mark:checked')];
            if (!selected.length) return cardToast('Chọn các mệnh giá cần cập nhật.');
            selected.forEach(mark => {
                const row = mark.closest('tr');
                if (base.value !== '') row.querySelector('.base-rate').value = base.value;
                if (bulk.value !== '') row.querySelector('.compensation-rate').value = bulk.value;
            });
        }
    }, true);
    function syncPartnerCompanies(form) {
        const options = form?.querySelector('[data-partner-companies]');
        if (!options) return;
        options.hidden = !(Number(form.elements.CardScope.value) & 2);
        options.disabled = options.hidden;
        options.querySelector('details').open = false;
        options.querySelector('[data-company-search]').value = '';
        options.querySelectorAll('label').forEach(label => label.hidden = false);
        companySummary(options);
    }
    function companySummary(options) {
        const selected = [...options.querySelectorAll('input[type=checkbox]:checked')];
        const names = selected.map(input => input.closest('label').textContent.trim());
        const summary = options.querySelector('summary');
        options.querySelector('[data-company-summary]').textContent = names.length > 1 ? `${names.length} công ty đã chọn` : names[0] || 'Chọn công ty';
        summary.title = names.join(', ') || 'Chọn công ty';
    }
    document.addEventListener('change', event => {
        if (event.target.name === 'CardScope') syncPartnerCompanies(event.target.form);
        if (event.target.name === 'ElectronicCompanies') companySummary(event.target.closest('[data-partner-companies]'));
    });
    document.addEventListener('input', event => {
        if (!event.target.matches('[data-company-search]')) return;
        const normalize = value => value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/gi, 'd').toLocaleLowerCase('vi').trim();
        const term = normalize(event.target.value);
        event.target.closest('[data-partner-companies]').querySelectorAll('label').forEach(label => label.hidden = !normalize(label.textContent).includes(term));
    });
    document.addEventListener('click', event => {
        document.querySelectorAll('.company-picker[open]').forEach(picker => { if (!picker.contains(event.target)) picker.open = false; });
    });
    document.addEventListener('keydown', event => {
        const picker = event.target.closest('.company-picker[open]');
        if (event.key === 'Escape' && picker) {
            event.preventDefault(); event.stopPropagation(); picker.open = false; picker.querySelector('summary').focus();
        }
    }, true);
    document.addEventListener('submit', async event => {
        const form = event.target;
        if (!form.matches('form[data-ajax],form[data-discounts]')) return;
        event.preventDefault();
        const error = form.querySelector('.form-error');
        error.textContent = '';
        const data = new FormData(form);
        const submit = event.submitter;
        if (submit) submit.disabled = true;
        try {
            if (form.hasAttribute('data-discounts')) {
                const partner = Number(data.get('partner')) || null;
                const fields = [...form.querySelectorAll('.rate')].filter(x => x.value !== x.dataset.original);
                if (!fields.length) return cardToast('Chưa có thay đổi.');
                const rows = [...new Set(fields.map(field => field.closest('tr')))].map(row => {
                    const base = row.querySelector('.base-rate').value;
                    const compensation = row.querySelector('.compensation-rate').value;
                    return { productId: Number(row.dataset.product), partnerId: partner,
                        baseRate: base === '' ? null : cardRate.number(base),
                        rate: compensation === '' ? null : cardRate.number(compensation),
                        remove: base === '' && compensation === '' };
                });
                data.set('rows', JSON.stringify(rows));
                await cardRequest(form.action, { method: 'POST', body: data });
                fields.forEach(field => field.dataset.original = field.value);
                cardToast('Đã lưu chiết khấu.');
            } else {
                await cardRequest(form.action, { method: 'POST', body: data });
                form.closest('dialog').close();
                const response = await fetch(location.href);
                if (!response.ok) throw Error('Đã lưu dữ liệu. Tải lại trang để cập nhật danh sách.');
                const doc = new DOMParser().parseFromString(await response.text(), 'text/html');
                const updated = doc.querySelector('main.content');
                if (updated) document.querySelector('main.content').replaceChildren(...updated.childNodes);
                const currentCompanies = document.getElementById('global-company');
                const updatedCompanies = doc.getElementById('global-company');
                if (currentCompanies && updatedCompanies) {
                    const chosen = currentCompanies.value;
                    currentCompanies.replaceChildren(...updatedCompanies.childNodes);
                    currentCompanies.value = [...currentCompanies.options].some(option => option.value === chosen) ? chosen : '0';
                    currentCompanies.dispatchEvent(new Event('card:refresh'));
                }
                cardToast('Đã lưu dữ liệu.');
            }
        } catch (failure) { error.textContent = failure.message; }
        finally { if (submit) submit.disabled = false; }
    });
})();

