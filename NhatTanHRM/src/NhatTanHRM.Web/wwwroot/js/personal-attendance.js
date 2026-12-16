document.addEventListener('DOMContentLoaded', () => {

    const modalElement =
        document.getElementById('paDetailModal');

    const modalBody =
        document.getElementById('paDetailBody');

    if (!modalElement || !modalBody) return;

    const modal =
        bootstrap.Modal.getOrCreateInstance(modalElement);
    const title = document.getElementById('paDetailModalTitle');
    const footer = modalElement.querySelector('.modal-footer');
    let detailRevision = 0;
    modalElement.addEventListener('hide.bs.modal', () => { ++detailRevision; });
    modalElement.addEventListener('hide.bs.modal', event => {
        if (modalBody.querySelector('[data-attendance-edit-form][data-saving="true"]')) event.preventDefault();
    });

    modalBody.addEventListener('click', async event => {
        const button = event.target.closest('[data-edit-punch-url]');
        if (!button) return;
        button.disabled = true;
        const revision = detailRevision;
        try {
            const response = await fetch(button.dataset.editPunchUrl, { credentials: 'same-origin', cache: 'no-store' });
            if (!response.ok || response.redirected) throw new Error(response.status === 403 ? 'Bạn không có quyền sửa giờ chấm công.' : (await response.text()).slice(0, 300));
            const markup = await response.text();
            if (revision !== detailRevision || !modalElement.classList.contains('show')) return;
            modalBody.innerHTML = markup;
            title.textContent = 'Sửa giờ chấm công';
            footer.hidden = true;
            modalBody.querySelector('[name=LocalTime]')?.focus();
        } catch (failure) {
            button.disabled = false;
            window.alert(failure.message || 'Không mở được lượt chấm công.');
        }
    });
    modalBody.addEventListener('submit', async event => {
        const form = event.target.closest('[data-attendance-edit-form]');
        if (!form) return;
        event.preventDefault();
        if (form.dataset.saving === 'true' || !form.reportValidity()) return;
        form.dataset.saving = 'true';
        const submit = form.querySelector('[type=submit]');
        const error = form.querySelector('[data-attendance-edit-error]');
        const label = submit.textContent;
        submit.disabled = true; submit.textContent = 'Đang lưu…'; error.hidden = true;
        try {
            const response = await fetch(form.action, { method: 'POST', credentials: 'same-origin', body: new FormData(form) });
            if (!response.ok || response.redirected) throw new Error(response.status === 403 ? 'Bạn không có quyền sửa giờ chấm công.' : (await response.text()).slice(0, 300));
            const result = await response.json();
            if (!result.success) throw new Error('Chưa lưu được giờ chấm công.');
            location.reload();
        } catch (failure) {
            error.textContent = failure.message || 'Không lưu được giờ chấm công.';
            error.hidden = false;
            form.dataset.saving = 'false';
            submit.disabled = false; submit.textContent = label;
        }
    });

    const openDay = (cell) => {
        ++detailRevision;

        const day = cell.dataset.paDay;

        const template =
            document.getElementById(`pa-detail-${day}`);

        if (!template) return;

        modalBody.replaceChildren(
            template.content.cloneNode(true)
        );

        modalBody.scrollTop = 0;
        title.textContent = 'Chi tiết chấm công';
        footer.hidden = false;

        modal.show();
    };

    document.addEventListener('click', event => {
        const cell = event.target.closest('.pa-page [data-pa-day]');
        if (cell) openDay(cell);
    });
    document.addEventListener('keydown', event => {
        const cell = event.target.closest('.pa-page [data-pa-day]');
        if (cell && (event.key === 'Enter' || event.key === ' ')) { event.preventDefault(); openDay(cell); }
    });

    modalBody.addEventListener('click', async event => {
        const button = event.target.closest('[data-explain-url]');
        if (!button) return;
        button.disabled = true;
        try {
            const response = await fetch(button.dataset.explainUrl, { credentials: 'same-origin' });
            if (!response.ok) throw new Error(await response.text());
            modalBody.innerHTML = await response.text();
            title.textContent = button.dataset.actionLabel || 'Giải trình chấm công';
            footer.hidden = true;
            const form = modalBody.querySelector('[data-explanation-form]');
            const type = form.querySelector('[data-explanation-type]');
            const input = form.querySelector('input[type=file]');
            const preview = form.querySelector('[data-explanation-preview]');
            const syncType = () => {
                const value = Number(type.value);
                form.querySelector('[data-explanation-in]').hidden = value === 1 || value === 3 || value === 4;
                form.querySelector('[data-explanation-out]').hidden = value === 0 || value === 3 || value === 4;
            };
            type.addEventListener('change', syncType); syncType();
            const renderFiles = () => {
                preview.replaceChildren();
                [...input.files].forEach((file, index) => {
                    const item = document.createElement('span');
                    item.className = 'badge text-bg-light border';
                    item.textContent = file.name + ' ';
                    const remove = document.createElement('button');
                    remove.type = 'button'; remove.className = 'btn btn-sm p-0';
                    remove.textContent = '×'; remove.setAttribute('aria-label', `Bỏ ${file.name}`);
                    remove.addEventListener('click', () => {
                        const transfer = new DataTransfer();
                        [...input.files].forEach((candidate, position) => {
                            if (position !== index) transfer.items.add(candidate);
                        });
                        input.files = transfer.files; renderFiles();
                    });
                    item.append(remove); preview.append(item);
                });
            };
            input.addEventListener('change', renderFiles);
            form.addEventListener('submit', async submitEvent => {
                submitEvent.preventDefault();
                if (form.dataset.saving === 'true' || form.dataset.saved === 'true') return;
                form.dataset.saving = 'true';
                const version = detailRevision;
                const submit = form.querySelector('[type=submit]');
                submit.disabled = true;
                const error = form.querySelector('[data-explanation-error]');
                error.hidden = true;
                let persisted = false;
                try {
                    const saved = await fetch(form.action, { method: 'POST', credentials: 'same-origin',
                        body: new FormData(form), headers: { 'X-Record-Modal': '1', 'X-Requested-With': 'XMLHttpRequest' } });
                    if (!saved.ok) throw new Error((await saved.text()).slice(0, 500));
                    const result = await saved.json();
                    if (!result.success || !result.detailUrl) throw new Error(result.message || 'Chưa nhận được xác nhận gửi giải trình.');
                    persisted = true;
                    form.dataset.saved = 'true';
                    if (version === detailRevision && modalElement.classList.contains('show')) {
                        modalElement.addEventListener('hidden.bs.modal', () => {
                            if (detailRevision === version + 1) window.RecordModal.open(result.detailUrl);
                        }, { once: true });
                        modal.hide();
                    }
                    document.dispatchEvent(new Event('notifications-changed'));
                    const fresh = await fetch(location.pathname + location.search, { credentials: 'same-origin', cache: 'no-store', headers: { 'X-Attendance-Refresh': '1' } });
                    if (!fresh.ok || fresh.redirected) throw new Error('Đã gửi nhưng chưa cập nhật được lịch chấm công. Hãy tải lại trang.');
                    const updated = new DOMParser().parseFromString(await fresh.text(), 'text/html').querySelector('.pa-page');
                    const current = document.querySelector('.pa-page');
                    if (!current || !updated) throw new Error('Không thể cập nhật lịch chấm công.');
                    current.replaceWith(updated);
                } catch (failure) {
                    if (persisted) {
                        const warning = document.createElement('div'); warning.className = 'alert alert-warning'; warning.setAttribute('role', 'status');
                        warning.textContent = failure.message || 'Đã gửi giải trình; hãy tải lại lịch để xem dữ liệu mới.';
                        document.querySelector('.pa-page')?.prepend(warning); return;
                    }
                    error.textContent = failure.message || 'Không thể gửi giải trình.';
                    error.hidden = false; submit.disabled = false;
                } finally {
                    form.dataset.saving = 'false';
                }
            });
            form.querySelector('select')?.focus();
        } catch (failure) {
            button.disabled = false;
            window.alert(failure.message || 'Không thể mở biểu mẫu giải trình.');
        }
    });

});
