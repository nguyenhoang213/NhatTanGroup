(() => {
    document.querySelectorAll('[data-document-folder-form]').forEach(form => {
        const branch = form.querySelector('[name="BranchId"]');
        const department = form.querySelector('[name="DepartmentId"]');
        const field = form.querySelector('[data-document-department-field]');
        const update = () => {
            const enabled = !!branch.value && form.dataset.departmentBranchIds.split(',').includes(branch.value);
            field.hidden = !enabled;
            department.disabled = !enabled;
            if (!enabled) department.value = '';
        };
        branch.addEventListener('change', update);
        update();
    });
    if (window.matchMedia('(max-width: 767px)').matches) {
        document.querySelectorAll('[data-document-tree-panel]').forEach(panel => { panel.open = false; });
    }
    if (window.companyDocumentsBound) return;
    window.companyDocumentsBound = true;
    document.addEventListener('change', event => {
        const input = event.target.closest('[data-document-upload]');
        if (!input) return;
        input.setCustomValidity(input.files?.[0]?.size > 20 * 1024 * 1024 ? 'Tệp tài liệu không được vượt quá 20 MB.' : '');
        input.reportValidity();
    });
    document.addEventListener('submit', event => {
        const form = event.target.closest('form[data-document-confirm]');
        if (form && !window.confirm(form.dataset.documentConfirm)) {
            event.preventDefault();
            event.stopImmediatePropagation();
        }
    }, true);
})();
