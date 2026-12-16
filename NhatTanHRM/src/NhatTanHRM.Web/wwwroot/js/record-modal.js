(() => {
    'use strict';
    const routes = {
        ExecutiveDashboard: ['Details', 'Report'],
        Employee: ['Create', 'Edit', 'Details', 'Resign', 'ReturnToWork'], EmployeeEducation: ['Create', 'Edit', 'Details'],
        EmployeeContract: ['Create', 'Edit', 'Details', 'MineDetails', 'Renew', 'Terminate', 'Cancel'],
        CandidateApplicants: ['Create', 'Edit', 'Details'], Branch: ['Create', 'Edit', 'Details'],
        Department: ['Create', 'Edit', 'Details'], Position: ['Create', 'Edit', 'Details'],
        ContractType: ['Create', 'Edit', 'Details'], AccountManagement: ['Create', 'Edit', 'Details', 'ResetPassword'],
        Account: ['ChangePassword'], MyProfile: ['RequestChange', 'RequestDetails'],
        WorkRequests: ['Create', 'Details'], AttendanceExplanation: ['Create', 'Details'],
        EmployeeChangeRequests: ['Details'], CompanyHolidays: ['Edit', 'Details'],
        WorkShift: ['Edit', 'Details'], WorkSchedulePattern: ['Edit', 'Details'],
        Attendance: ['Device', 'DeviceDetails', 'Mapping', 'MappingDetails', 'Resolve', 'EventDetails'], LeaveManagement: ['Type', 'TypeDetails'],
        PayrollComponents: ['Edit', 'Details'], PayrollTemplates: ['Edit', 'Details'], MyPayslips: ['Detail'], AuthorizationV2: ['CreateRole', 'EditRole', 'RoleDetails']
    };
    const allowed = new Set(Object.entries(routes).flatMap(([controller, actions]) => actions.map(action => (controller + '/' + action).toLowerCase())));
    const loaded = new Map();
    let element, body, modal, activeUrl, readRequest, writePending = false, opener, revision = 0, actionObserver;
    function targetUrl(value) {
        const url = new URL(value, location.href), parts = url.pathname.split('/').filter(Boolean);
        return url.origin === location.origin && allowed.has((parts[0] + '/' + parts[1]).toLowerCase()) ? url : null;
    }
    function ensure() {
        if (element) return;
        element = document.createElement('div'); element.id = 'recordModal'; element.className = 'modal fade';
        element.tabIndex = -1; element.setAttribute('aria-labelledby', 'recordModalTitle');
        element.innerHTML = '<div class="modal-dialog modal-xl modal-dialog-centered modal-dialog-scrollable"><div class="modal-content"><div class="modal-header"><h2 class="modal-title" id="recordModalTitle">Thông tin</h2><button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Đóng"></button></div><div class="modal-body"></div></div></div>';
        document.body.append(element); body = element.querySelector('.modal-body');
        modal = bootstrap.Modal.getOrCreateInstance(element, { backdrop: true, keyboard: true });
        element.addEventListener('hide.bs.modal', () => { ++revision; readRequest?.abort(); });
        element.addEventListener('hidden.bs.modal', () => { clearActions(); body.replaceChildren(); opener?.focus?.({ preventScroll: true }); });
    }
    function clearActions() {
        actionObserver?.disconnect(); actionObserver = null;
        element?.querySelector('[data-record-footer]')?.remove();
    }
    function mountActions(fragment) {
        // Preserve original form controls and feature handlers. The fixed footer
        // forwards activation to those controls, including native validation.
        const action = new URL(activeUrl).pathname.split('/').filter(Boolean)[1]?.toLowerCase() || '';
        if (action === 'detail' || action.endsWith('details') || action === 'report') return;
        const forms = fragment.querySelectorAll('form');
        if (forms.length !== 1 || forms[0].method.toLowerCase() !== 'post' || forms[0].closest('[hidden],.tab-pane')) return;
        // The form tag helper appends the anti-forgery input after its actions.
        let actions = [...forms[0].children].reverse().find(node => !node.matches('input[type=hidden],script,template'));
        if (actions?.matches('button[type=submit],button:not([type]),input[type=submit]')) {
            const wrapper = document.createElement('div'); actions.before(wrapper); wrapper.append(actions); actions = wrapper;
        }
        if (!actions?.matches('div') || !actions.querySelector('button[type=submit],button:not([type]),input[type=submit]') || actions.querySelector('input:not([type=submit]):not([type=hidden]),select,textarea')) return;
        const originals = [...actions.querySelectorAll('button,a[href],input[type=submit]')];
        if (!originals.length) return;
        const footer = document.createElement('div'); footer.className = 'modal-footer'; footer.dataset.recordFooter = '';
        const pairs = originals.map(original => {
            const control = original.tagName === 'INPUT' ? document.createElement('button') : original.cloneNode(true);
            control.removeAttribute('id'); control.removeAttribute('name'); control.removeAttribute('form');
            control.querySelectorAll('[id]').forEach(node => node.removeAttribute('id'));
            if (control.tagName === 'BUTTON') control.type = 'button';
            control.addEventListener('click', event => { event.preventDefault(); event.stopImmediatePropagation(); if (!original.disabled) original.click(); }, true);
            footer.append(control);
            return { original, control };
        });
        const sync = () => pairs.forEach(({original, control}) => {
            control.className = original.className;
            control.innerHTML = original.tagName === 'INPUT' ? '' : original.innerHTML;
            control.querySelectorAll('[id]').forEach(node => node.removeAttribute('id'));
            if (original.tagName === 'INPUT') control.textContent = original.value;
            if ('disabled' in control) control.disabled = original.disabled;
            control.setAttribute('aria-disabled', String(!!original.disabled));
        });
        sync(); actions.dataset.recordActions = ''; actions.hidden = true;
        actionObserver = new MutationObserver(sync);
        actionObserver.observe(actions, { attributes:true, childList:true, characterData:true, subtree:true });
        element.querySelector('.modal-content').append(footer);
    }
    function message(text) {
        let error = body.querySelector('[data-record-error]');
        if (!error) { error = document.createElement('div'); error.className = 'alert alert-danger'; error.dataset.recordError = ''; error.setAttribute('role', 'alert'); body.prepend(error); }
        error.textContent = text; error.scrollIntoView({ block: 'nearest' });
    }
    function knownScript(src) {
        return [...document.scripts].some(script => script.src && new URL(script.src).href === src);
    }
    async function script(source) {
        if (!source.src) {
            const inline = document.createElement('script'); inline.textContent = source.textContent; body.append(inline); inline.remove(); return;
        }
        const src = new URL(source.getAttribute('src'), location.origin).href;
        if (new URL(src).origin !== location.origin) throw new Error('Không thể tải thành phần biểu mẫu.');
        if (loaded.has(src)) return loaded.get(src);
        if (knownScript(src)) return;
        const promise = new Promise((resolve, reject) => {
            const node = document.createElement('script'); node.src = src; node.async = false;
            node.onload = resolve; node.onerror = () => { node.remove(); loaded.delete(src); reject(new Error('Không tải được thành phần biểu mẫu. Vui lòng thử lại.')); };
            document.body.append(node);
        });
        loaded.set(src, promise); await promise;
    }
    function compact(fragment) {
        // Full-page views retain their navigation; the dialog supplies its own shell.
        const emptied = new Set();
        const strip = node => { const parent = node.parentElement; node.remove(); if (parent !== fragment) emptied.add(parent); };
        for (const link of fragment.querySelectorAll('a[href]')) {
            if (link.hasAttribute('data-record-close') || /^(quay lại|trở về|hủy bỏ|đóng)$/iu.test(link.textContent.trim())) strip(link);
        }
        const heading = fragment.querySelector('h1,h2,h3,h4');
        if (heading && !heading.closest('form,.tab-pane,.card')) {
            const block = heading.parentElement;
            if (block !== fragment && !block.querySelector('a,button,input,select,textarea,form') && [...block.children].every(child => child === heading || child.matches('p'))) strip(block);
            else strip(heading);
        }
        for (const wrapper of emptied) {
            if (wrapper && !wrapper.children.length && !wrapper.textContent.trim() && !wrapper.id) strip(wrapper);
        }
        for (const card of fragment.querySelectorAll('.card')) {
            if (card.querySelector('form') && !card.closest('form') || card.parentElement === fragment || card.parentElement?.classList.contains('container-fluid')) card.dataset.recordShell = '';
        }
    }
    async function render(html, version, files = null) {
        if (version !== revision) return;
        const retainedTab = files !== null ? body.querySelector('[data-bs-toggle="tab"].active,[data-bs-toggle="pill"].active')?.getAttribute('data-bs-target') : null;
        const page = new DOMParser().parseFromString(html, 'text/html');
        window.PageMessages?.take(page);
        let fragment = page.querySelector('[data-record-fragment]');
        if (!fragment && !page.querySelector('main,header.topbar') && page.querySelector('form')) {
            fragment = document.createElement('section'); fragment.dataset.recordFragment = ''; fragment.append(...page.body.childNodes);
        }
        if (!fragment) throw new Error('Không tải được biểu mẫu hoặc chi tiết. Vui lòng kiểm tra quyền và phiên đăng nhập.');
        compact(fragment);
        const owner = new URL(activeUrl).pathname.split('/').filter(Boolean)[0];
        const deviceDetails = owner === 'Attendance' && new URL(activeUrl).pathname.split('/').filter(Boolean)[1]?.toLowerCase() === 'devicedetails';
        const size = deviceDetails || ['Employee', 'CandidateApplicants', 'MyProfile', 'EmployeeContract'].includes(owner) ? 'xl' :
            fragment.querySelectorAll('input:not([type=hidden]),select,textarea').length > 8 ? 'lg' : 'md';
        const dialog = element.querySelector('.modal-dialog');
        dialog.classList.remove('modal-sm', 'modal-lg', 'modal-xl');
        if (size !== 'md') dialog.classList.add('modal-' + size);
        const scripts = [...page.querySelectorAll('script:not([type]),script[type="text/javascript"],script[type="application/javascript"]')]; scripts.forEach(node => node.remove());
        for (const style of page.querySelectorAll('link[rel=stylesheet]')) {
            const href = new URL(style.getAttribute('href'), location.origin).href;
            if (![...document.querySelectorAll('link[rel=stylesheet]')].some(node => node.href === href)) { style.href = href; document.head.append(style); }
        }
        if (version !== revision) return;
        if (files) for (const input of files) {
            const next = [...fragment.querySelectorAll('input[type=file]')].find(node => node.name === input.name);
            if (next) { input.className = next.className; next.replaceWith(input); }
        }
        clearActions(); body.replaceChildren(fragment); element.querySelector('.modal-title').textContent = fragment.dataset.title || 'Thông tin';
        for (const source of scripts) { if (version !== revision) return; await script(source); }
        if (version !== revision) return;
        window.AppForms.mount(fragment); body.scrollTop = 0;
        if (retainedTab && !fragment.querySelector('.input-validation-error')) {
            const tab = [...fragment.querySelectorAll('[data-bs-toggle="tab"],[data-bs-toggle="pill"]')].find(node => node.getAttribute('data-bs-target') === retainedTab);
            if (tab) bootstrap.Tab.getOrCreateInstance(tab).show();
        }
        mountActions(fragment);
        fragment.querySelector('.input-validation-error,input:not([type=hidden]):not([readonly]),select,textarea')?.focus({ preventScroll: true });
    }
    function assertResponse(response) {
        const path = new URL(response.url).pathname.toLowerCase();
        if (response.status === 401 || path === '/account/login') throw new Error('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.');
        if (response.status === 403 || path === '/account/accessdenied') throw new Error('Bạn không có quyền thực hiện thao tác này.');
    }
    async function open(value, { saved = false } = {}) {
        const url = targetUrl(value); if (!url || writePending) return;
        ensure(); readRequest?.abort(); const request = new AbortController(); readRequest = request;
        const version = ++revision; activeUrl = url.href;
        if (!element.classList.contains('show')) { opener = document.activeElement; modal.show(); }
        body.setAttribute('aria-busy', 'true');
        const previousFooter = element.querySelector('[data-record-footer]');
        if (previousFooter) previousFooter.inert = true;
        body.querySelector('.ui-modal-loader')?.remove();
        const loadingTimer = setTimeout(() => {
            if (version !== revision || request.signal.aborted) return;
            const loader = document.createElement('div'); loader.className = 'ui-loading ui-modal-loader'; loader.setAttribute('role', 'status');
            loader.innerHTML = '<span class="spinner-border" aria-hidden="true"></span><span>Đang tải nội dung…</span>';
            body.append(loader);
        }, 150);
        try {
            const response = await fetch(url, { signal: request.signal, credentials: 'same-origin', cache: 'no-store', headers: { 'X-Record-Modal': '1', 'X-Requested-With': 'XMLHttpRequest' } });
            assertResponse(response); if (!response.ok) throw new Error('Không tải được nội dung. Vui lòng thử lại.');
            await render(await response.text(), version);
            if (saved) document.dispatchEvent(new Event('record-saved'));
        } catch (error) { if (!request.signal.aborted && version === revision) message(error.message || 'Không kết nối được máy chủ.'); }
        finally { clearTimeout(loadingTimer); if (version === revision) { body.removeAttribute('aria-busy'); body.querySelector('.ui-modal-loader')?.remove(); const footer = element.querySelector('[data-record-footer]'); if (footer) footer.inert = false; } }
    }
    async function submit(form, submitter = null) {
        if (writePending) return;
        if (!form.reportValidity() || window.jQuery?.fn?.valid && !window.jQuery(form).valid()) {
            const pane = form.querySelector('.input-validation-error')?.closest('.tab-pane');
            if (pane) form.querySelector('[data-bs-target="#' + CSS.escape(pane.id) + '"]')?.click();
            return;
        }
        const url = new URL(submitter?.getAttribute('formaction') || form.getAttribute('action') || activeUrl, activeUrl || location.href);
        if (url.origin !== location.origin) return;
        const payload = submitter ? new FormData(form, submitter) : new FormData(form);
        const files = [...form.querySelectorAll('input[type=file]')];
        const version = revision, buttons = [...form.querySelectorAll('button[type=submit],button:not([type]),input[type=submit]')];
        writePending = true; buttons.forEach(button => { button.dataset.recordDisabled = button.disabled ? '1' : '0'; button.disabled = true; });
        body.setAttribute('aria-busy', 'true');
        try {
            const response = await fetch(url, { method: 'POST', credentials: 'same-origin', cache: 'no-store', body: payload, headers: { 'X-Record-Modal': '1', 'X-Requested-With': 'XMLHttpRequest' } });
            assertResponse(response);
            if ((response.headers.get('content-type') || '').includes('application/json')) {
                const result = await response.json();
                if (!response.ok || !result.success) throw new Error(window.PageMessages ? window.PageMessages.errorText(result, 'Chưa lưu được dữ liệu. Vui lòng kiểm tra biểu mẫu.') : result.message || 'Chưa lưu được dữ liệu. Vui lòng kiểm tra biểu mẫu.');
                writePending = false;
                document.dispatchEvent(new Event('record-saved'));
                if (result.message) window.PageMessages?.show(result.message);
                if (version === revision && result.detailUrl) await open(result.detailUrl);
                else if (version === revision && result.closeModal) modal.hide();
                return;
            }
            const validationHtml = (response.status === 400 || response.status === 422) && (response.headers.get('content-type') || '').includes('text/html');
            if (!response.ok && !validationHtml)
                throw new Error(window.PageMessages ? await window.PageMessages.responseError(response, 'Không thể lưu dữ liệu. Vui lòng thử lại.') : 'Không thể lưu dữ liệu. Vui lòng thử lại.');
            const html = await response.text();
            if (version !== revision) return;
            await render(html, version, response.redirected ? null : files);
            if (response.redirected) { activeUrl = response.url; document.dispatchEvent(new Event('record-saved')); }
        } catch (error) { if (version === revision) message(error.message || 'Không kết nối được máy chủ; chưa có xác nhận lưu.'); }
        finally {
            writePending = false; body.removeAttribute('aria-busy');
            buttons.forEach(button => { button.disabled = button.dataset.recordDisabled === '1'; delete button.dataset.recordDisabled; });
        }
    }
    document.addEventListener('click', event => {
        if (event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        const link = event.target.closest('a[href]');
        if (!link || link.target || link.hasAttribute('download')) return;
        if (element?.contains(link) && link.hasAttribute('data-record-close')) { event.preventDefault(); modal.hide(); return; }
        const url = targetUrl(link.href);
        if (url) { event.preventDefault(); open(url); }
        else if (element?.contains(link) && new URL(link.href).origin === location.origin && !link.href.includes('#')) {
            const path = new URL(link.href).pathname.toLowerCase();
            const parts = path.split('/').filter(Boolean), owner = new URL(activeUrl).pathname.split('/').filter(Boolean)[0].toLowerCase();
            if (/\/(index)?$/.test(path) || parts.length === 1 && parts[0] === owner || path === new URL(location.href).pathname.toLowerCase()) { event.preventDefault(); modal.hide(); }
        }
    });
    document.addEventListener('submit', event => {
        if (event.defaultPrevented || !element?.contains(event.target)) return;
        const form = event.target;
        if (form.method.toLowerCase() !== 'post') return;
        event.preventDefault(); submit(form, event.submitter);
    });
    window.RecordModal = {
        open, submit, compact, contains: node => !!element?.contains(node), close: () => modal?.hide(),
        refresh: expected => { if (element?.classList.contains('show') && (!expected || expected === activeUrl)) return open(activeUrl); },
        saved: (source, detailUrl) => {
            if (source.dataset.lookupFragment) return window.LookupSelect.saved(source, detailUrl);
            document.dispatchEvent(new Event('record-saved'));
            if (source.isConnected && element?.contains(source)) return open(detailUrl || activeUrl);
        },
        get url() { return activeUrl; }
    };
})();
