(() => {
    let sidebarState = {};
    try { sidebarState = JSON.parse(localStorage.getItem('nhattancard.sidebar.groups') || '{}') || {}; } catch {}
    window.cardSidebar = () => {
        document.querySelectorAll('.sidebar .nav-group').forEach(group => {
            if (group.dataset.ready) return;
            group.dataset.ready = 'true';
            const name = group.dataset.group;
            if (typeof sidebarState[name] === 'boolean') group.open = sidebarState[name];
            group.addEventListener('toggle', () => {
                if (group.dataset.compact === 'true') return;
                sidebarState[name] = group.open;
                try { localStorage.setItem('nhattancard.sidebar.groups', JSON.stringify(sidebarState)); } catch {}
            });
        });
        queueMicrotask(() => sidebarCompact());
    };
    window.cardSidebar();
    const sidebarCompact = () => {
        const compact = document.body.classList.contains('collapsed') && !matchMedia('(max-width:768px)').matches;
        document.querySelectorAll('.sidebar .nav-group').forEach(group => {
            if (compact) { group.dataset.compact = 'true'; group.open = true; }
            else if (group.dataset.compact === 'true') {
                group.open = typeof sidebarState[group.dataset.group] === 'boolean' ? sidebarState[group.dataset.group] : true;
                delete group.dataset.compact;
            }
        });
    };
    const moneyFormat = new Intl.NumberFormat('en-US', { maximumFractionDigits: 0 });
    window.cardRate = {
        number: value => Number(String(value).replace(',', '.')),
        format: value => String(value ?? '').replace('.', ','),
        sync(root = document) {
            root.querySelectorAll('[data-rate-input]').forEach(input => {
                input.value = this.format(input.value);
                if (input.dataset.original !== undefined) input.dataset.original = this.format(input.dataset.original);
            });
        }
    };
    document.addEventListener('input', event => {
        if (event.target.matches('[data-rate-input]') && !event.isComposing) event.target.value = cardRate.format(event.target.value);
    }, true);
    document.addEventListener('formdata', event => {
        event.target.querySelectorAll('[data-rate-input][name]').forEach(input => {
            if (!input.disabled) event.formData.set(input.name, input.value.replace(',', '.'));
        });
    });
    cardRate.sync();
    document.addEventListener('card:content-updated', () => cardRate.sync());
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
    sidebarCompact();
    matchMedia('(max-width:768px)').addEventListener('change', sidebarCompact);
    menu?.addEventListener('click', () => {
        if (window.matchMedia('(max-width: 768px)').matches) {
            menu.setAttribute('aria-expanded', String(document.body.classList.toggle('mobile-menu')));
        } else {
            const collapsed = document.body.classList.toggle('collapsed');
            localStorage.setItem('card-sidebar', collapsed ? 'compact' : 'wide');
            menu.setAttribute('aria-expanded', String(!collapsed));
            sidebarCompact();
        }
    });
    const companySelector = document.getElementById('global-company');
    const rememberCompany = value => { document.cookie = 'nhattancard.company=' + encodeURIComponent(value) + '; Path=/; Max-Age=31536000; SameSite=Lax'; };
    if (companySelector && !document.cookie.split(';').some(part => part.trim().startsWith('nhattancard.company='))) rememberCompany(companySelector.value);
    companySelector?.addEventListener('change', event => {
        const selected = new CustomEvent('card:company-change', {
            bubbles: true, cancelable: true, detail: event.target.value
        });
        const navigate = event.target.dispatchEvent(selected);
        rememberCompany(event.target.value);
        if (!navigate) return;
        const url = new URL(location.href);
        url.searchParams.set('company', event.target.value);
        url.searchParams.delete('page');
        if (url.pathname.toLowerCase().startsWith('/electroniccards')) {
            url.searchParams.delete('partner'); url.searchParams.delete('product');
        }
        location.assign(url);
    });
    document.addEventListener('click', event => {
        const profitButton = event.target.closest('[data-profit-toggle]');
        if (profitButton) {
            const metric = profitButton.closest('.metric');
            const reveal = profitButton.getAttribute('aria-pressed') !== 'true';
            metric.querySelector('[data-profit-value]').hidden = !reveal;
            metric.querySelector('[data-profit-unit]').hidden = !reveal;
            metric.querySelector('[data-profit-mask]').hidden = reveal;
            metric.querySelector('[data-profit-eye-slash]').toggleAttribute('hidden', reveal);
            profitButton.setAttribute('aria-pressed', String(reveal));
            const label = reveal ? 'Ẩn lợi nhuận' : 'Hiện lợi nhuận';
            profitButton.setAttribute('aria-label', label); profitButton.title = label;
        }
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

