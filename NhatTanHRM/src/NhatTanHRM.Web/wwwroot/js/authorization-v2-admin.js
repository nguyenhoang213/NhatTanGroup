(() => {
    'use strict';
    const search = document.getElementById('authv2-permission-search');
    const normalized = value => value.toLocaleLowerCase('vi').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd');
    search?.addEventListener('keydown', event => { if (event.key === 'Enter') event.preventDefault(); });
    search?.addEventListener('input', () => {
        const term = normalized(search.value.trim());
        let visible = 0;
        document.querySelectorAll('[data-permission-row]').forEach(row => {
            row.hidden = !normalized(row.dataset.search || '').includes(term);
            if (!row.hidden) visible++;
        });
        document.querySelectorAll('.authv2-permission-group').forEach(group => {
            group.hidden = ![...group.querySelectorAll('[data-permission-row]')].some(row => !row.hidden);
            if (term && !group.hidden) group.open = true;
        });
        const status = document.getElementById('authv2-filter-status');
        if (status) status.textContent = term ? `${visible} nghiệp vụ phù hợp.` : '';
    });
    const scope = document.getElementById('ScopeKind');
    scope?.addEventListener('change', () => {
        const branches = document.getElementById('authv2-branches');
        if (!branches) return;
        branches.hidden = scope.value !== '5';
        if (branches.hidden) branches.querySelectorAll('input[type="checkbox"]').forEach(input => { input.checked = false; });
    });
    // Show missing dependencies without granting any extra permission on the user's behalf.
    const form = document.getElementById('authv2-editor');
    let dirty = false, submitted = false;
    const snapshot = () => JSON.stringify([...new FormData(form || document.createElement('form'))]);
    const original = snapshot();
    function updateDirty() {
        dirty = snapshot() !== original;
        const label = document.getElementById('authv2-dirty');
        if (label) { label.textContent = dirty ? 'Có thay đổi chưa lưu' : 'Đã lưu'; label.classList.toggle('authv2-dirty', dirty); }
    }
    form?.addEventListener('input', updateDirty);
    form?.addEventListener('change', updateDirty);
    form?.addEventListener('submit', () => { submitted = true; });
    window.addEventListener('beforeunload', event => { if (dirty && !submitted) { event.preventDefault(); event.returnValue = ''; } });
    document.querySelectorAll('[data-authv2-expand]').forEach(button => button.addEventListener('click', () => {
        form?.querySelectorAll('.authv2-permission-group:not([hidden])').forEach(group => group.open = button.dataset.authv2Expand === 'true');
    }));
    document.getElementById('authv2-role-filter')?.addEventListener('input', event => {
        document.querySelectorAll('.authv2-role-panel .nav-link').forEach(link => link.hidden = !normalized(link.textContent).includes(normalized(event.target.value)));
    });
    const groupControls = group => [...group.querySelectorAll('input[name="Codes"]:not(:disabled),select[name^="Overrides["][name$=".Mode"]:not(:disabled)')];
    const groupCounts = () => {
        form?.querySelectorAll('.authv2-permission-group').forEach(group => {
            const controls = groupControls(group), count = group.querySelector('[data-authv2-group-count]');
            if(count)count.textContent = `${controls.filter(input => input.tagName === 'SELECT' ? input.value === '1' : input.checked).length}/${controls.length} quyền đã chọn`;
        });
    };
    form?.addEventListener('click', event => {
        const button = event.target.closest('[data-authv2-group-select]');
        if(!button || button.disabled)return;
        const group = button.closest('.authv2-permission-group');
        if(!group)return;
        const select = button.dataset.authv2GroupSelect === 'all';
        // Apply to the whole named group, including rows temporarily hidden by search.
        for(const input of groupControls(group)){
            if(input.tagName === 'SELECT')input.value = select ? '1' : '0';
            else input.checked = select;
        }
        group.dispatchEvent(new Event('change', {bubbles:true}));
    });
    form?.addEventListener('change', groupCounts);
    groupCounts();
    const dependencies = () => {
        if (!form) return;
        const checked = new Set([...form.querySelectorAll('input[name="Codes"]:checked')].map(input => input.value));
        form.querySelectorAll('input[name="Codes"][data-dependencies]').forEach(input => {
            const missing = input.checked && input.dataset.dependencies.split(',').filter(Boolean).some(code => !checked.has(code));
            const hint = input.closest('.authv2-permission')?.querySelector('.authv2-dependency');
            hint?.classList.toggle('text-danger', Boolean(missing));
            hint?.classList.toggle('text-muted', !missing);
        });
    };
    form?.addEventListener('change', dependencies);
    dependencies();
    document.querySelectorAll('[data-authv2-reset]').forEach(reset => reset.addEventListener('submit', event => {
        if (!window.confirm(reset.dataset.authv2Confirm || 'Bỏ toàn bộ quyền cấp riêng và từ chối riêng, giữ nguyên vai trò và phạm vi?')) event.preventDefault();
    }));
})();
