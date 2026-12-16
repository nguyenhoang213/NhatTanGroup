(() => {
    'use strict';
    const saved = new Map();
    const attendanceZoom = new WeakMap();
    const mobile = matchMedia('(max-width: 767.98px)');
    function mountAttendanceZoom(page) {
        const viewport = page.querySelector('.pa-calendar-scroll');
        const grid = viewport?.querySelector('.pa-grid');
        if (!grid || attendanceZoom.has(viewport)) return;
        const state = { scale: 1, gesture: null, suppressClick: false };
        attendanceZoom.set(viewport, state);
        const enabled = () => mobile.matches && page.dataset.calendarLayout === 'month';
        const distance = touches => Math.hypot(touches[0].clientX - touches[1].clientX, touches[0].clientY - touches[1].clientY);
        const midpoint = touches => (touches[0].clientX + touches[1].clientX) / 2 - viewport.getBoundingClientRect().left;
        viewport.addEventListener('touchstart', event => {
            if (!enabled() || event.touches.length !== 2) return;
            const span = distance(event.touches);
            if (span < 1) return;
            event.preventDefault();
            state.suppressClick = true;
            state.gesture = { distance: span, scale: state.scale, anchor: (viewport.scrollLeft + midpoint(event.touches)) / state.scale };
        }, { passive: false });
        viewport.addEventListener('touchmove', event => {
            if (!enabled() || !state.gesture || event.touches.length !== 2) return;
            event.preventDefault();
            const baseWidth = grid.offsetWidth;
            const minimum = Math.min(1, viewport.clientWidth / baseWidth);
            state.scale = Math.max(minimum, Math.min(1.5, state.gesture.scale * distance(event.touches) / state.gesture.distance));
            grid.style.setProperty('--pa-calendar-zoom', String(state.scale));
            viewport.scrollLeft = state.gesture.anchor * state.scale - midpoint(event.touches);
        }, { passive: false });
        const endGesture = event => {
            if (event.touches.length >= 2) return;
            state.gesture = null;
            if (!event.touches.length && state.suppressClick) {
                // Ignore the synthetic day click after a pinch, while keeping ordinary taps.
                setTimeout(() => { state.suppressClick = false; }, 350);
            }
        };
        viewport.addEventListener('touchend', endGesture);
        viewport.addEventListener('touchcancel', endGesture);
        viewport.addEventListener('click', event => {
            if (!state.suppressClick) return;
            event.preventDefault();
            event.stopImmediatePropagation();
        }, true);
        const hint = page.querySelector('.pa-calendar-hint');
        if (hint) {
            const instructions = document.createElement('span');
            instructions.className = 'pa-calendar-pinch-hint d-md-none';
            instructions.textContent = ' Chụm hai ngón để thu nhỏ toàn bộ lịch; kéo giãn để phóng to.';
            hint.append(instructions);
        }
    }
    function mount() {
        for (const page of document.querySelectorAll('.pa-page,.personal-calendar-page')) {
            const mode = saved.get(location.pathname) || 'list';
            page.dataset.calendarLayout = mode;
            for (const button of page.querySelectorAll('[data-calendar-display]')) button.setAttribute('aria-pressed', String(button.dataset.calendarDisplay === mode));
            if (page.classList.contains('pa-page')) mountAttendanceZoom(page);
        }
    }
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-calendar-display]');
        if (!button) return;
        saved.set(location.pathname, button.dataset.calendarDisplay); mount();
    });
    document.addEventListener('ajax-list-refreshed', mount);
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', mount, { once: true });
    else mount();
})();
