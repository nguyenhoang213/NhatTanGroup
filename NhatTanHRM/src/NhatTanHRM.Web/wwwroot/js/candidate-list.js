(() => {
    const form = document.querySelector('[data-candidate-filters]');
    if (!form) return;
    let timer;
    form.querySelectorAll('select').forEach(field => field.addEventListener('change', () => form.requestSubmit()));
    const keyword = form.querySelector('[name="keyword"]');
    keyword?.addEventListener('input', () => {
        clearTimeout(timer);
        timer = setTimeout(() => form.requestSubmit(), 300);
    });
})();
