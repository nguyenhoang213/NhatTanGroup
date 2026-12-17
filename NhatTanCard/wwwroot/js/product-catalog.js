(() => {
    window.cardProductForm = form => {
        if (form.id !== 'catalog-product-form') return;
        const type = form.elements.Type.value;
        for (const region of form.querySelectorAll('[data-product-types]')) {
            const visible = region.dataset.productTypes.split(' ').includes(type);
            region.hidden = !visible;
            region.querySelectorAll('input,select').forEach(input => input.disabled = !visible);
        }
        const editing = Boolean(form.elements.Key.value);
        form.closest('dialog').querySelector('[data-product-title]').textContent = editing ? 'Sửa sản phẩm' : 'Thêm sản phẩm';
        for (const radio of form.querySelectorAll('[name=Type]')) {
            radio.disabled = radio.dataset.unavailable === 'true' || editing && (form.elements.Key.value.startsWith('p:') ? radio.value !== 'paper' : radio.value === 'paper');
        }
        for (const option of form.elements.ScopeCompanyId.options) {
            option.disabled = type !== 'paper' && option.value && option.dataset.electronicEdit !== 'true';
        }
        if (form.elements.ScopeCompanyId.selectedOptions[0]?.disabled) form.elements.ScopeCompanyId.value = Array.from(form.elements.ScopeCompanyId.options).find(x => x.value && !x.disabled)?.value || '';
        form.elements.ScopeCompanyId.dispatchEvent(new Event('card:refresh'));
        const note = type === 'paper' ? 'Thẻ giấy giữ nguyên cách quản lý dải sêri hiện có.' : type === 'topup' ? 'Topup nhập tổng mệnh giá; không dùng số lượng hoặc sêri.' : form.elements.TrackStock.value === 'true' ? 'Theo dõi tồn số lượng và giá vốn FIFO; chưa nhập từng serial/PIN.' : 'Không kiểm tra tồn. Giá vốn bán ghi riêng; nếu chưa có giá vốn thì không tính lợi nhuận.';
        form.querySelector('[data-product-note]').textContent = note;
    };
    document.addEventListener('change', event => {
        const form = event.target.closest('#catalog-product-form');
        if (form && event.target.matches('[name=Type],[name=TrackStock]')) window.cardProductForm(form);
    });
    window.cardProductForm(document.getElementById('catalog-product-form') || document.createElement('form'));
})();
