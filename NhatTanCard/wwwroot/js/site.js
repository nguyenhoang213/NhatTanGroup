(() => {
    const moneyFormat = new Intl.NumberFormat('en-US', { maximumFractionDigits: 0 });
    const moneySelector = '[data-money-integer]';
    window.cardMoney = {
        parse(value) {
            const text = String(value ?? '').trim().replace(/[\u00a0\u202f]/g, ' ');
            if (!/^(?:[0-9]{1,9}|[0-9]{1,3}([,. ])[0-9]{3}(?:\1[0-9]{3})?)$/.test(text)) return null;
            const amount = Number(text.replace(/[,. ]/g, ''));
            return amount >= 1 && amount <= 100000000 ? amount : null;
        },
        format(value) {
            const amount = this.parse(value);
            return amount === null ? value : moneyFormat.format(amount);
        }
    };
    document.addEventListener('input', event => {
        const input = event.target;
        if (!input.matches(moneySelector) || event.isComposing) return;
        const original = input.value;
        const digitsLeft = original.slice(0, input.selectionStart).replace(/[^0-9]/g, '').length;
        const fromPaste = event.inputType === 'insertFromPaste';
        const raw = !fromPaste && /^[0-9,]*$/.test(original) ? original.replace(/,/g, '') : original;
        const amount = cardMoney.parse(raw);
        input.setCustomValidity(amount === null && original !== '' ? 'Nhập mệnh giá nguyên từ 1 đến 100,000,000 ₫.' : '');
        if (amount === null) return;
        input.value = moneyFormat.format(amount);
        let caret = 0;
        let count = Math.min(digitsLeft, input.value.replace(/,/g, '').length);
        while (count > 0) {
            if (input.value[caret++] !== ',') count--;
        }
        input.setSelectionRange(caret, caret);
    });
    document.addEventListener('keydown', event => {
        const input = event.target;
        if (event.key !== 'Delete' || !input.matches(moneySelector) || input.selectionStart !== input.selectionEnd) return;
        const caret = input.selectionStart;
        if (input.value[caret] === ',') input.setSelectionRange(caret + 1, caret + 1);
    });
    const menu = document.getElementById('toggle-menu');
    if (localStorage.getItem('card-sidebar') === 'compact') document.body.classList.add('collapsed');
    menu?.addEventListener('click', () => {
        if (window.matchMedia('(max-width: 768px)').matches) {
            menu.setAttribute('aria-expanded', String(document.body.classList.toggle('mobile-menu')));
        } else {
            const collapsed = document.body.classList.toggle('collapsed');
            localStorage.setItem('card-sidebar', collapsed ? 'compact' : 'wide');
            menu.setAttribute('aria-expanded', String(!collapsed));
        }
    });
    document.getElementById('global-company')?.addEventListener('change', event => {
        const selected = new CustomEvent('card:company-change', {
            bubbles: true, cancelable: true, detail: event.target.value
        });
        if (!event.target.dispatchEvent(selected)) return;
        const url = new URL(location.href);
        url.searchParams.set('company', event.target.value);
        url.searchParams.delete('page');
        location.assign(url);
    });
    document.addEventListener('click', event => {
        const dialogButton = event.target.closest('[data-open]');
        if (dialogButton) {
            document.getElementById(dialogButton.dataset.open)?.showModal();
        }
        event.target.closest('[data-close]')?.closest('dialog')?.close();
    });
    document.querySelectorAll('form[data-confirm]').forEach(form => {
        form.addEventListener('submit', event => {
            if (!confirm(form.dataset.confirm)) event.preventDefault();
        });
    });
    window.cardToast = message => {
        const toast = document.getElementById('toast');
        toast.textContent = message;
        toast.hidden = false;
        clearTimeout(window.cardToastTimer);
        window.cardToastTimer = setTimeout(() => toast.hidden = true, 4500);
    };
    window.cardRequest = async (url, options) => {
        const response = await fetch(url, options);
        let data;
        if (response.headers.get('content-type')?.includes('application/json')) data = await response.json();
        if (!response.ok || data === undefined) throw Error(data?.message ?? (response.status === 403
            ? 'Bạn không có quyền thực hiện thao tác này.' : 'Không thể hoàn tất yêu cầu.'));
        return data;
    };
})();

