window.AppForms.register("work-schedule-pattern", scope => {
    const form = scope.querySelector('#patternForm');
    if (!form) return;
    const hidden = form.elements.Configuration;
    const shift = form.querySelector('#patternShift');
    const day = form.querySelector('#patternDay');
    const root = form.querySelector('[data-shift-editor]');
    const editor = createWorkShiftEditor(root);
    const error = form.querySelector('#patternError');
    const cancel = form.querySelector('#patternItemCancel');
    let editing = -1;
    let items;
    try { items = JSON.parse(hidden.value) || []; } catch { items = []; }
    if (!Array.isArray(items)) items = [];
    items = items.filter(item => item && Number.isInteger(item.day));

    function setEditor() {
        root.hidden = shift.value !== '';
        root.querySelectorAll('input').forEach(input => input.disabled = root.hidden);
    }
    function reset() {
        editing = -1;
        cancel.hidden = true;
        error.textContent = '';
        editor.set();
        setEditor();
    }
    function render() {
        const container = form.querySelector('#patternItems');
        container.replaceChildren();
        items.forEach((item, index) => {
            const row = container.insertRow();
            row.insertCell().textContent = item.day + 1;
            row.insertCell().textContent = item.dayOff ? 'Ngày nghỉ' : item.configuration?.name ||
                [...shift.options].find(option => option.value === String(item.shiftId))?.text || 'Ca mẫu đã xóa';
            const actions = row.insertCell();
            for (const [label, callback] of [
                ['Sửa', () => {
                    editing = index;
                    day.value = item.day + 1;
                    shift.value = item.dayOff ? 'off' : item.shiftId || '';
                    editor.set(item.configuration || undefined);
                    cancel.hidden = false;
                    setEditor();
                    day.focus();
                }],
                ['Bỏ', () => { items.splice(index, 1); reset(); render(); }]
            ]) {
                const button = document.createElement('button');
                button.type = 'button';
                button.className = 'btn btn-sm btn-outline-secondary me-1';
                button.textContent = label;
                button.addEventListener('click', callback);
                actions.append(button);
            }
        });
        hidden.value = JSON.stringify(items);
    }
    form.querySelector('#patternItemSave').addEventListener('click', () => {
        error.textContent = '';
        day.max = form.elements.CycleDays.value;
        if (!day.value || !day.reportValidity()) return;
        const configuration = shift.value === '' ? editor.get() : null;
        if (configuration && [...root.querySelectorAll('input')].some(input => !input.reportValidity())) return;
        const row = {day: Number(day.value) - 1, dayOff: shift.value === 'off',
            shiftId: Number(shift.value) || null, configuration};
        if (items.some((item, index) => index !== editing && item.day === row.day && (item.dayOff || row.dayOff))) {
            error.textContent = 'Ngày nghỉ chỉ được có một mục lịch.';
            return;
        }
        if (editing < 0) items.push(row); else items[editing] = row;
        items.sort((a, b) => a.day - b.day);
        reset();
        render();
    });
    shift.addEventListener('change', setEditor);
    cancel.addEventListener('click', reset);
    form.addEventListener('submit', event => {
        if (editing >= 0 || !items.length || items.some(item => item.day < 0 || item.day >= Number(form.elements.CycleDays.value))) {
            event.preventDefault();
            error.textContent = editing >= 0 ? 'Lưu hoặc hủy mục đang chỉnh sửa.' : 'Thêm ít nhất một mục và kiểm tra số ngày trong chu kỳ.';
        }
    });
    form.noValidate = true;
    form.addEventListener('submit', event => {
        if (!form.elements.Name.reportValidity() || !form.elements.CycleDays.reportValidity())
            event.preventDefault();
    });
    reset();
    render();
});
