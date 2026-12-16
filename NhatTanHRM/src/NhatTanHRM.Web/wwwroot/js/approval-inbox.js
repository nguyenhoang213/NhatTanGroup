document.querySelectorAll('.approval-reassign-form').forEach(form => {
    const search = form.querySelector('.approval-reassign-search');
    const result = form.querySelector('.approval-reassign-result');
    let pending;
    search.addEventListener('input', () => {
        clearTimeout(pending);
        pending = setTimeout(async () => {
            const url = new URL(form.dataset.searchUrl, location.origin);
            url.searchParams.set('instanceId', form.dataset.instanceId);
            url.searchParams.set('term', search.value.trim());
            const response = await fetch(url, { credentials: 'same-origin' });
            if (!response.ok) return;
            const people = await response.json();
            result.replaceChildren(...people.map(person =>
                new Option(`${person.name} · ${person.code} · ${person.branch}`, person.id)));
        }, 250);
    });
});
