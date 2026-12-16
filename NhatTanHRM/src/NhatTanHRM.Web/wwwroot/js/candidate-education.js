window.AppForms.register("candidate-education", scope => {
    const root = scope.querySelector('[data-candidate-education]');
    const form = root?.closest('form');
    if (!root || !form) return;
    const list = root.querySelector('[data-education-list]');
    const template = root.querySelector('[data-education-template]');
    const reindex = () => [...list.querySelectorAll('[data-education-row]')].forEach((row, index) => {
        row.querySelectorAll('[data-field]').forEach(input => input.name = `Educations[${index}].${input.dataset.field}`);
        row.querySelectorAll('input[name^="Educations["]').forEach(input => {
            input.name = input.name.replace(/Educations\[\d+\]/, `Educations[${index}]`);
        });
    });
    const bindRemove = row => row.querySelector('[data-education-remove]').addEventListener('click', () => {
        row.remove();
        reindex();
    });
    list.querySelectorAll('[data-education-row]').forEach(bindRemove);
    root.querySelector('[data-education-add]').addEventListener('click', () => {
        const row = template.content.firstElementChild.cloneNode(true);
        list.append(row);
        bindRemove(row);
        reindex();
        row.querySelector('input').focus();
    });
    form.querySelector('[name="Resume"]')?.addEventListener('change', event => {
        if (event.target.files.length) {
            const remove = form.querySelector('[name="RemoveResume"]');
            if (remove) remove.checked = false;
        }
    });
    form.querySelector('[name="Avatar"]')?.addEventListener('change', event => {
        if (event.target.files.length) {
            const remove = form.querySelector('[name="RemoveAvatar"]');
            if (remove) remove.checked = false;
        }
    });
});
