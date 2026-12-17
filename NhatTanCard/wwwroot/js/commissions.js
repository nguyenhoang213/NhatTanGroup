(() => {
    const form = document.getElementById('commission-policy-form');
    if (!form) return;
    const tiers = form.querySelector('[data-tiers]');
    const products = form.elements.ProductIds;
    products.classList.add('search-select-source'); products.tabIndex = -1;
    const picker = document.createElement('details'); picker.className = 'company-picker commission-products-picker';
    const trigger = document.createElement('summary'); trigger.className = 'select-trigger';
    const text = document.createElement('span'); trigger.append(text);
    const menu = document.createElement('div'); menu.className = 'company-picker-menu';
    const search = document.createElement('input'); search.type = 'search'; search.placeholder = 'Tìm sản phẩm…'; search.setAttribute('aria-label', 'Tìm sản phẩm');
    const choices = document.createElement('div'); choices.className = 'company-picker-options';
    menu.append(search, choices); picker.append(trigger, menu); products.after(picker);
    const normalize = value => value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/gi, 'd').toLocaleLowerCase('vi');
    function draw() {
        const selected = [...products.selectedOptions].filter(o => !o.disabled);
        text.textContent = selected.length > 1 ? selected.length + ' sản phẩm đã chọn' : selected[0]?.textContent || 'Toàn bộ / theo nhà mạng';
        trigger.title = selected.map(o => o.textContent).join(', ') || text.textContent;
        choices.replaceChildren();
        function choice(label, checked, change) {
            const row = document.createElement('label'), box = document.createElement('input'), title = document.createElement('span');
            box.type = 'checkbox'; box.checked = checked; title.textContent = label;
            box.addEventListener('change', () => { change(box.checked); draw(); }); row.append(box, title); choices.append(row);
        }
        choice('Toàn bộ / theo nhà mạng', selected.length === 0, () => { for (const option of products.options) option.selected = false; });
        for (const option of products.options) if (!option.disabled && normalize(option.textContent).includes(normalize(search.value)))
            choice(option.textContent, option.selected, checked => {
                option.selected = checked;
                if (checked) { form.elements.CarrierId.value = ''; form.elements.CarrierId.dispatchEvent(new Event('card:refresh')); }
            });
    }
    function company() {
        const customer = form.elements.CustomerId;
        for (const option of customer.options) if (option.value) option.hidden = option.disabled = option.dataset.company !== form.elements.CompanyId.value;
        if (customer.selectedOptions[0]?.disabled) customer.value = '';
        customer.dispatchEvent(new Event('card:refresh'));
        for (const option of products.options) {
            option.disabled = option.dataset.company !== form.elements.CompanyId.value;
            if (option.disabled) option.selected = false;
        }
        draw();
    }
    form.elements.CompanyId.addEventListener('change', company);
    function mode() {
        const value = form.elements.Mode.value;
        form.elements.Rate.closest('label').hidden = form.elements.Rate.disabled = value !== '1';
        form.elements.Progressive.closest('label').hidden = form.elements.Progressive.disabled = value !== '2';
        tiers.closest('.panel').hidden = value !== '2';
        tiers.querySelectorAll('input').forEach(input => input.disabled = value !== '2');
    }
    form.elements.Mode.addEventListener('change', mode);
    form.elements.CarrierId.addEventListener('change', () => { if (form.elements.CarrierId.value) { for (const option of products.options) option.selected = false; draw(); } });
    search.addEventListener('input', draw);
    document.addEventListener('click', event => { if (!picker.contains(event.target)) picker.open = false; });
    picker.addEventListener('keydown', event => { if (event.key === 'Escape') { event.preventDefault(); event.stopPropagation(); picker.open = false; trigger.focus(); } });
    form.querySelector('[data-add-tier]').addEventListener('click', () => { const row = tiers.rows[0].cloneNode(true); row.querySelectorAll('input').forEach(input => input.value = '0'); tiers.append(row); row.querySelector('input').focus(); });
    tiers.addEventListener('click', event => { if (event.target.closest('[data-remove-tier]') && tiers.rows.length > 1) event.target.closest('tr').remove(); });
    form.addEventListener('submit', () => form.elements.Tiers.value = form.elements.Mode.value === '2' ? JSON.stringify(Array.from(tiers.rows).map(row => ({ threshold: Number(row.querySelector('.threshold').value), rate: cardRate.number(row.querySelector('.tier-rate').value) }))) : '[]');
    const dialog = document.getElementById('commission-policy');
    const tierTemplate = tiers.rows[0].cloneNode(true);
    function fillTiers(values) {
        tiers.replaceChildren();
        for (const tier of values.length ? values : [{ threshold: 0, rate: 0 }]) {
            const row = tierTemplate.cloneNode(true);
            row.querySelector('.threshold').value = tier.threshold;
            row.querySelector('.tier-rate').value = cardRate.format(tier.rate);
            tiers.append(row);
        }
    }
    function resetPolicy() {
        form.reset();
        form.elements.Id.value = '0'; form.elements.Version.value = '';
        form.elements.CompanyId.disabled = false;
        dialog.querySelector('h2').textContent = 'Thêm chính sách hoa hồng';
        form.querySelector('[data-policy-edit-note]').hidden = true;
        search.value = ''; picker.open = false; fillTiers([]); company(); mode();
    }
    document.addEventListener('click', event => {
        if (event.target.closest('[data-policy-new]')) resetPolicy();
        const button = event.target.closest('[data-policy-edit]');
        if (!button) return;
        const policy = JSON.parse(button.dataset.policyEdit);
        resetPolicy();
        form.elements.CompanyId.value = String(policy.companyId); company();
        for (const key of ['Id', 'Version', 'Name', 'CustomerId', 'CarrierId', 'From', 'To', 'Basis', 'Mode', 'Period', 'Progressive'])
            form.elements[key].value = policy[key[0].toLowerCase() + key.slice(1)] ?? '';
        form.elements.Rate.value = cardRate.format(policy.rate);
        for (const option of products.options) option.selected = policy.productIds.includes(Number(option.value));
        fillTiers(JSON.parse(policy.tiers));
        // Keep the company selectable for form submission; the server rejects company changes on edits.
        dialog.querySelector('h2').textContent = 'Chỉnh sửa chính sách hoa hồng';
        form.querySelector('[data-policy-edit-note]').hidden = false;
        form.querySelectorAll('select').forEach(select => select.dispatchEvent(new Event('card:refresh')));
        draw(); mode();
        if (!dialog.open) dialog.showModal();
        form.elements.Name.focus();
    });
    company(); mode();
})();
