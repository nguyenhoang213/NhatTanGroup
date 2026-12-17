(() => {
    'use strict';
    document.querySelectorAll('form[data-electronic-confirm]').forEach(form => form.addEventListener('submit', event => {
        if (!window.confirm(form.dataset.electronicConfirm)) event.preventDefault();
    }));
    const form = document.querySelector('[data-electronic-trade]');
    if (!form) return;
    const field = name => form.elements.namedItem(name);
    const product = field('ProductId');
    const kind = form.querySelector('[data-electronic-kind]');
    const rate = form.querySelector('[data-electronic-rate]');
    const status = form.querySelector('[data-quote-status]');
    const format = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 2 });
    let request = 0;
    const pincode = () => kind.value === 'pincode';
    function preview() {
        const face = Number(product.selectedOptions[0]?.dataset.face || 0);
        const nominal = pincode() ? face * Number(field('Quantity').value) : Number(field('Nominal').value);
        const valid = nominal > 0 && rate.value !== '' && Number(rate.value) >= 0 && Number(rate.value) <= 100;
        form.querySelector('[data-preview-nominal]').textContent = nominal > 0 ? format.format(nominal) + ' đ' : '—';
        form.querySelector('[data-preview-amount]').textContent = valid ? format.format(nominal * (1 - Number(rate.value) / 100)) + ' đ' : '—';
    }
    async function quote() {
        const current = ++request;
        rate.value = '';
        preview();
        if (!product.value || !field('PartnerId').value) { status.textContent = 'Chọn đối tác và sản phẩm để xem giá.'; return; }
        status.textContent = 'Đang tra bảng giá...';
        const query = new URLSearchParams({ company: field('Company').value, partnerId: field('PartnerId').value,
            productId: product.value, outgoing: field('Outgoing').value, date: field('Date').value, nominal: '0', quantity: '0' });
        try {
            const response = await fetch(form.dataset.quoteUrl + '?' + query, { headers: { 'Accept': 'application/json' } });
            const data = await response.json();
            if (current !== request) return;
            if (!response.ok) throw new Error(data.message || 'Không tra được bảng giá.');
            rate.value = data.rate;
            status.textContent = pincode() ? 'Đã điền chiết khấu từ bảng giá; bạn có thể sửa theo giao dịch thực tế.' : 'Chiết khấu tự lấy theo đối tác và ngày giao dịch.';
        } catch (error) {
            if (current !== request) return;
            status.textContent = pincode() ? 'Chưa tra được bảng giá. Nhập chiết khấu của phiếu Pincode.' : error.message + ' Hãy thiết lập bảng giá trước.';
        }
        preview();
    }
    function selectKind() {
        for (const option of product.options) {
            if (!option.value) continue;
            option.hidden = (option.dataset.pincode === 'true') !== pincode();
            option.disabled = option.hidden;
        }
        if (product.selectedOptions[0]?.disabled) product.value = '';
        form.querySelector('[data-nominal-field]').hidden = pincode();
        form.querySelector('[data-quantity-field]').hidden = !pincode();
        field('Nominal').disabled = pincode(); field('Nominal').required = !pincode();
        field('Quantity').disabled = !pincode(); field('Quantity').required = pincode();
        rate.readOnly = !pincode(); rate.required = pincode(); rate.name = pincode() ? 'Rate' : '';
        form.querySelector('[data-rate-note]').textContent = pincode() ? 'Chiết khấu của phiếu; gợi ý từ bảng giá nếu có.' : 'Topup tự lấy bảng giá có hiệu lực.';
        quote();
    }
    kind.addEventListener('change', selectKind);
    [product, field('PartnerId'), field('Date')].forEach(input => input.addEventListener('change', quote));
    [field('Nominal'), field('Quantity'), rate].forEach(input => input.addEventListener('input', preview));
    form.addEventListener('submit', event => {
        if (rate.value === '') { event.preventDefault(); status.textContent = 'Cần có chiết khấu hợp lệ trước khi ghi phiếu.'; }
    });
    selectKind();
})();
