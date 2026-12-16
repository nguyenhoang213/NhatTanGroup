window.AppForms.register("work-request", scope => {
    const filters = scope.querySelector('[data-work-request-filters]');
    if (filters && !filters.hasAttribute('data-ajax-auto')) filters.addEventListener('change', () => filters.requestSubmit());

    const [start, end] = scope.querySelectorAll('[data-leave-time]');
    if (!start || !end) return;
    function updateTimes() {
        start.required = Boolean(end.value);
        end.required = Boolean(start.value);
    }
    start.addEventListener('input', updateTimes);
    end.addEventListener('input', updateTimes);
    updateTimes();
});
