(() => {
    const form = document.getElementById('report-filter');
    const results = document.getElementById('report-results');
    const period = document.getElementById('report-period');
    const status = document.getElementById('report-status');
    const globalCompany = document.getElementById('global-company');
    const fields = Array.from(new FormData(form).keys());
    let applied = results.querySelector('[data-report-result]').dataset;
    let pending;

    function setStatus(message, error = false) {
        status.hidden = !message;
        status.textContent = message;
        status.className = error ? 'notice error' : 'muted';
        status.setAttribute('role', error ? 'alert' : 'status');
    }

    function syncFields(values) {
        for (const name of fields) {
            const field = form.elements[name];
            field.value = values[name];
            field.dispatchEvent(new Event('card:refresh'));
        }
        if (globalCompany) {
            globalCompany.value = values.company;
            globalCompany.dispatchEvent(new Event('card:refresh'));
        }
        period.textContent = values.period;
        const exportLink = document.querySelector('[data-paper-report-export]');
        if (exportLink) {
            const url = new URL(exportLink.href);
            for (const name of ['company', 'from', 'to']) url.searchParams.set(name, values[name]);
            exportLink.href = url;
        }
    }

    async function load(url, historyMode) {
        pending?.abort();
        const request = new AbortController();
        pending = request;
        results.setAttribute('aria-busy', 'true');
        setStatus('Đang tải báo cáo…');
        try {
            const response = await fetch(url, {
                signal: request.signal, headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (pending !== request) return;
            if (response.redirected) {
                location.assign(response.url);
                return;
            }
            if (!response.ok) throw Error(response.status === 403
                ? 'Bạn không có quyền xem báo cáo của công ty đã chọn.'
                : 'Không tải được báo cáo. Vui lòng thử lại.');
            const template = document.createElement('template');
            template.innerHTML = await response.text();
            if (pending !== request) return;
            const fragment = template.content.querySelector('[data-report-result]');
            if (!fragment) throw Error('Không nhận được số liệu báo cáo. Vui lòng thử lại.');
            const wasExpanded = !!results.querySelector('details[open]');
            const activity = fragment.querySelector('details');
            if (activity && wasExpanded) activity.open = true;
            results.replaceChildren(fragment);
            applied = fragment.dataset;
            syncFields(applied);
            for (const name of fields) url.searchParams.set(name, applied[name]);
            if (url.href !== location.href) history[historyMode](null, '', url);
            setStatus('Đã cập nhật báo cáo.');
        } catch (error) {
            if (pending !== request || error.name === 'AbortError') return;
            syncFields(applied);
            if (historyMode === 'replaceState') {
                for (const name of fields) url.searchParams.set(name, applied[name]);
                history.replaceState(null, '', url);
            }
            setStatus(error instanceof TypeError ? 'Không tải được báo cáo. Vui lòng thử lại.' : error.message, true);
        } finally {
            if (pending === request) {
                pending = undefined;
                results.setAttribute('aria-busy', 'false');
            }
        }
    }

    form.addEventListener('submit', event => {
        event.preventDefault();
        const url = new URL(form.action);
        url.search = new URLSearchParams(new FormData(form)).toString();
        load(url, 'pushState');
    });
    form.addEventListener('change', () => form.requestSubmit());
    globalCompany?.addEventListener('card:company-change', event => {
        event.preventDefault();
        const available = Array.from(form.elements.company.options).some(option => option.value === event.detail);
        if (!available) {
            pending?.abort();
            pending = undefined;
            results.setAttribute('aria-busy', 'false');
            syncFields(applied);
            setStatus('Bạn không có quyền xem báo cáo của công ty đã chọn.', true);
            return;
        }
        form.elements.company.value = event.detail;
        form.elements.company.dispatchEvent(new Event('card:refresh'));
        form.requestSubmit();
    });
    window.addEventListener('popstate', () => load(new URL(location.href), 'replaceState'));
})();
