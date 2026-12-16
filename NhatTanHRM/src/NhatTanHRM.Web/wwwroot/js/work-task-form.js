(() => {
    function selectPane(form, name) {
        const panes = [...form.querySelectorAll('[data-task-edit-pane]')];
        if (!panes.some(pane => pane.dataset.taskEditPane === name)) return;
        panes.forEach(pane => pane.hidden = pane.dataset.taskEditPane !== name);
        form.querySelectorAll('[data-task-edit-tab]').forEach(button => {
            const active = button.dataset.taskEditTab === name;
            button.classList.toggle('active', active);
            button.setAttribute('aria-selected', String(active));
        });
    }
    document.addEventListener('click', event => {
        const tab = event.target.closest('[data-task-edit-tab]');
        if (tab) { selectPane(tab.closest('form'), tab.dataset.taskEditTab); return; }
        const cancel = event.target.closest('[data-task-form-cancel]');
        const modal = cancel?.closest('.modal');
        if (modal && window.bootstrap) { event.preventDefault(); bootstrap.Modal.getOrCreateInstance(modal).hide(); }
    });
    document.addEventListener('keydown', event => {
        const button = event.target.closest('[data-task-edit-tab]');
        if (!button || !['ArrowLeft','ArrowRight','Home','End'].includes(event.key)) return;
        const form = button.closest('form');
        const buttons = [...form.querySelectorAll('[data-task-edit-tab]')];
        const current = buttons.indexOf(button);
        const index = event.key === 'Home' ? 0 : event.key === 'End' ? buttons.length - 1 : (current + (event.key === 'ArrowRight' ? 1 : -1) + buttons.length) % buttons.length;
        event.preventDefault(); buttons[index].focus(); selectPane(form, buttons[index].dataset.taskEditTab);
    });
    document.addEventListener('invalid', event => {
        const pane = event.target.closest('[data-task-edit-pane]');
        if (pane) selectPane(pane.closest('form'), pane.dataset.taskEditPane);
    }, true);

    function standalone(form) { return !form.closest('.modal,#wmDetailPanel'); }
    document.addEventListener('submit', async event => {
        const form = event.target.closest('[data-work-composer]');
        if (!form || !standalone(form) || event.defaultPrevented) return;
        event.preventDefault();
        if (form.dataset.submitting === 'true' || !window.workComposer || !window.workComposer.prepare(form)) return;
        let error = form.querySelector('.wm-task-form-error');
        if (!error) { error = document.createElement('div'); error.className = 'alert alert-danger wm-task-form-error'; error.setAttribute('role','alert'); form.prepend(error); }
        error.hidden = true;
        form.dataset.submitting = 'true';
        const payload = new FormData(form);
        const controls = [...form.elements].filter(item => 'disabled' in item).map(item => ({item, disabled:item.disabled}));
        controls.forEach(control => control.item.disabled = true);
        let navigating = false;
        try {
            const response = await fetch(form.action, {method:'POST', body:payload, credentials:'same-origin', headers:{'X-Work-Ajax':'1'}});
            const json = (response.headers.get('content-type') || '').includes('application/json');
            const data = json ? await response.json() : await response.text();
            if (!response.ok || !json || response.redirected) {
                if (json && data && typeof data === 'object') window.workComposer.showError(form,data);
                const message = json && data?.errors ? Object.values(data.errors).flat().join(' ') : json && typeof data === 'string' ? data : json && data?.message ? data.message : 'Không thể tạo công việc. Nội dung đã nhập được giữ lại; hãy kiểm tra dữ liệu và quyền.';
                throw new Error(message);
            }
            if (!data?.id) throw new Error('Máy chủ chưa xác nhận công việc được tạo. Hãy tải lại để kiểm tra trước khi gửi lại.');
            navigating = true; form.dataset.dirty = 'false'; location.assign('/MyWork/Details/' + encodeURIComponent(data.id));
        } catch (reason) { error.textContent = reason.message; error.hidden = false; }
        finally {
            if (!navigating) delete form.dataset.submitting;
            controls.forEach(control => control.item.disabled = control.disabled);
        }
    });
    document.addEventListener('formdata', event => {
        const form = event.target;
        if (form.matches('[data-work-composer]') && standalone(form)) window.workComposer?.appendFiles(form, event.formData);
    });
    for (const name of ['input','change']) document.addEventListener(name, event => {
        const form = event.target.closest('[data-work-composer],[data-task-edit-form]');
        if (form && standalone(form)) form.dataset.dirty = 'true';
    });
    window.addEventListener('beforeunload', event => {
        const dirty = [...document.querySelectorAll('[data-work-composer],[data-task-edit-form]')].some(form => standalone(form) && form.dataset.dirty === 'true' && form.dataset.submitting !== 'true');
        if (dirty) { event.preventDefault(); event.returnValue = ''; }
    });
})();
