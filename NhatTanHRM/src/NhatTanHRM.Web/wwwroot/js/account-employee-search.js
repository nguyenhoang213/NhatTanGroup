window.AppForms.register('account-employee-search', scope => {
    const search = scope.querySelector('[data-account-employee-search]');
    const employee = scope.querySelector('select[name="EmployeeID"]');
    const status = scope.querySelector('#accountEmployeeSearchStatus');
    if (!search || !employee || !status) return;
    const options = [...employee.options];
    const normalize = value => value.trim().toLocaleLowerCase('vi').normalize('NFD')
        .replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd').replace(/\s+/g, ' ');
    search.addEventListener('input', () => {
        const selected = employee.value;
        const term = normalize(search.value);
        const matches = options.filter(option => option.value && normalize(option.text).includes(term));
        // Rebuild native options so filtering also works in mobile select pickers.
        // Keep the chosen employee when a new search does not match their name.
        employee.replaceChildren(...options.filter(option => !option.value || option.value === selected || matches.includes(option)));
        employee.value = selected;
        const retained = selected && !matches.some(option => option.value === selected);
        status.textContent = term
            ? `${matches.length} nhân viên phù hợp.${retained ? ' Nhân viên đã chọn vẫn được giữ nguyên.' : ''}`
            : '';
    });
    search.addEventListener('keydown', event => {
        if (event.key === 'Enter') event.preventDefault();
        if (event.key === 'Escape') {
            search.value = '';
            search.dispatchEvent(new Event('input'));
            employee.focus();
        }
    });
});
