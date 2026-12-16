window.AppForms.register("overtime-breaks", scope => {
    const editor = scope.querySelector('[data-breaks-editor]');
    if (!editor) return;
    const toggle = editor.querySelector('[data-breaks-toggle]');
    const container = editor.querySelector('[data-breaks-container]');
    if (editor.hasAttribute('data-breaks-single')) {
        const fields = [...container.querySelectorAll('input')];
        function sync() {
            container.hidden = !toggle.checked;
            for (const field of fields) {
                field.disabled = !toggle.checked;
                field.required = toggle.checked;
                if (!toggle.checked) field.value = '';
            }
        }
        toggle.addEventListener('change', () => {
            sync();
            editor.closest('form').dispatchEvent(new Event('input', {bubbles: true}));
        });
        sync();
        return;
    }
    const list = editor.querySelector('[data-breaks-list]');
    const template = editor.querySelector('[data-break-template]');
    const form = editor.closest('form');
    let count = 0;
    function add() {
        const row = template.content.firstElementChild.cloneNode(true);
        const index = count++;
        const date = row.querySelector('[data-break-date]');
        const start = row.querySelector('[data-break-start]');
        const end = row.querySelector('[data-break-end]');
        date.name = `Breaks[${index}].Date`;
        start.name = `Breaks[${index}].StartTime`;
        end.name = `Breaks[${index}].EndTime`;
        for (const input of [date, start, end]) input.required = true;
        row.querySelector('[data-break-remove]').addEventListener('click', () => {
            row.remove();
            [...list.querySelectorAll('[data-break-row]')].forEach((item, i) => {
                item.querySelector('[data-break-date]').name = `Breaks[${i}].Date`;
                item.querySelector('[data-break-start]').name = `Breaks[${i}].StartTime`;
                item.querySelector('[data-break-end]').name = `Breaks[${i}].EndTime`;
            });
            count = list.children.length;
            form.dispatchEvent(new Event('input', { bubbles: true }));
        });
        for (const input of [date, start, end]) input.addEventListener('input', () => form.dispatchEvent(new Event('input', { bubbles: true })));
        list.append(row);
    }
    toggle.addEventListener('change', () => {
        container.hidden = !toggle.checked;
        if (toggle.checked && !list.children.length) add();
        if (!toggle.checked) list.replaceChildren();
        count = list.children.length;
        form.dispatchEvent(new Event('input', { bubbles: true }));
    });
    editor.querySelector('[data-break-add]').addEventListener('click', add);
});
