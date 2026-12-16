window.AppForms.register("overtime-preview", scope => {
    const form = scope.querySelector('[data-overtime-preview]');
    if (!form) return;
    const names = ['From', 'To', 'StartTime', 'EndTime', 'BreakDate', 'BreakTime', 'BreakMinutes'];
    const fields = names.map(name => form.elements.namedItem(name)).filter(Boolean);
    const table = form.querySelector('[data-overtime-table]');
    const status = form.querySelector('[data-overtime-status]');
    let timer;
    let pending;

    function queue() {
        clearTimeout(timer);
        pending?.abort();
        table.hidden = true;
        if (fields.slice(0, 4).length < 4 || fields.slice(0, 4).some(field => !field.value) || fields.some(field => !field.disabled && !field.validity.valid)) {
            status.textContent = 'Nhập khoảng thời gian hợp lệ để xem phân tích.';
            return;
        }
        status.textContent = 'Đang đối chiếu lịch…';
        timer = setTimeout(async () => {
            const request = new AbortController();
            pending = request;
            const url = new URL(form.dataset.overtimePreview, window.location.origin);
            for (const field of fields) {
                if (!field.disabled && field.value) url.searchParams.set(field.name, field.value);
            }
            try {
                const response = await fetch(url, { signal: request.signal, headers: { Accept: 'application/json' } });
                const data = await response.json();
                if (request.signal.aborted) return;
                if (!response.ok) {
                    status.textContent = data.error || 'Không xem được thời gian dự kiến.';
                    return;
                }
                const rows = data.rows.map(item => {
                    const row = document.createElement('tr');
                    row.insertCell().textContent = item.start + ' – ' + item.end;
                    row.insertCell().textContent = item.band;
                    row.insertCell().textContent = item.percent == null ? '—' :
                        item.percent + '%' +
                        (item.confirmedRate ? '' : ' (chưa xác nhận)');
                    return row;
                });
                table.tBodies[0].replaceChildren(...rows);
                table.hidden = !rows.length;
                status.textContent = data.minutes.toLocaleString('vi-VN') + ' phút dự kiến.' +
                    (data.overlapsShift ? ' Trùng giờ ca đã công bố.' : '') +
                    (data.missingDay ? ' Có khoảng cần kiểm tra loại ngày.' : '');
            } catch (error) {
                if (error.name !== 'AbortError' && !request.signal.aborted)
                    status.textContent = 'Không tải được phân tích thời gian.';
            }
        }, 250);
    }
    form.addEventListener('input', queue);
    queue();
});
