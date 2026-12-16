(() => {
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-record]');
        if (button) {
            const form = document.getElementById(button.dataset.open).querySelector('form');
            const record = JSON.parse(button.dataset.record);
            form.reset();
            form.querySelectorAll('[data-money-integer]').forEach(input => input.setCustomValidity(''));
            const error = form.querySelector('.form-error');
            if (error) error.textContent = '';
            for (const control of form.elements) {
                if (!control.name || !Object.hasOwn(record, control.name)) continue;
                if (control.type === 'checkbox') control.checked = record[control.name].includes(control.value);
                else if (control.matches('[data-money-integer]')) control.value = cardMoney.format(record[control.name] ?? '');
                else control.value = record[control.name] ?? '';
            }
            if (form.elements.UserId) {
                const exists = Boolean(record.UserId);
                form.elements.Username.readOnly = exists;
                form.elements.Password.required = !exists;
                const visible = !exists || form.querySelector('[data-password-admin]');
                form.querySelector('[data-password-field]').hidden = !visible;
                form.elements.Password.disabled = !visible;
                form.elements.Password.placeholder = exists ? 'Để trống để giữ mật khẩu hiện tại' : '';
            }
        }
        if (event.target.closest('[data-select-all]')) {
            const checkbox = event.target.closest('[data-select-all]');
            checkbox.form.querySelectorAll('.mark').forEach(mark => mark.checked = checkbox.checked);
        }
        if (event.target.closest('[data-discount-bulk]')) {
            const form = event.target.closest('form');
            const bulk = form.querySelector('#discount-bulk');
            if (bulk.value === '' || !bulk.reportValidity()) return cardToast('Nhập mức chiết khấu từ 0 đến 100%.');
            const selected = [...form.querySelectorAll('.mark:checked')];
            if (!selected.length) return cardToast('Chọn các mệnh giá cần cập nhật.');
            selected.forEach(mark => mark.closest('tr').querySelector('.rate').value = bulk.value);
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
                const rows = fields.map(field => ({
                    productId: Number(field.closest('tr').dataset.product), partnerId: partner,
                    rate: Number(field.value), remove: field.value === ''
                }));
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
                if (currentCompanies && updatedCompanies) currentCompanies.replaceChildren(...updatedCompanies.childNodes);
                cardToast('Đã lưu dữ liệu.');
            }
        } catch (failure) { error.textContent = failure.message; }
        finally { if (submit) submit.disabled = false; }
    });
})();

