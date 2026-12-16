(() => {
  const form = document.querySelector('[data-permission-form]');
  if (!form) return;
  const account = form.hasAttribute('data-user-matrix');
  const groups = [...form.querySelectorAll('[data-permission-group]')];
  const rows = [...form.querySelectorAll('[data-permission-row]')];
  const toggles = [...form.querySelectorAll('.permission-toggle')];
  const grants = [...form.querySelectorAll('input[data-grant]')];
  let submitting = false;
  const normalize = value => (value || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd').replace(/Đ/g, 'D').toLocaleLowerCase('vi').trim();
  const assign = (node, value) => { if (node) node.textContent = String(value); };
  const effective = button => button.dataset.mode === '1' ||
    button.dataset.mode === '0' && button.dataset.inherited === 'true';
  const paint = button => {
    const mode = button.dataset.mode;
    const inherited = button.dataset.inherited === 'true';
    button.textContent = mode === '2' ? '−' : mode === '1' || inherited ? '✓' : '○';
    button.title = mode === '2' ? 'Thu hồi riêng' : mode === '1' ? 'Cấp riêng' :
      inherited ? 'Kế thừa và đang có quyền' : 'Kế thừa nhưng chưa có quyền';
    button.setAttribute('aria-pressed', effective(button) ? 'true' : 'false');
    const input = button.closest('.permission-right, .permission-custom-item')?.querySelector('[data-mode-input]');
    if (input) input.value = mode;
  };
  const named = [...form.querySelectorAll('input[name], select[name]')]
    .filter(input => input.type !== 'hidden' && input.type !== 'submit');
  const original = new Map(named.map(input => [input, input.type === 'checkbox' ? input.checked : input.value]));
  toggles.forEach(button => { button.dataset.initialMode = button.dataset.mode; paint(button); });
  const changed = () => named.filter(input => (input.type === 'checkbox' ? input.checked : input.value) !== original.get(input)).length +
    toggles.filter(button => button.dataset.mode !== button.dataset.initialMode).length;
  const refreshInherited = () => {
    if (!account) return;
    const selected = new Set([...form.querySelectorAll('input[name="RoleIds"]:checked')].map(input => input.value));
    toggles.forEach(button => {
      button.dataset.inherited = (button.dataset.roleIds || '').split(',').some(id => selected.has(id)) ? 'true' : 'false';
      paint(button);
    });
    const scopes = new Set([...form.querySelectorAll('input[name="RoleIds"]:checked')]
      .map(input => input.dataset.scope));
    const warning = form.querySelector('[data-role-scope-warning]');
    if (warning) warning.hidden = scopes.size < 2 || !!form.querySelector('[data-scope-select]')?.value;
  };
  const controls = container => account ? [...container.querySelectorAll('.permission-toggle')] :
    [...container.querySelectorAll('input[data-grant]')];
  const state = item => account ? item.dataset.mode === '2' ? 'denied' : item.dataset.mode === '1'
    ? 'granted' : item.dataset.inherited === 'true' ? 'inherited' : 'none' :
    item.checked ? 'effective' : 'none';
  const matchesState = (row, filter) => !filter || controls(row).some(item => {
    const current = state(item);
    return filter === 'effective' ? account ? effective(item) : item.checked : current === filter;
  });
  const filter = () => {
    const keyword = normalize(form.querySelector('[data-permission-search]')?.value);
    const groupKey = form.querySelector('[data-group-filter]')?.value;
    const status = form.querySelector('[data-state-filter]')?.value;
    let visible = 0;
    rows.forEach(row => {
      const matches = (!groupKey || row.closest('[data-permission-group]').dataset.groupKey === groupKey) &&
        (!keyword || normalize(row.dataset.search).includes(keyword)) && matchesState(row, status);
      row.hidden = !matches;
      if (matches) visible++;
    });
    groups.forEach(group => {
      group.hidden = !group.querySelector('[data-permission-row]:not([hidden])');
      if (keyword && !group.hidden) group.open = true;
    });
    assign(form.querySelector('[data-search-results]'), `${visible} / ${rows.length} chức năng phù hợp`);
  };
  const refresh = () => {
    const dirty = changed();
    assign(form.querySelector('[data-stat-modules]'), rows.length);
    assign(form.querySelector('[data-stat-total]'), account ? toggles.length : grants.length);
    assign(form.querySelector('[data-count-inherited]'), account ? toggles.filter(button =>
      button.dataset.mode === '0' && button.dataset.inherited === 'true').length : grants.filter(item => item.checked).length);
    assign(form.querySelector('[data-count-granted]'), account ? toggles.filter(button => button.dataset.mode === '1').length : 0);
    assign(form.querySelector('[data-count-denied]'), account ? toggles.filter(button => button.dataset.mode === '2').length : 0);
    assign(form.querySelector('[data-stat-dirty]'), dirty);
    assign(form.querySelector('[data-unsaved-count]'), `${dirty} thay đổi chưa lưu`);
    const save = form.querySelector('[data-save]');
    if (save) save.disabled = dirty === 0 || submitting;
    groups.forEach(group => {
      const items = controls(group);
      const granted = account ? items.filter(effective).length : items.filter(item => item.checked).length;
      const denied = account ? items.filter(item => item.dataset.mode === '2').length : 0;
      assign(group.querySelector('[data-group-count]'), `${granted} đang cấp${account ? ` · ${denied} thu hồi` : ''}`);
    });
    filter();
  };
  const set = (item, mode) => {
    if (account) { item.dataset.mode = mode; paint(item); }
    else item.checked = mode === 'grant';
  };
  const bulk = (container, mode, confirmMany = true, selector = null) => {
    const items = selector ? [...container.querySelectorAll(selector)] : controls(container);
    const relevant = account ? items.filter(item => item.classList.contains('permission-toggle')) :
      items.filter(item => item.matches('input[data-grant]'));
    if (confirmMany && relevant.length > 1 && mode !== 'inherit' &&
      !window.confirm(`${mode === 'grant' ? 'Cấp' : 'Thu hồi'} ${relevant.length} quyền trong phạm vi đã chọn?`)) return;
    relevant.forEach(item => set(item, account ? mode === 'grant' ? '1' : mode === 'deny' ? '2' : '0' : mode));
    refresh();
  };
  toggles.forEach(button => button.addEventListener('click', () => {
    set(button, String((Number(button.dataset.mode) + 1) % 3)); refresh();
  }));
  groups.forEach(group => {
    group.querySelectorAll('[data-group-set]').forEach(button => button.addEventListener('click', () =>
      bulk(group, button.dataset.groupSet)));
    group.querySelectorAll('[data-column]').forEach(button => button.addEventListener('click', () => {
      const cells = [...group.querySelectorAll(`[data-action="${button.dataset.column}"]`)];
      const items = cells.flatMap(controls);
      const grant = items.some(item => account ? item.dataset.mode !== '1' : !item.checked);
      if (items.length > 1 && !window.confirm(`${grant ? 'Cấp' : 'Bỏ'} ${items.length} quyền ở cột ${button.textContent}?`)) return;
      items.forEach(item => set(item, account ? grant ? '1' : '2' : grant ? 'grant' : 'deny'));
      refresh();
    }));
    group.querySelectorAll('[data-row-all]').forEach(button => button.addEventListener('click', () => {
      const row = button.closest('[data-permission-row]');
      const items = controls(row);
      const grant = items.some(item => account ? item.dataset.mode !== '1' : !item.checked);
      bulk(row, grant ? 'grant' : 'deny');
    }));
  });
  form.querySelector('[data-reset-overrides]')?.addEventListener('click', () => {
    if (account && toggles.length > 1 && !window.confirm('Khôi phục toàn bộ quyền riêng về trạng thái kế thừa?')) return;
    if (account) toggles.forEach(button => set(button, '0'));
    refresh();
  });
  const groupFilter = form.querySelector('[data-group-filter]');
  groups.forEach(group => groupFilter?.add(new Option(group.querySelector('summary')?.textContent.trim() || '', group.dataset.groupKey)));
  form.querySelector('[data-expand-all]')?.addEventListener('click', () => groups.forEach(group => { group.open = true; }));
  form.querySelector('[data-collapse-all]')?.addEventListener('click', () => groups.forEach(group => { group.open = false; }));
  ['permission-search', 'group-filter', 'state-filter'].forEach(key =>
    form.querySelector(`[data-${key}]`)?.addEventListener('input', filter));
  for (const key of ['branch', 'role']) {
    form.querySelector(`[data-${key}-search]`)?.addEventListener('input', event =>
      form.querySelectorAll(`[data-${key}-list] label`).forEach(label => {
        label.hidden = !normalize(label.textContent).includes(normalize(event.target.value));
      }));
  }
  const branches = [...form.querySelectorAll('input[name="ScopeBranchIds"]')];
  const branchCount = () => assign(form.querySelector('[data-branch-count]'), `${branches.filter(item => item.checked).length} / ${branches.length} chi nhánh`);
  form.querySelector('[data-branch-all]')?.addEventListener('click', () => { branches.forEach(item => { item.checked = true; }); branchCount(); refresh(); });
  form.querySelector('[data-branch-none]')?.addEventListener('click', () => { branches.forEach(item => { item.checked = false; }); branchCount(); refresh(); });
  const scope = form.querySelector('[data-scope-select]');
  const syncScope = () => { const custom = form.querySelector('[data-custom-branches]'); if (custom) custom.hidden = scope?.value !== '5'; refreshInherited(); };
  scope?.addEventListener('change', syncScope); syncScope();
  form.addEventListener('change', () => { refreshInherited(); branchCount(); refresh(); });
  form.querySelector('[data-discard]')?.addEventListener('click', () => {
    if (changed() && !window.confirm('Bỏ các thay đổi chưa lưu?')) return;
    named.forEach(input => { const value = original.get(input); if (input.type === 'checkbox') input.checked = value; else input.value = value; });
    toggles.forEach(button => set(button, button.dataset.initialMode));
    refreshInherited(); syncScope(); branchCount(); refresh();
  });
  form.addEventListener('submit', event => {
    if (submitting) { event.preventDefault(); return; }
    if (!form.checkValidity()) return;
    submitting = true; form.querySelector('[data-save]').disabled = true;
  });
  window.addEventListener('beforeunload', event => {
    if (!submitting && changed()) { event.preventDefault(); event.returnValue = ''; }
  });
  refreshInherited(); branchCount(); refresh();
})();
