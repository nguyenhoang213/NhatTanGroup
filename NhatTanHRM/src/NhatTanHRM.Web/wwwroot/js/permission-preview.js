(() => {
  const root = document.querySelector('[data-preview-groups]'); if (!root) return;
  const rows = [...root.querySelectorAll('[data-preview-row]')];
  const groups = [...root.querySelectorAll('details')];
  const normalize = value => (value || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd').toLocaleLowerCase('vi');
  const filter = () => {
    const search = normalize(document.querySelector('[data-preview-search]')?.value.trim());
    const state = document.querySelector('[data-preview-state]')?.value;
    let count = 0;
    rows.forEach(row => {
      row.hidden = !!(search && !normalize(row.dataset.search).includes(search) || state && row.dataset.allowed !== state);
      if (!row.hidden) count++;
    });
    groups.forEach(group => { group.hidden = !group.querySelector('[data-preview-row]:not([hidden])'); if (search && !group.hidden) group.open = true; });
    document.querySelector('[data-preview-count]').textContent = `${count} / ${rows.length} quyền phù hợp`;
  };
  document.querySelector('[data-preview-search]')?.addEventListener('input', filter);
  document.querySelector('[data-preview-state]')?.addEventListener('change', filter);
  document.querySelector('[data-preview-expand]')?.addEventListener('click', () => groups.forEach(group => { group.open = true; }));
  document.querySelector('[data-preview-collapse]')?.addEventListener('click', () => groups.forEach(group => { group.open = false; }));
  filter();
})();
