(() => {
    if (window.attendanceDeviceActionsBound) return;
    window.attendanceDeviceActionsBound = true;
    const selector = 'details.device-actions';
    const openMenus = () => [...document.querySelectorAll(selector + '[open]')];
    document.addEventListener('click', event => {
        openMenus().forEach(menu => { if (!menu.contains(event.target)) menu.open = false; });
    });
    document.addEventListener('focusin', event => {
        if (event.target instanceof Element && event.target.closest(selector + ' > summary')) return;
        openMenus().forEach(menu => { if (!menu.contains(event.target)) menu.open = false; });
    });
    document.addEventListener('toggle', event => {
        const menu = event.target;
        if (menu instanceof HTMLDetailsElement && menu.matches(selector) && menu.open)
            openMenus().forEach(other => { if (other !== menu) other.open = false; });
    }, true);
    document.addEventListener('click', event => {
        const action = event.target instanceof Element ? event.target.closest('.ui-action-menu a[href], .ui-action-menu button') : null;
        const menu = action?.closest(selector);
        if (menu) menu.open = false;
    }, true);
    document.addEventListener('keydown', event => {
        if (event.key !== 'Escape') return;
        const menus = openMenus();
        if (!menus.length) return;
        const focused = menus.find(menu => menu.contains(document.activeElement));
        menus.forEach(menu => { menu.open = false; });
        focused?.querySelector('summary')?.focus();
        event.preventDefault(); event.stopPropagation();
    }, true);
})();
