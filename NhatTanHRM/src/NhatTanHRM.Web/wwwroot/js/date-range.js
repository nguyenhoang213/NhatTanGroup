(() => {
    const datePattern = /^(\d{4}-\d{2}-\d{2})(?:$|[T ])/;

    document.addEventListener('change', event => {
        const start = event.target;
        if (!start.matches?.('[data-date-start]')) return;
        const end = start.closest('[data-date-range]')?.querySelector('[data-date-end]');
        if (!end || end.disabled || end.readOnly || !end.value) return;

        if (start.type === 'number' && end.type === 'number') {
            if (!(start.valueAsNumber > end.valueAsNumber)) return;
            end.value = start.value;
        } else {
            const startDay = start.value.match(datePattern)?.[1];
            const endDay = end.value.match(datePattern)?.[1];
            if (!startDay || !endDay || startDay <= endDay) return;
            end.value = startDay + end.value.slice(endDay.length);
        }
        end.dispatchEvent(new Event('input', { bubbles: true }));
        end.dispatchEvent(new Event('change', { bubbles: true }));
    }, true);
})();
