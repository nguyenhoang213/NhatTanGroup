document.addEventListener('click', event => {
    const button = event.target.closest('[data-dashboard-date]');
    if (!button) return;

    const week = button.closest('[data-dashboard-week]');
    for (const day of week.querySelectorAll('[data-dashboard-date]'))
        day.setAttribute('aria-pressed', String(day === button));
    for (const panel of week.querySelectorAll('[data-dashboard-day]'))
        panel.hidden = panel.dataset.dashboardDay !== button.dataset.dashboardDate;
});
