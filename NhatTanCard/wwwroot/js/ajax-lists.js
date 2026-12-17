(() => {
    const main = document.querySelector('main.content');
    const formSelector = 'form[data-ajax-list]';
    const scopeSelector = formSelector + ', [data-ajax-pager]';
    if (!main?.querySelector(scopeSelector)) return;

    const status = document.createElement('p');
    status.className = 'ajax-list-status muted';
    status.setAttribute('role', 'status');
    status.hidden = true;
    main.before(status);
    let pending;
    let searchTimer;
    let applied = new URL(location.href);

    function setStatus(message, failed = false) {
        status.hidden = !message;
        status.className = failed ? 'ajax-list-status notice error' : 'ajax-list-status muted';
        status.textContent = message;
    }

    function cancelRequest() {
        clearTimeout(searchTimer);
        pending?.abort();
        pending = null;
        main.removeAttribute('aria-busy');
        const editor = main.querySelector('form[data-discounts]');
        if (editor) editor.inert = false;
    }

    function syncDiscountScope(editor) {
        if (!editor) return;
        const filter = main.querySelector('[data-discount-scope]');
        for (const name of ['company', 'partner']) {
            filter.elements[name].value = editor.elements[name].value;
            filter.elements[name].dispatchEvent(new Event('card:refresh'));
        }
        const global = document.getElementById('global-company');
        if (global) {
            global.value = applied.searchParams.get('company') || '0';
            global.dispatchEvent(new Event('card:refresh'));
        }
    }

    function updateNavigation(page) {
        const nav = document.querySelector('.sidebar nav');
        const nextNav = page.querySelector('.sidebar nav');
        if (nav && nextNav) nav.replaceChildren(...nextNav.childNodes);
        window.cardSidebar?.();
        const current = document.getElementById('global-company');
        const next = page.getElementById('global-company');
        if (current && next) {
            const selectedCompany = current.value;
            current.replaceChildren(...next.childNodes);
            current.value = [...current.options].some(option => option.value === selectedCompany) ? selectedCompany : '0';
            current.dispatchEvent(new Event('card:refresh'));
        }
        const alertSelector = '.header-actions .header-pop:not(.user)';
        const alerts = document.querySelector(alertSelector);
        const nextAlerts = page.querySelector(alertSelector);
        if (alerts && nextAlerts) alerts.replaceChildren(...nextAlerts.childNodes);
    }

    async function load(url, fromHistory = false) {
        cancelRequest();
        const editor = main.querySelector('form[data-discounts]');
        if (editor && Array.from(editor.querySelectorAll('.rate')).some(field => field.value !== field.dataset.original) &&
            !confirm('Bạn có chiết khấu chưa lưu. Bỏ thay đổi và xem kết quả mới?')) {
            syncDiscountScope(editor);
            if (fromHistory) history.pushState(null, '', applied);
            return;
        }

        const request = new AbortController();
        pending = request;
        if (editor) editor.inert = true;
        main.setAttribute('aria-busy', 'true');
        setStatus('Đang cập nhật kết quả…');
        try {
            const response = await fetch(url, { signal: request.signal, cache: 'no-store' });
            if (pending !== request) return;
            if (response.redirected && /\/Account\/(Login|Denied)(\?|$)/i.test(response.url)) {
                location.assign(response.url);
                return;
            }
            if (!response.ok) throw Error(response.status === 403
                ? 'Bạn không có quyền xem dữ liệu đã chọn.' : 'Không tải được kết quả. Vui lòng thử lại.');
            const page = new DOMParser().parseFromString(await response.text(), 'text/html');
            if (pending !== request) return;
            const updated = page.querySelector('main.content');
            if (!updated?.querySelector(scopeSelector)) throw Error('Không nhận được kết quả tìm kiếm.');
            const focused = document.activeElement;
            const name = focused?.matches(formSelector + ' input[type=search]') ? focused.name : null;
            const caret = name ? focused.selectionStart : null;
            main.replaceChildren(...updated.childNodes);
            updateNavigation(page);
            const dashboard = main.querySelector('[data-dashboard-filter], [data-document-filter]');
            const globalCompany = document.getElementById('global-company');
            if (dashboard && globalCompany) {
                globalCompany.value = dashboard.elements.company.value || '0';
                document.cookie = 'nhattancard.company=' + encodeURIComponent(globalCompany.value) + '; path=/; max-age=31536000; SameSite=Lax';
                globalCompany.dispatchEvent(new Event('card:refresh'));
            }
            main.dispatchEvent(new CustomEvent('card:content-updated', { bubbles: true }));
            if (name) {
                const search = main.querySelector(formSelector)?.elements.namedItem(name);
                search?.focus({ preventScroll: true });
                if (search && caret !== null) search.setSelectionRange(caret, caret);
            }
            applied = new URL(response.url || url);
            if (applied.href !== location.href) history[fromHistory ? 'replaceState' : 'pushState'](null, '', applied);
            setStatus('');
            return true;
        } catch (error) {
            if (pending !== request || error.name === 'AbortError') return;
            syncDiscountScope(editor);
            if (fromHistory && applied.href !== location.href) history.replaceState(null, '', applied);
            setStatus(error instanceof TypeError ? 'Không tải được kết quả. Vui lòng thử lại.' : error.message, true);
            return false;
        } finally {
            if (pending === request) {
                pending = null;
                main.removeAttribute('aria-busy');
                if (editor) editor.inert = false;
            }
        }
    }
    window.cardReloadList = () => load(new URL(location.href), true);

    main.addEventListener('submit', event => {
        const form = event.target;
        if (!form.matches(formSelector)) return;
        event.preventDefault();
        const url = new URL(form.action);
        url.search = new URLSearchParams(new FormData(form)).toString();
        load(url);
    });
    main.addEventListener('input', event => {
        const input = event.target;
        if (!input.matches(formSelector + ' input[type=search]') || event.isComposing) return;
        cancelRequest();
        searchTimer = setTimeout(() => input.form?.requestSubmit(), 280);
    });
    main.addEventListener('change', event => {
        const field = event.target;
        if (field.form?.matches(formSelector) && field.matches('select,input[type=checkbox],input[type=month],input[type=date]')) field.form.requestSubmit();
    });
    main.addEventListener('click', event => {
        const link = event.target.closest('.pager a,[data-ajax-pager] a,[data-ajax-tabs] a');
        if (!link || event.button || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey || link.target) return;
        event.preventDefault();
        load(new URL(link.href));
    });
    document.getElementById('global-company')?.addEventListener('card:company-change', event => {
        const form = main.querySelector(formSelector);
        const field = form?.elements.namedItem('company');
        if (!field) return;
        event.preventDefault();
        if (field instanceof HTMLSelectElement && !Array.from(field.options).some(option => option.value === event.detail)) {
            event.target.value = field.value || '0';
            event.target.dispatchEvent(new Event('card:refresh'));
            setStatus('Công ty này không nằm trong phạm vi của trang.', true);
            return;
        }
        const url = new URL(location.href);
        url.searchParams.set('company', event.detail);
        url.searchParams.delete('page');
        if (form.hasAttribute('data-funds-filter')) url.searchParams.delete('partner');
        load(url);
    });
    window.addEventListener('popstate', () => load(new URL(location.href), true));
})();
