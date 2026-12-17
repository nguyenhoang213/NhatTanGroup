(() => {
    let bindings;
    document.addEventListener('submit', async event => {
        const form = event.target;
        if (!form.matches('form[data-wallet-submit]')) return;
        event.preventDefault();
        if (form.dataset.busy || form.dataset.completed) return;
        if (form.dataset.walletConfirm && !confirm(form.dataset.walletConfirm)) return;
        const error = form.querySelector('[data-wallet-error]');
        if (error) error.textContent = '';
        const data = new FormData(form);
        const buttons = [...form.querySelectorAll('button[type=submit],button:not([type])')];
        form.dataset.busy = 'true';
        buttons.forEach(button => button.disabled = true);
        try {
            const result = await cardRequest(form.action, { method: 'POST', body: data,
                headers: { 'X-Requested-With': 'XMLHttpRequest', Accept: 'application/json' } });
            if (result.saved !== true) throw Error('Chưa nhận được xác nhận lưu. Kiểm tra phiên đăng nhập và trạng thái phiếu.');
            form.dataset.completed = 'true';
            form.closest('dialog')?.close();
            const refreshed = await window.cardReloadList?.();
            cardToast(refreshed ? result.message : 'Đã ghi nhận. Chưa tải được danh sách mới; hãy tải lại trang trước khi thao tác tiếp.');
        } catch (failure) {
            const message = failure instanceof TypeError ? 'Mất kết nối. Kiểm tra trạng thái phiếu trước khi thử lại.' : failure.message;
            if (error) error.textContent = message;
            else cardToast(message);
        } finally {
            delete form.dataset.busy;
            if (!form.dataset.completed) buttons.forEach(button => button.disabled = false);
        }
    });
    function mount() {
    const form = document.getElementById('electronic-fund-form');
    if (!form || form.dataset.walletReady) return;
    bindings?.abort(); bindings = new AbortController(); form.dataset.walletReady = "true";
    const partner = form.elements.PartnerId;
    const amount = form.elements.Amount;
    function validateAmount() {
        const raw = amount.value.replace(/,/g, '').trim();
        const signed = ['1', '4'].includes(form.elements.Kind.value);
        const valid = /^-?\d+(?:\.\d{1,2})?$/.test(raw) && Math.abs(Number(raw)) <= 1000000000000000 && (signed || Number(raw) > 0);
        amount.setCustomValidity(raw && !valid ? 'Nhập số tiền hợp lệ, tối đa 2 chữ số thập phân; dùng dấu chấm cho phần lẻ.' : '');
    }
    amount.addEventListener('input', event => {
        if (event.isComposing) return;
        const before = amount.value;
        const position = before.slice(0, amount.selectionStart).replace(/,/g, '').length;
        const raw = before.replace(/[^0-9.\-]/g, '');
        amount.value = raw;
        if (/^-?\d*(?:\.\d{0,2})?$/.test(raw)) {
            const parts = raw.split('.');
            parts[0] = parts[0].replace(/\B(?=(\d{3})+(?!\d))/g, ',');
            amount.value = parts.join('.');
            let caret = 0, remaining = position;
            while (remaining > 0 && caret < amount.value.length) if (amount.value[caret++] !== ',') remaining--;
            amount.setSelectionRange(caret, caret);
        }
        validateAmount();
    });
    form.addEventListener('formdata', event => event.formData.set('Amount', amount.value.replace(/,/g, '').trim()));
    form.addEventListener('reset', () => queueMicrotask(validateAmount));
    function update() {
        const role = form.elements.Outgoing.value === 'true' ? 2 : 1;
        for (const option of partner.options) if (option.value) {
            option.disabled = option.dataset.company !== form.elements.Company.value || (Number(option.dataset.kind) & role) !== role;
            option.hidden = option.disabled;
        }
        if (partner.selectedOptions[0]?.disabled) partner.value = '';
        partner.dispatchEvent(new Event('card:refresh'));
        form.elements.Note.required = form.elements.Kind.value === '4';
        form.elements.Amount.min = form.elements.Kind.value === '4' || form.elements.Kind.value === '1' ? '-1000000000000000' : '0.01';
        validateAmount();
    }
    ['Company', 'Outgoing', 'Kind'].forEach(name => form.elements[name].addEventListener('change', update));
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-wallet-partner]');
        if (!button) return;
        form.reset();
        form.elements.Company.value = button.dataset.walletCompany;
        form.elements.Outgoing.value = button.dataset.walletOutgoing || 'false';
        form.elements.Kind.value = button.dataset.walletKind;
        update(); partner.value = button.dataset.walletPartner;
        for (const name of ['Company', 'Outgoing', 'Kind', 'PartnerId']) form.elements[name].dispatchEvent(new Event('card:refresh'));
        form.closest('dialog').showModal();
        form.elements.Amount.focus();
    }, { signal: bindings.signal });
    update();
    }
    document.addEventListener('card:content-updated', mount);
    mount();
})();
